using System;
using System.Collections.Generic;

namespace OBE.Models;

// One period in which an instructor taught one section. The section points to its latest period (S1, O2). Ended periods
// are kept as history: a new period is always a new row. While it is in force and a section uses it, it gives the
// instructor access to the course's CLOs (O20, CourseAssignmentScope).
public partial class CourseInstructor
{
    public int Id { get; set; }

    public int CourseId { get; set; }

    public int InstructorId { get; set; }

    // Free text of assignments made before sections existed. It is not an official semester: that is on the section.
    public string? Semester { get; set; }

    public DateTime? CreatedAt { get; set; }

    /// <summary>When the assignment ended, or null while it is in force. Ended rows are kept as history and give no access.</summary>
    public DateTime? EndedAt { get; set; }

    /// <summary>The section taught in this period. Stays set after the period ended. Null only for rows made before this column, or when the section was deleted.</summary>
    public int? CourseSectionId { get; set; }

    public virtual Course Course { get; set; } = null!;

    public virtual User Instructor { get; set; } = null!;

    public virtual CourseSection? CourseSection { get; set; }

    /// <summary>The section whose latest instructor period is this row (none once another period replaced it).</summary>
    public virtual ICollection<CourseSection> CourseSections { get; set; } = new List<CourseSection>();
}
