using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OBE.Models;

namespace OBE.Services
{
    public sealed record CloSuggestion(string Category, string BloomLevel, string DescriptionEn, string DescriptionAr);

    public sealed record CloReview(IReadOnlyList<string> Comments, CloSuggestion Suggestion);

    /// <param name="Value">Set only when <paramref name="Status"/> is Success.</param>
    public sealed record OutcomeResult<T>(GeminiChatStatus Status, T? Value = null) where T : class;

    public sealed record AssistantClo(int Id, string? Code, string? DescriptionEn, string? DescriptionAr);

    public sealed record AssistantCourse(int Id, string? Code, string? NameEn, string? NameAr, IReadOnlyList<AssistantClo> Clos);

    /// <summary>
    /// CLO suggestions and reviews for instructors. Every read goes through CourseAssignmentScope, so only text of the
    /// user's own courses can reach the model. It never writes: an accepted suggestion is saved by the instructor through
    /// CourseGoalController, which applies its own checks. Model output is untrusted and is validated here.
    /// </summary>
    public class OutcomeAssistantService
    {
        public static readonly IReadOnlyList<string> Categories = new[] { "Knowledge", "Skills", "Competencies" };

        /// <summary>Bloom's Taxonomy, lowest level first. Shown during the review only; it is not stored.</summary>
        public static readonly IReadOnlyList<string> BloomLevels =
            new[] { "Remember", "Understand", "Apply", "Analyze", "Evaluate", "Create" };

        /// <summary>Opening words that cannot be measured. The page warns about them, also after an edit.</summary>
        public static readonly IReadOnlyList<string> VagueVerbs = new[]
        {
            "understand", "know", "learn", "appreciate", "comprehend", "realize", "realise", "grasp", "become", "be",
            "يفهم", "يعرف", "يدرك", "يتعلم", "يستوعب", "يلم", "فهم", "معرفة", "إدراك"
        };

        public const int MaxSuggestions = 9;
        public const int MaxDescriptionLength = 600;
        private const int MaxComments = 5;
        private const int MaxExistingClos = 30;
        private const string InstructionsResource = "OBE.OutcomeInstructions.md";

        private static readonly Lazy<string?> Instructions = new(() => GeminiChatService.LoadInstructions(InstructionsResource));
        // Sent as an API request body, not as HTML, so Arabic does not need escaping.
        private static readonly JsonSerializerOptions DataOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        private static readonly Regex HtmlTag = new("<[a-zA-Z/!]", RegexOptions.CultureInvariant);
        private static readonly Regex Latin = new("[A-Za-z]", RegexOptions.CultureInvariant);
        private static readonly Regex Arabic = new("[\u0600-\u06FF]", RegexOptions.CultureInvariant);

        private readonly AppDbContext _db;
        private readonly GeminiChatService _chat;
        private readonly ILogger<OutcomeAssistantService> _logger;

        public OutcomeAssistantService(AppDbContext db, GeminiChatService chat, ILogger<OutcomeAssistantService> logger)
        {
            _db = db;
            _chat = chat;
            _logger = logger;
        }

        /// <summary>The courses the user may manage CLOs for, with those CLOs.</summary>
        public async Task<IReadOnlyList<AssistantCourse>> CoursesAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
            await Project(CourseAssignmentScope.CoursesFor(_db, user).OrderBy(c => c.Code)).ToListAsync(cancellationToken);

        /// <summary>One of the user's courses, or null when it does not exist or is not theirs.</summary>
        public Task<AssistantCourse?> FindCourseAsync(ClaimsPrincipal user, int courseId, CancellationToken cancellationToken) =>
            Project(CourseAssignmentScope.CoursesFor(_db, user).Where(c => c.Id == courseId)).FirstOrDefaultAsync(cancellationToken);

        /// <summary>The course of one of the user's CLOs, or null when the CLO does not exist or is not theirs.</summary>
        public async Task<AssistantCourse?> FindCourseOfCloAsync(ClaimsPrincipal user, int courseGoalId, CancellationToken cancellationToken)
        {
            var courseId = await CourseAssignmentScope.CourseGoalsFor(_db, user)
                .Where(g => g.Id == courseGoalId)
                .Select(g => g.CourseId)
                .FirstOrDefaultAsync(cancellationToken);
            return courseId == null ? null : await FindCourseAsync(user, courseId.Value, cancellationToken);
        }

        private static IQueryable<AssistantCourse> Project(IQueryable<Course> courses) =>
            courses.AsNoTracking().Select(c => new AssistantCourse(c.Id, c.Code, c.NameEn, c.NameAr,
                c.CourseGoals.OrderBy(g => g.Code)
                    .Select(g => new AssistantClo(g.Id, g.Code, g.DescriptionEn, g.DescriptionAr)).ToList()));

