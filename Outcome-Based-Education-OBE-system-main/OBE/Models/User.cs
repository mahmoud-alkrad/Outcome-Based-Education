using System;
using System.Collections.Generic;

namespace OBE.Models;

public partial class User
{
    public int Id { get; set; }

    public int? ProgramId { get; set; }

    public string NameAr { get; set; } = null!;

    public string NameEn { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Password { get; set; } = null!;

    public string? Role { get; set; }

    public bool? IsActive { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<CourseInstructor> CourseInstructors { get; set; } = new List<CourseInstructor>();

    /// <summary>The enrollments of a student account.</summary>
    public virtual ICollection<CourseEnrollment> CourseEnrollments { get; set; } = new List<CourseEnrollment>();

    /// <summary>The program coordinator assignments of this account, ended ones included (A11).</summary>
    public virtual ICollection<ProgramCoordinator> CoordinatorAssignments { get; set; } = new List<ProgramCoordinator>();

    public virtual Program? Program { get; set; }
}
