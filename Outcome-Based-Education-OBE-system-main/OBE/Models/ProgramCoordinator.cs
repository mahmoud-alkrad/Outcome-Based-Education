namespace OBE.Models;

// A11: one period in which a coordinator is responsible for one program. Administrators make and end assignments.
// Ended rows are kept as history (D2): assigning the same person again is a new row.
public partial class ProgramCoordinator
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int ProgramId { get; set; }

    public DateTime CreatedAt { get; set; }

    public int CreatedByUserId { get; set; }

    /// <summary>When the assignment ended, or null while it is in force. Ended rows give no access.</summary>
    public DateTime? EndedAt { get; set; }

    /// <summary>Set together with <see cref="EndedAt"/>.</summary>
    public int? EndedByUserId { get; set; }

    public virtual User User { get; set; } = null!;

    public virtual Program Program { get; set; } = null!;

    public virtual User CreatedByUser { get; set; } = null!;

    public virtual User? EndedByUser { get; set; }
}
