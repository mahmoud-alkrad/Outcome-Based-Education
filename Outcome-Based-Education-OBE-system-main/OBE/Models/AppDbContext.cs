using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace OBE.Models;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Runs in addition to the options given by the caller, so it applies wherever a context is created. The in-memory
    /// database of the tests opens no connection and ignores it.
    /// </summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(OBE.Services.ReadCommittedOnOpen.Instance);

    public virtual DbSet<CollegeGoal> CollegeGoals { get; set; }

    public virtual DbSet<CollegeGoalProgramGoal> CollegeGoalProgramGoals { get; set; }

    public virtual DbSet<Course> Courses { get; set; }

    public virtual DbSet<CourseGoal> CourseGoals { get; set; }

    public virtual DbSet<CourseInstructor> CourseInstructors { get; set; }

    public virtual DbSet<CourseSection> CourseSections { get; set; }

    public virtual DbSet<CourseEnrollment> CourseEnrollments { get; set; }

    public virtual DbSet<Program> Programs { get; set; }

    public virtual DbSet<ProgramGoal> ProgramGoals { get; set; }

    public virtual DbSet<ProgramGoalCourseGoal> ProgramGoalCourseGoals { get; set; }

    // Phase 13.2: program_courses (PC-R1 to PC-R13).
    public virtual DbSet<ProgramCourse> ProgramCourses { get; set; }

    public virtual DbSet<ProgramCoordinator> ProgramCoordinators { get; set; }

    public virtual DbSet<User> Users { get; set; }

    // OBE-03: no hard-coded connection string. Options are supplied through DI from configuration
    // (ConnectionStrings:MvcTest via User Secrets or the ConnectionStrings__MvcTest environment variable).

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CollegeGoal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__college___3213E83F492B08D5");

            entity.ToTable("college_goals");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(50)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.DescriptionAr).HasColumnName("description_ar");
            entity.Property(e => e.DescriptionEn).HasColumnName("description_en");
            entity.Property(e => e.TitleAr)
                .HasMaxLength(255)
                .HasColumnName("title_ar");
            entity.Property(e => e.TitleEn)
                .HasMaxLength(255)
                .HasColumnName("title_en");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");
        });

        modelBuilder.Entity<CollegeGoalProgramGoal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__college___3213E83F94357F8C");

            entity.ToTable("college_goal_program_goal");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CollegeGoalId).HasColumnName("college_goal_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.ProgramGoalId).HasColumnName("program_goal_id");

            entity.HasOne(d => d.CollegeGoal).WithMany(p => p.CollegeGoalProgramGoals)
                .HasForeignKey(d => d.CollegeGoalId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__college_g__colle__5812160E");

            entity.HasOne(d => d.ProgramGoal).WithMany(p => p.CollegeGoalProgramGoals)
                .HasForeignKey(d => d.ProgramGoalId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__college_g__progr__59063A47");
        });

        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__courses__3213E83FD13C0853");

            entity.ToTable("courses");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(50)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            // OBE-19: scale 2 so fractional marks (e.g. 87.5) are stored; was decimal(18, 0), which dropped the fraction.
            entity.Property(e => e.Mark)
                .HasColumnType("decimal(18, 2)")
                .HasColumnName("mark");
            entity.Property(e => e.NameAr)
                .HasMaxLength(255)
                .HasColumnName("name_ar");
            entity.Property(e => e.NameEn)
                .HasMaxLength(255)
                .HasColumnName("name_en");
            entity.Property(e => e.ProgramId).HasColumnName("program_id");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Program).WithMany(p => p.Courses)
                .HasForeignKey(d => d.ProgramId)
                // Phase 16.7 (IP16-D5, IP14): deleting a program must never delete its courses (and their CLOs) silently.
                // ON DELETE NO ACTION: a program that still has courses is refused by the database.
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK__courses__program__4F7CD00D");
        });

        modelBuilder.Entity<CourseGoal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__course_g__3213E83FDB9C7584");

            entity.ToTable("course_goals");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(50)
                .HasColumnName("code");
            entity.Property(e => e.CourseId).HasColumnName("course_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.DescriptionAr).HasColumnName("description_ar");
            entity.Property(e => e.DescriptionEn).HasColumnName("description_en");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Course).WithMany(p => p.CourseGoals)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__course_go__cours__5441852A");
        });

        modelBuilder.Entity<CourseInstructor>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__course_i__3213E83FA3D86B8C");

            entity.ToTable("course_instructors");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CourseId).HasColumnName("course_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.EndedAt).HasColumnName("ended_at");
            entity.Property(e => e.CourseSectionId).HasColumnName("course_section_id");
            entity.Property(e => e.InstructorId).HasColumnName("instructor_id");
            entity.Property(e => e.Semester)
                .HasMaxLength(50)
                .HasColumnName("semester");

            entity.HasOne(d => d.Course).WithMany(p => p.CourseInstructors)
                .HasForeignKey(d => d.CourseId)
                // O15: a course with instructor assignments cannot be deleted.
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK__course_in__cours__628FA481");

            entity.HasOne(d => d.Instructor).WithMany(p => p.CourseInstructors)
                .HasForeignKey(d => d.InstructorId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK__course_in__instr__6383C8BA");

            // Target of course_sections' foreign key: a section's instructor must be assigned to the section's course (C1).
            entity.HasAlternateKey(e => new { e.Id, e.CourseId }).HasName("AK_course_instructors_id_course_id");

            entity.HasOne(d => d.CourseSection).WithMany(p => p.InstructorPeriods)
                .HasForeignKey(d => d.CourseSectionId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_instructors_course_sections");

            // At most one open period per section. Ended periods are unlimited, so the history is never overwritten.
            entity.HasIndex(e => e.CourseSectionId, "UX_course_instructors_open_section")
                .IsUnique()
                .HasFilter("[ended_at] IS NULL AND [course_section_id] IS NOT NULL");
        });

        modelBuilder.Entity<CourseSection>(entity =>
        {
            entity.ToTable("course_sections", t =>
            {
                t.HasCheckConstraint("CK_course_sections_academic_year", "[academic_year] LIKE '[0-9][0-9][0-9][0-9]/[0-9][0-9][0-9][0-9]'");
                t.HasCheckConstraint("CK_course_sections_semester", "[semester] IN ('First', 'Second', 'Summer')");
                t.HasCheckConstraint("CK_course_sections_section_number", "LEN([section_number]) > 0");
            });

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CourseId).HasColumnName("course_id");
            entity.Property(e => e.AcademicYear).HasMaxLength(9).HasColumnName("academic_year");
            entity.Property(e => e.Semester).HasMaxLength(10).HasColumnName("semester");
            entity.Property(e => e.SectionNumber).HasMaxLength(20).HasColumnName("section_number");
            entity.Property(e => e.CourseInstructorId).HasColumnName("course_instructor_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

            entity.HasIndex(e => new { e.CourseId, e.AcademicYear, e.Semester, e.SectionNumber }, "UX_course_sections_course_term_number").IsUnique();

            // Target of course_enrollments' foreign key (Q1, option 1).
            entity.HasAlternateKey(e => new { e.Id, e.CourseId, e.AcademicYear, e.Semester }).HasName("AK_course_sections_id_course_term");

            entity.HasOne(d => d.Course).WithMany(p => p.CourseSections)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_sections_courses");

            entity.HasOne(d => d.CourseInstructor).WithMany(p => p.CourseSections)
                .HasForeignKey(d => new { d.CourseInstructorId, d.CourseId })
                .HasPrincipalKey(p => new { p.Id, p.CourseId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_sections_course_instructors");
        });

        modelBuilder.Entity<CourseEnrollment>(entity =>
        {
            entity.ToTable("course_enrollments", t =>
            {
                t.HasCheckConstraint("CK_course_enrollments_status", "[status] IN ('Active', 'Withdrawn', 'Completed')");
                t.HasCheckConstraint("CK_course_enrollments_override",
                    "([out_of_program] = 0 AND [override_by_user_id] IS NULL AND [override_reason] IS NULL) OR " +
                    "([out_of_program] = 1 AND [override_by_user_id] IS NOT NULL AND LEN([override_reason]) > 0)");
            });

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.CourseSectionId).HasColumnName("course_section_id");
            entity.Property(e => e.CourseId).HasColumnName("course_id");
            entity.Property(e => e.AcademicYear).HasMaxLength(9).HasColumnName("academic_year");
            entity.Property(e => e.Semester).HasMaxLength(10).HasColumnName("semester");
            entity.Property(e => e.Status).HasMaxLength(20).HasColumnName("status");
            entity.Property(e => e.OutOfProgram).HasColumnName("out_of_program");
            entity.Property(e => e.OverrideByUserId).HasColumnName("override_by_user_id");
            entity.Property(e => e.OverrideReason).HasMaxLength(500).HasColumnName("override_reason");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");

            // A10: one record per student and section, whatever its status.
            entity.HasIndex(e => new { e.StudentId, e.CourseSectionId }, "UX_course_enrollments_student_section").IsUnique();
            // O3: one section of a course per term, unless the earlier enrollment was withdrawn.
            entity.HasIndex(e => new { e.StudentId, e.CourseId, e.AcademicYear, e.Semester }, "UX_course_enrollments_student_course_term")
                .IsUnique()
                .HasFilter("[status] <> 'Withdrawn'");

            entity.HasOne(d => d.Student).WithMany(p => p.CourseEnrollments)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_enrollments_students");

            entity.HasOne(d => d.OverrideByUser).WithMany()
                .HasForeignKey(d => d.OverrideByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_enrollments_override_users");

            entity.HasOne(d => d.CourseSection).WithMany(p => p.Enrollments)
                .HasForeignKey(d => new { d.CourseSectionId, d.CourseId, d.AcademicYear, d.Semester })
                .HasPrincipalKey(p => new { p.Id, p.CourseId, p.AcademicYear, p.Semester })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_course_enrollments_course_sections");
        });

        modelBuilder.Entity<Program>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__programs__3213E83F7C32F630");

            entity.ToTable("programs");

            entity.HasIndex(e => e.Code, "UQ__programs__357D4CF9C9C8BE4E").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(50)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.IsActive).HasColumnName("isActive");
            entity.Property(e => e.NameAr)
                .HasMaxLength(255)
                .HasColumnName("name_ar");
            entity.Property(e => e.NameEn)
                .HasMaxLength(255)
                .HasColumnName("name_en");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");
        });

        modelBuilder.Entity<ProgramGoal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__program___3213E83F20BAA779");

            entity.ToTable("program_goals");

            // D-2: a PLO code is used once in a program; another program may use the same code. Both columns are nullable, and
            // SQL Server treats equal NULLs as duplicates, so rows without a program or a code are left out.
            entity.HasIndex(e => new { e.ProgramId, e.Code }, "UX_program_goals_program_id_code")
                .IsUnique()
                .HasFilter("[program_id] IS NOT NULL AND [code] IS NOT NULL");
            // Already in the database. Declared because EF Core would otherwise drop it as covered by the index above, which
            // is filtered.
            entity.HasIndex(e => e.ProgramId, "IX_program_goals_program_id");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(50)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.DescriptionAr).HasColumnName("description_ar");
            entity.Property(e => e.DescriptionEn).HasColumnName("description_en");
            entity.Property(e => e.ProgramId).HasColumnName("program_id");
            entity.Property(e => e.TitleAr)
                .HasMaxLength(255)
                .HasColumnName("title_ar");
            entity.Property(e => e.TitleEn)
                .HasMaxLength(255)
                .HasColumnName("title_en");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Program).WithMany(p => p.ProgramGoals)
                .HasForeignKey(d => d.ProgramId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__program_g__progr__4AB81AF0");
        });

        // Phase 13.2 (PC-R6 to PC-R8): composite key, CreatedAt only, and no cascade in either direction, so a program or
        // course with links cannot be deleted and unlinking never deletes the course.
        modelBuilder.Entity<ProgramCourse>(entity =>
        {
            entity.HasKey(e => new { e.ProgramId, e.CourseId });

            entity.ToTable("program_courses");

            entity.HasIndex(e => e.CourseId, "IX_program_courses_course_id");

            entity.Property(e => e.ProgramId).HasColumnName("program_id");
            entity.Property(e => e.CourseId).HasColumnName("course_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");

            entity.HasOne(d => d.Program).WithMany(p => p.ProgramCourses)
                .HasForeignKey(d => d.ProgramId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_courses_programs_program_id");

            entity.HasOne(d => d.Course).WithMany(p => p.ProgramCourses)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_courses_courses_course_id");
        });

        // A11, D2, D16. No cascade: an account or program with any assignment on record cannot be deleted (D10, D15).
        modelBuilder.Entity<ProgramCoordinator>(entity =>
        {
            entity.ToTable("program_coordinators", t => t.HasCheckConstraint("CK_program_coordinators_end",
                "([ended_at] IS NULL AND [ended_by_user_id] IS NULL) OR ([ended_at] IS NOT NULL AND [ended_by_user_id] IS NOT NULL)"));

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.ProgramId).HasColumnName("program_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.EndedAt).HasColumnName("ended_at");
            entity.Property(e => e.EndedByUserId).HasColumnName("ended_by_user_id");

            // At most one assignment in force per coordinator and program. Ended ones are unlimited.
            entity.HasIndex(e => new { e.UserId, e.ProgramId }, "UX_program_coordinators_open")
                .IsUnique()
                .HasFilter("[ended_at] IS NULL");
            // The filtered index does not cover ended rows, which the delete checks and the foreign keys look for.
            entity.HasIndex(e => e.UserId, "IX_program_coordinators_user_id");
            entity.HasIndex(e => e.ProgramId, "IX_program_coordinators_program_id");
            entity.HasIndex(e => e.CreatedByUserId, "IX_program_coordinators_created_by_user_id");
            entity.HasIndex(e => e.EndedByUserId, "IX_program_coordinators_ended_by_user_id");

            entity.HasOne(d => d.User).WithMany(p => p.CoordinatorAssignments)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_coordinators_users");

            entity.HasOne(d => d.Program).WithMany(p => p.ProgramCoordinators)
                .HasForeignKey(d => d.ProgramId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_coordinators_programs");

            entity.HasOne(d => d.CreatedByUser).WithMany()
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_coordinators_created_by_users");

            entity.HasOne(d => d.EndedByUser).WithMany()
                .HasForeignKey(d => d.EndedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_program_coordinators_ended_by_users");
        });

        modelBuilder.Entity<ProgramGoalCourseGoal>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__program___3213E83F734E1A3D");

            entity.ToTable("program_goal_course_goal");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CorrelationLevel)
                .HasMaxLength(10)
                .HasColumnName("correlation_level");
            entity.Property(e => e.CourseGoalId).HasColumnName("course_goal_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.ProgramGoalId).HasColumnName("program_goal_id");

            entity.HasOne(d => d.CourseGoal).WithMany(p => p.ProgramGoalCourseGoals)
                .HasForeignKey(d => d.CourseGoalId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK__program_g__cours__5EBF139D");

            entity.HasOne(d => d.ProgramGoal).WithMany(p => p.ProgramGoalCourseGoals)
                .HasForeignKey(d => d.ProgramGoalId)
                .HasConstraintName("FK__program_g__progr__5DCAEF64");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__users__3213E83F3BABA6E7");

            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "UQ__users__AB6E61649D689533").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(255)
                .HasColumnName("email");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.NameAr)
                .HasMaxLength(255)
                .HasColumnName("name_ar");
            entity.Property(e => e.NameEn)
                .HasMaxLength(255)
                .HasColumnName("name_en");
            entity.Property(e => e.Password)
                .HasMaxLength(255)
                .HasColumnName("password");
            entity.Property(e => e.ProgramId).HasColumnName("program_id");
            entity.Property(e => e.Role)
                .HasMaxLength(20)
                .HasDefaultValue("Instructor")
                .HasColumnName("role");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Program).WithMany(p => p.Users)
                .HasForeignKey(d => d.ProgramId)
                .HasConstraintName("FK__users__program_i__45F365D3");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
