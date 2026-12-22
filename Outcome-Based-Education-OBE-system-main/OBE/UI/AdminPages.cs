namespace OBE.UI
{
    /// <summary>Users & roles list row. The password hash is never projected.</summary>
    public sealed class UserRow
    {
        public int Id { get; init; }
        public string? NameEn { get; init; }
        public string? NameAr { get; init; }
        public string? Email { get; init; }
        /// <summary>Canonical role, or null when the stored value is empty or unknown (such an account cannot sign in).</summary>
        public string? Role { get; init; }
        public bool IsActive { get; init; }
        public string? ProgramCode { get; init; }
        public DateTime? CreatedAt { get; init; }
    }

    public sealed class UserManagementViewModel
    {
        public IReadOnlyList<UserRow> Users { get; init; } = Array.Empty<UserRow>();
        public int CurrentUserId { get; init; }
        /// <summary>Programs offered in the "Add user" form.</summary>
        public IReadOnlyList<ProgramOption> Programs { get; init; } = Array.Empty<ProgramOption>();
    }

    /// <summary>Read-only CLO–PLO matrix for one program.</summary>
    public sealed class OutcomeMapViewModel
    {
        public IReadOnlyList<ProgramOption> Programs { get; init; } = Array.Empty<ProgramOption>();
        public int? SelectedProgramId { get; init; }
        public IReadOnlyList<MapPlo> Plos { get; init; } = Array.Empty<MapPlo>();
        public IReadOnlyList<MapCourse> Courses { get; init; } = Array.Empty<MapCourse>();
        /// <summary>Key: (CLO id, PLO id). Value: the recorded correlation level (may be empty).</summary>
        public IReadOnlyDictionary<(int CloId, int PloId), string?> Links { get; init; } = new Dictionary<(int, int), string?>();
        /// <summary>Number of (CLO, PLO) pairs that have more than one recorded mapping row. Display only; records are not changed.</summary>
        public int DuplicatePairs { get; init; }
    }

    /// <summary>
    /// Display reading of a recorded correlation level: 3 high, 2 medium, 1 low (H=3, M=2, L=1) when the value uses one of
    /// the common notations; 0 for any other value, which is then shown exactly as recorded and never given a strength.
    /// </summary>
    public static class CorrelationStrength
    {
        public static int Of(string? level) => (level ?? "").Trim().ToUpperInvariant() switch
        {
            "3" or "H" or "HIGH" or "S" or "STRONG" => 3,
            "2" or "M" or "MEDIUM" or "MODERATE" => 2,
            "1" or "L" or "LOW" or "WEAK" => 1,
            _ => 0
        };

        public static string Letter(int strength) => strength switch { 3 => "H", 2 => "M", 1 => "L", _ => "" };
    }

    public sealed record ProgramOption(int Id, string? Code, string? NameEn, string? NameAr);
    public sealed record MapPlo(int Id, string? Code, string? TitleEn, string? TitleAr);
    public sealed record MapClo(int Id, string? Code, string? DescriptionEn, string? DescriptionAr);
    public sealed record MapCourse(int Id, string? Code, string? NameEn, string? NameAr, IReadOnlyList<MapClo> Clos);
}
