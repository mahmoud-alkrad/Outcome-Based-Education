namespace OBE.Security;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Instructor = "Instructor";
    public const string Student = "Student";
    public const string ProgramCoordinator = "ProgramCoordinator";

    /// <summary>The approved roles (A12). Any other stored value is not a role and cannot sign in.</summary>
    public static readonly IReadOnlyList<string> All = new[] { Admin, Instructor, Student, ProgramCoordinator };

    /// <summary>Roles an administrator may give to a new account. Admin is deliberately not included.</summary>
    public static readonly IReadOnlyList<string> Creatable = new[] { Instructor, Student, ProgramCoordinator };

    /// <summary>
    /// Maps a stored role value to a canonical role name. Unknown/empty values return null (O13): they are never
    /// turned into another role, and callers must refuse access until an administrator corrects the role.
    /// </summary>
    public static string? Normalize(string? role) =>
        All.FirstOrDefault(r => string.Equals(r, role?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>HomeController action that is the home page of a role (navigation only; policies enforce access).</summary>
    public static string HomeAction(string? role) => role switch
    {
        Student => "Student",
        ProgramCoordinator => "Coordinator",
        _ => "Index"
    };
}

public static class AppPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string AdminOrInstructor = "AdminOrInstructor";
    public const string InstructorOnly = "InstructorOnly";
    public const string StudentOnly = "StudentOnly";
    public const string ProgramCoordinatorOnly = "ProgramCoordinatorOnly";
    /// <summary>The AI assistant: every role except Student.</summary>
    public const string AssistantUsers = "AssistantUsers";
}