        /// <param name="course">From FindCourseAsync, so already authorized.</param>
        /// <param name="description">Short course description written by the instructor.</param>
        /// <param name="details">Optional extra information.</param>
        /// <param name="levels">Canonical Bloom levels; suggestions of another level are dropped.</param>
        /// <param name="avoid">Earlier suggestions that must not be repeated.</param>
        /// <param name="cancellationToken">Cancelled when the browser drops the request.</param>
        public async Task<OutcomeResult<IReadOnlyList<CloSuggestion>>> SuggestAsync(
            AssistantCourse course,
            string description,
            string? details,
            IReadOnlyCollection<string> levels,
            IReadOnlyCollection<string> avoid,
            CancellationToken cancellationToken)
        {
            var reply = await AskAsync(new
            {
                task = "generate",
                courseNameEn = course.NameEn,
                courseNameAr = course.NameAr,
                description,
                details,
                bloomLevels = levels,
                existingClos = course.Clos.Take(MaxExistingClos).Select(c => Shorten(c.DescriptionEn ?? c.DescriptionAr)),
                avoid
            }, cancellationToken);
            if (reply.Status != GeminiChatStatus.Success)
            {
                return new(reply.Status);
            }

            var seen = new HashSet<string>(
                avoid.Concat(course.Clos.Select(c => c.DescriptionEn ?? "")).Select(ComparisonKey));
            var suggestions = Parse(reply.Text!, root =>
                root.TryGetProperty("clos", out var clos) && clos.ValueKind == JsonValueKind.Array
                    ? clos.EnumerateArray().Select(ReadSuggestion).OfType<CloSuggestion>()
                        .Where(s => levels.Contains(s.BloomLevel) && seen.Add(ComparisonKey(s.DescriptionEn)))
                        .Take(MaxSuggestions).ToList()
                    : null);
            if (suggestions is not { Count: > 0 })
            {
                _logger.LogWarning("The CLO suggestions from the AI service were not usable.");
                return new(GeminiChatStatus.InvalidReply);
            }
            return new(GeminiChatStatus.Success, suggestions);
        }

        /// <param name="course">From FindCourseOfCloAsync, so already authorized.</param>
        /// <param name="clo">One of the course's CLOs.</param>
        /// <param name="description">Optional course description.</param>
        /// <param name="uiLanguage">"ar" or "en": the language of the comments.</param>
        /// <param name="cancellationToken">Cancelled when the browser drops the request.</param>
        public async Task<OutcomeResult<CloReview>> ReviewAsync(
            AssistantCourse course,
            AssistantClo clo,
            string? description,
            string uiLanguage,
            CancellationToken cancellationToken)
        {
            var reply = await AskAsync(new
            {
                task = "review",
                courseNameEn = course.NameEn,
                courseNameAr = course.NameAr,
                description,
                clo = new { descriptionEn = clo.DescriptionEn, descriptionAr = clo.DescriptionAr },
                commentLanguage = uiLanguage == "ar" ? "Arabic" : "English"
            }, cancellationToken);
            if (reply.Status != GeminiChatStatus.Success)
            {
                return new(reply.Status);
            }

            var review = Parse(reply.Text!, root =>
            {
                var suggestion = root.TryGetProperty("suggestion", out var item) ? ReadSuggestion(item) : null;
                if (suggestion == null)
                {
                    return null;
                }
                var comments = root.TryGetProperty("comments", out var list) && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().Select(ReadText).OfType<string>().Take(MaxComments).ToList()
                    : new List<string>();
                return new CloReview(comments, suggestion);
            });
            if (review == null)
            {
                _logger.LogWarning("The CLO review from the AI service was not usable.");
                return new(GeminiChatStatus.InvalidReply);
            }
            return new(GeminiChatStatus.Success, review);
        }

        private async Task<GeminiChatResult> AskAsync(object data, CancellationToken cancellationToken)
        {
            var instructions = Instructions.Value;
            if (instructions == null)
            {
                _logger.LogError("The embedded CLO instructions are missing.");
                return new GeminiChatResult(GeminiChatStatus.NotConfigured);
            }
            var reply = await _chat.AskForJsonAsync(instructions, JsonSerializer.Serialize(data, DataOptions), cancellationToken);
            // JSON that was cut off cannot be read.
            return reply.Truncated ? new GeminiChatResult(GeminiChatStatus.OutputLimitReached) : reply;
        }

        // Null when the text is not the expected JSON object.
        private static T? Parse<T>(string text, Func<JsonElement, T?> read) where T : class
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                return document.RootElement.ValueKind == JsonValueKind.Object ? read(document.RootElement) : null;
            }
            // InvalidOperationException: a string with an invalid surrogate pair.
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                return null;
            }
        }

        // Null when a field is missing, has a value outside the allowed list, or is not usable text in its language.
        private static CloSuggestion? ReadSuggestion(JsonElement item)
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            var category = Canonical(Categories, Field("category"));
            var level = Canonical(BloomLevels, Field("bloomLevel"));
            var english = Field("descriptionEn");
            var arabic = Field("descriptionAr");
            return category != null && level != null
                && english != null && Latin.IsMatch(english) && arabic != null && Arabic.IsMatch(arabic)
                ? new CloSuggestion(category, level, english, arabic)
                : null;

            string? Field(string name) => item.TryGetProperty(name, out var value) ? ReadText(value) : null;
        }

        // Plain text on one line. Text with HTML tags or over the limit is refused, not repaired.
        private static string? ReadText(JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            var text = OneLine(value.GetString()!);
            return text.Length is > 0 and <= MaxDescriptionLength && !HtmlTag.IsMatch(text) ? text : null;
        }

        /// <summary>The value as written in the list, or null when it is not in it.</summary>
        public static string? Canonical(IReadOnlyList<string> allowed, string? value) =>
            allowed.FirstOrDefault(a => string.Equals(a, value?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static string OneLine(string text) =>
            string.Join(' ', new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));

        private static string ComparisonKey(string text) => OneLine(text).TrimEnd('.').ToUpperInvariant();

        private static string? Shorten(string? text) =>
            text is { Length: > MaxDescriptionLength } ? text[..MaxDescriptionLength] : text;
    }
}
