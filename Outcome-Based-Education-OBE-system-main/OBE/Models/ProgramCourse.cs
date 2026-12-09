using System;

namespace OBE.Models;

// Phase 13.2 (PC-R1 to PC-R13): explicit link between a program and a course, managed by Admin only.
// Classification by number of links: one = program-specific, more than one = shared, none = unassigned.
// One Course row per course, however many programs use it. Course.ProgramId is kept until its dependencies are audited.
public partial class ProgramCourse
{
    public int ProgramId { get; set; }

    public int CourseId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual Program Program { get; set; } = null!;

    public virtual Course Course { get; set; } = null!;
}
