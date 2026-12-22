using System;
using System.Collections.Generic;

namespace OBE.Models;

// A10 / O2: one section of a course in one academic year and semester, taught by exactly one instructor.
// The instructor is the one of the referenced course_instructors row, which must be for the same course (C1).
public partial class CourseSection
{
    public int Id { get; set; }

    public int CourseId { get; set; }

    /// <summary>YYYY/YYYY, e.g. 2026/2027 (A2).</summary>
    public string AcademicYear { get; set; } = null!;

    /// <summary>First, Second or Summer (A2).</summary>
    public string Semester { get; set; } = null!;

    public string SectionNumber { get; set; } = null!;

    public int CourseInstructorId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual Course Course { get; set; } = null!;

    public virtual CourseInstructor CourseInstructor { get; set; } = null!;

    /// <summary>Every instructor period of this section, the current one included.</summary>
    public virtual ICollection<CourseInstructor> InstructorPeriods { get; set; } = new List<CourseInstructor>();

    public virtual ICollection<CourseEnrollment> Enrollments { get; set; } = new List<CourseEnrollment>();
}
