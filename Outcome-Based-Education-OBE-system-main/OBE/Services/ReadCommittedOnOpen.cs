using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace OBE.Services;

/// <summary>
/// Every connection starts at READ COMMITTED. SQL Server keeps the isolation level of a finished transaction on the
/// connection, and the connection pool does not reset it. After one serializable transaction, ordinary reads of later
/// requests would be serializable too: they would wait for locks that they do not need, and could time out.
/// A transaction that asks for a level sets it after this, when it begins, so it is not affected.
/// </summary>
public sealed class ReadCommittedOnOpen : DbConnectionInterceptor
{
    /// <summary>It has no state, so one instance serves every context.</summary>
    public static readonly ReadCommittedOnOpen Instance = new();

    private const string Statement = "SET TRANSACTION ISOLATION LEVEL READ COMMITTED";

    private ReadCommittedOnOpen()
    {
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = Statement;
            command.ExecuteNonQuery();
        }
        catch
        {
            // Not left open: EF Core would use an open connection as it is, at a level that nobody knows.
            try
            {
                connection.Close();
            }
            catch
            {
                // The first error is the cause, so it is the one that is reported.
            }

            throw;
        }
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = Statement;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch
        {
            try
            {
                await connection.CloseAsync();
            }
            catch
            {
                // As above. A cancelled request stays a cancellation.
            }

            throw;
        }
    }
}
