using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models.Inputs;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // AI assistant. Admin, ProgramCoordinator and Instructor can ask general OBE questions; an Instructor can also get CLO
    // suggestions for the courses assigned to them. A Student has no access to any action (AppPolicies.AssistantUsers).
    // Questions and replies are not stored or logged, and no action here writes to the database.
    // Program outcome (PLO) and mapping tools for coordinators wait for the program_coordinators assignment (A11):
    // users.program_id is an affiliation only and must not be used as permission.
    // Antiforgery: the global AutoValidateAntiforgeryToken filter (Program.cs) covers every POST.
    [Authorize(Policy = AppPolicies.AssistantUsers)]
    public class AssistantController : Controller
    {
        // Also used by _Layout for the input's maxlength.
        public const int MaxMessageLength = 2000;
        private const int MessagesPerMinute = 10;
        private const int MaxAvoidItems = 20;

        // One limit per signed-in user, shared by all AI requests. It is checked here and not by UseRateLimiter, which runs before
        // UseAuthentication and so cannot know the user. Kept in memory: it restarts with the application
        // and is separate on each server instance.
        private static readonly PartitionedRateLimiter<string> UserLimiter =
            PartitionedRateLimiter.Create<string, string>(userId =>
                RateLimitPartition.GetSlidingWindowLimiter(userId, _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = MessagesPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));

        private readonly GeminiChatService _chat;
        private readonly OutcomeAssistantService _outcomes;

        public AssistantController(GeminiChatService chat, OutcomeAssistantService outcomes)
        {
            _chat = chat;
            _outcomes = outcomes;
        }

        [HttpPost]
        [RequestSizeLimit(32 * 1024)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Ask([FromForm] string? message, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var question = message?.Trim();
            if (string.IsNullOrEmpty(question))
            {
                return Error(StatusCodes.Status400BadRequest, "Please enter a question.", "يرجى كتابة سؤال.");
            }
            if (question.Length > MaxMessageLength)
            {
                return Error(StatusCodes.Status400BadRequest,
                    $"The question is too long. The limit is {MaxMessageLength} characters.",
                    $"السؤال طويل جداً. الحد الأقصى {MaxMessageLength} حرف.");
            }

            var limited = CheckLimit(userId);
            if (limited != null)
            {
                return limited;
            }

            var result = await _chat.AskAsync(
                question,
                User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
                UiLanguage.Code(HttpContext),
                cancellationToken);

            return result.Status == GeminiChatStatus.Success
                ? Ok(new { reply = result.Text, truncated = result.Truncated })
                : ProviderError(result.Status);
        }

        // The instructor's assigned courses and their CLOs, for the CLO assistant's lists.
        [HttpGet]
        [Authorize(Policy = AppPolicies.InstructorOnly)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> CloCourses(CancellationToken cancellationToken) =>
            Ok(new
            {
                courses = await _outcomes.CoursesAsync(User, cancellationToken),
                vagueVerbs = OutcomeAssistantService.VagueVerbs
            });

        // Suggestions only: nothing is saved here.
        [HttpPost]
        [Authorize(Policy = AppPolicies.InstructorOnly)]
        [RequestSizeLimit(96 * 1024)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> SuggestClos([FromForm] SuggestClosInput input, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }
            if (input.CourseId <= 0)
            {
                return Error(StatusCodes.Status400BadRequest, "Please choose a course.", "يرجى اختيار مقرر.");
            }
            var description = input.Description?.Trim();
            var details = input.Details?.Trim();
            if (string.IsNullOrEmpty(description))
            {
                return Error(StatusCodes.Status400BadRequest,
                    "Please enter a short course description.", "يرجى كتابة وصف مختصر للمقرر.");
            }
            if (description.Length > MaxMessageLength || details?.Length > MaxMessageLength)
            {
                return TextTooLong();
            }
            var levels = (input.Levels ?? new())
                .Select(l => OutcomeAssistantService.Canonical(OutcomeAssistantService.BloomLevels, l))
                .Distinct().ToList();
            if (levels.Count == 0 || levels.Contains(null))
            {
                return Error(StatusCodes.Status400BadRequest,
                    "Please choose at least one valid Bloom level.", "يرجى اختيار مستوى واحد صحيح على الأقل من مستويات بلوم.");
            }
            var avoid = (input.Avoid ?? new()).OfType<string>().Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            if (avoid.Count > MaxAvoidItems || avoid.Any(a => a.Length > OutcomeAssistantService.MaxDescriptionLength))
            {
                return TextTooLong();
            }

            // O20: a course that is not assigned to the instructor is refused in the same way as one that does not exist.
            var course = await _outcomes.FindCourseAsync(User, input.CourseId, cancellationToken);
            if (course == null)
            {
                return Forbid();
            }
            var limited = CheckLimit(userId);
            if (limited != null)
            {
                return limited;
            }

            var result = await _outcomes.SuggestAsync(
                course, description, details, levels.OfType<string>().ToList(), avoid, cancellationToken);
            return result.Status == GeminiChatStatus.Success
                ? Ok(new { suggestions = result.Value })
                : ProviderError(result.Status);
        }

        // Comments and one improved version of an existing CLO. The CLO itself is not changed here.
        [HttpPost]
        [Authorize(Policy = AppPolicies.InstructorOnly)]
        [RequestSizeLimit(32 * 1024)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> ReviewClo([FromForm] ReviewCloInput input, CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }
            if (input.CourseGoalId <= 0)
            {
                return Error(StatusCodes.Status400BadRequest, "Please choose a CLO.", "يرجى اختيار مخرج.");
            }
            var description = input.Description?.Trim();
            if (description?.Length > MaxMessageLength)
            {
                return TextTooLong();
            }

            var course = await _outcomes.FindCourseOfCloAsync(User, input.CourseGoalId, cancellationToken);
            var clo = course?.Clos.FirstOrDefault(c => c.Id == input.CourseGoalId);
            if (course == null || clo == null)
            {
                return Forbid();
            }
            var limited = CheckLimit(userId);
            if (limited != null)
            {
                return limited;
            }

            var result = await _outcomes.ReviewAsync(course, clo, description, UiLanguage.Code(HttpContext), cancellationToken);
            return result.Status == GeminiChatStatus.Success
                ? Ok(new { comments = result.Value!.Comments, suggestion = result.Value.Suggestion })
                : ProviderError(result.Status);
        }

        // Null when the user may send another request now.
        private ObjectResult? CheckLimit(string userId)
        {
            using var lease = UserLimiter.AttemptAcquire(userId);
            if (lease.IsAcquired)
            {
                return null;
            }
            var wait = lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                ? retryAfter
                : TimeSpan.FromMinutes(1);
            Response.Headers.RetryAfter =
                ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return Error(StatusCodes.Status429TooManyRequests,
                $"You can send {MessagesPerMinute} messages per minute. Please wait a little and try again.",
                $"يمكنك إرسال {MessagesPerMinute} رسائل في الدقيقة. يرجى الانتظار قليلاً ثم المحاولة مرة أخرى.");
        }

        private ObjectResult TextTooLong() =>
            Error(StatusCodes.Status400BadRequest,
                $"The text is too long. The limit is {MaxMessageLength} characters for each field.",
                $"النص طويل جداً. الحد الأقصى {MaxMessageLength} حرف لكل حقل.");

        // A provider 401/403 is never passed on as such: the page would read it as an expired OBE session.
        private ObjectResult ProviderError(GeminiChatStatus status) =>
            status switch
            {
                GeminiChatStatus.NotConfigured => Error(StatusCodes.Status503ServiceUnavailable,
                    "The assistant is not set up on this server.",
                    "لم يتم إعداد المساعد على هذا الخادم."),
                GeminiChatStatus.RequestRejected or GeminiChatStatus.AccessDenied => Error(StatusCodes.Status502BadGateway,
                    "The AI service did not accept the request. Its configuration needs to be checked.",
                    "لم تقبل خدمة الذكاء الاصطناعي الطلب. يجب مراجعة إعداداتها."),
                GeminiChatStatus.QuotaExceeded => Error(StatusCodes.Status503ServiceUnavailable,
                    "The AI service has reached its usage limit. Please try again later.",
                    "بلغت خدمة الذكاء الاصطناعي حد الاستخدام. يرجى المحاولة لاحقاً."),
                GeminiChatStatus.Blocked => Error(StatusCodes.Status422UnprocessableEntity,
                    "The AI service cannot answer this question. Please rephrase it.",
                    "لا يمكن لخدمة الذكاء الاصطناعي الإجابة عن هذا السؤال. يرجى إعادة صياغته."),
                GeminiChatStatus.OutputLimitReached => Error(StatusCodes.Status502BadGateway,
                    "The answer was too long to complete. Please ask a more specific question.",
                    "كانت الإجابة أطول من الحد المسموح. يرجى طرح سؤال أكثر تحديداً."),
                GeminiChatStatus.EmptyReply => Error(StatusCodes.Status502BadGateway,
                    "The AI service returned no answer. Please try again.",
                    "لم ترجع خدمة الذكاء الاصطناعي إجابة. يرجى المحاولة مرة أخرى."),
                GeminiChatStatus.InvalidReply => Error(StatusCodes.Status502BadGateway,
                    "The AI service returned suggestions that could not be used. Please try again.",
                    "أرجعت خدمة الذكاء الاصطناعي اقتراحات غير صالحة للاستخدام. يرجى المحاولة مرة أخرى."),
                GeminiChatStatus.TimedOut => Error(StatusCodes.Status504GatewayTimeout,
                    "The AI service took too long to answer. Please try again.",
                    "استغرقت خدمة الذكاء الاصطناعي وقتاً طويلاً. يرجى المحاولة مرة أخرى."),
                _ => Error(StatusCodes.Status503ServiceUnavailable,
                    "The AI service is not available now. Please try again later.",
                    "خدمة الذكاء الاصطناعي غير متاحة الآن. يرجى المحاولة لاحقاً.")
            };

        private ObjectResult Error(int statusCode, string english, string arabic) =>
            StatusCode(statusCode, new { error = UiLanguage.IsArabic(HttpContext) ? arabic : english });
    }
}
