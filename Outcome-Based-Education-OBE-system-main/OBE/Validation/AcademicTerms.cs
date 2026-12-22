using System.Globalization;
using System.Text.RegularExpressions;

namespace OBE.Validation
{
    // A2: the academic year and semester values used by sections and enrollments.
    public static class AcademicTerms
    {
        public const string First = "First";
        public const string Second = "Second";
        public const string Summer = "Summer";

        /// <summary>In the order they happen within an academic year.</summary>
        public static readonly IReadOnlyList<string> Semesters = new[] { First, Second, Summer };

        private static readonly Regex YearFormat = new(@"^([0-9]{4})/([0-9]{4})\z", RegexOptions.CultureInvariant);

        // YYYY/YYYY, where the second year follows the first.
        public static bool IsValidYear(string? value)
        {
            var match = YearFormat.Match(value ?? "");
            return match.Success
                && int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) == int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1;
        }

        /// <summary>The canonical semester, or null when the value is not one.</summary>
        public static string? NormalizeSemester(string? value) =>
            Semesters.FirstOrDefault(s => string.Equals(s, value?.Trim(), StringComparison.OrdinalIgnoreCase));

        public static int SemesterOrder(string semester) => Semesters.ToList().IndexOf(semester);
    }

    // A3: enrollment statuses.
    public static class EnrollmentStatuses
    {
        public const string Active = "Active";
        public const string Withdrawn = "Withdrawn";
        public const string Completed = "Completed";

        public static readonly IReadOnlyList<string> All = new[] { Active, Withdrawn, Completed };

        /// <summary>The canonical status, or null when the value is not one.</summary>
        public static string? Normalize(string? value) =>
            All.FirstOrDefault(s => string.Equals(s, value?.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
