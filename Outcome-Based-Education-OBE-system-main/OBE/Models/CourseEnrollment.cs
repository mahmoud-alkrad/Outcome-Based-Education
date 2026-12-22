using System;

namespace OBE.Models;

// A3 / A10 / O3: a student's enrollment in a section. Rows are never deleted; a withdrawal is a status.
public partial class CourseEnrollment
{
    public int Id { get; set; }

    public int StudentId { get; set; }

    public int CourseSectionId { get; set; }

    // Copied from the section so the database itself can refuse a second section of the same course in the same term.
    // A composite foreign key keeps them equal to the section's values.
    public int CourseId { get; set; }

    public string AcademicYear { get; set; } = null!;

    public string Semester { get; set; } = null!;

    /// <summary>Active, Withdrawn or Completed (A3).</summary>
    public string Status { get; set; } = null!;

    // Set only when an administrator enrolled the student in a course outside their program: who decided it and why.
    public bool OutOfProgram { get; set; }

    public int? OverrideByUserId { get; set; }

    public string? OverrideReason { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual User Student { get; set; } = null!;

    public virtual CourseSection CourseSection { get; set; } = null!;

    public virtual User? OverrideByUser { get; set; }
}
