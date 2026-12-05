using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Validation;

namespace OBE.Security;

/// <summary>
/// OBE-02: password hashing and verification, including a migration path for accounts
/// whose users.password column still holds a legacy plaintext value.
/// Passwords are never logged.
/// </summary>
public class UserPasswordService
{
    private readonly IPasswordHasher<User> _hasher;
    private readonly AppDbContext _db;
    private readonly ILogger<UserPasswordService> _logger;

    public UserPasswordService(IPasswordHasher<User> hasher, AppDbContext db, ILogger<UserPasswordService> logger)
    {
        _hasher = hasher;
        _db = db;
        _logger = logger;
    }

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    /// <summary>
    /// Verifies a password. A legacy plaintext value is compared in constant time and, on success,
    /// replaced with a hash (the caller's SaveChanges is not needed; this method saves).
    /// Hashes produced with outdated parameters are upgraded the same way.
    /// </summary>
    public bool Verify(User user, string password)
    {
        var stored = user.Password ?? string.Empty;

        if (IsIdentityHash(stored))
        {
            var result = _hasher.VerifyHashedPassword(user, stored, password);
            if (result == PasswordVerificationResult.Failed)
                return false;
            if (result == PasswordVerificationResult.SuccessRehashNeeded)
                SaveNewHash(user, password);
            return true;
        }

        // Legacy plaintext row.
        if (!FixedTimeEquals(stored, password))
            return false;

        SaveNewHash(user, password);
        return true;
    }

    /// <summary>Hashes every remaining plaintext password. Returns the number of rows changed.</summary>
    public int MigrateAllLegacyPasswords()
    {
        var count = 0;
        foreach (var user in _db.Users.ToList())
        {
            if (string.IsNullOrEmpty(user.Password) || IsIdentityHash(user.Password))
                continue;
            user.Password = _hasher.HashPassword(user, user.Password);
            user.UpdatedAt = EntityTimestamps.Now(); // Phase 6: UTC, like every other timestamp (was DateTime.Now)
            count++;
        }
        if (count > 0 && !TrySave("the startup legacy password migration"))
            return 0; // nothing was written; each account is still upgraded at its next successful login
        return count;
    }

    private void SaveNewHash(User user, string password)
    {
        user.Password = _hasher.HashPassword(user, password);
        user.UpdatedAt = EntityTimestamps.Now(); // Phase 6: UTC, like every other timestamp (was DateTime.Now)
        // Phase 6: the password is already verified at this point; storing the upgraded hash is a side effect.
        // A database failure here used to turn a correct login into an unhandled 500. Now it is logged, the stored
        // row stays as it was, and the upgrade is retried at the next successful login. Verify's result is unchanged.
        TrySave($"the password hash upgrade for user {user.Id}");
    }

    // Saves. On a DbUpdateException it logs the exception (never a password or hash value) and discards the
    // pending password/timestamp changes so the tracked users match the database again. Returns false on failure.
    private bool TrySave(string operation)
    {
        try
        {
            _db.SaveChanges();
            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Database update failed in {Operation}.", operation);
            foreach (var entry in _db.ChangeTracker.Entries<User>().Where(e => e.State == EntityState.Modified))
            {
                entry.CurrentValues.SetValues(entry.OriginalValues);
                entry.State = EntityState.Unchanged;
            }
            return false;
        }
    }

    /// <summary>
    /// True when the value has the exact structure of an ASP.NET Core Identity hash
    /// (V2: 0x00 + 16-byte salt + 32-byte subkey; V3: 0x01 + header + salt + subkey).
    /// </summary>
    public static bool IsIdentityHash(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length % 4 != 0)
            return false;

        var buffer = new byte[value.Length];
        if (!Convert.TryFromBase64String(value, buffer, out var len) || len == 0)
            return false;

        if (buffer[0] == 0x00)
            return len == 1 + 16 + 32;

        if (buffer[0] == 0x01 && len >= 13)
        {
            var prf = ReadUInt32BE(buffer, 1);
            var saltLength = (int)ReadUInt32BE(buffer, 9);
            return prf <= 2 && saltLength >= 16 && len - 13 - saltLength >= 16;
        }
        return false;
    }

    private static uint ReadUInt32BE(byte[] b, int offset) =>
        (uint)(b[offset] << 24 | b[offset + 1] << 16 | b[offset + 2] << 8 | b[offset + 3]);

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
