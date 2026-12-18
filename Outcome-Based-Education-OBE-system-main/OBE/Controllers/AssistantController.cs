using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // AI assistant, phase 1: general OBE questions only. Questions and replies are not stored or logged, and the
    // controller has no database access. Admin only for now: public registration creates Instructor accounts, so
    // AdminOrInstructor would open the assistant to anyone who registers.
    // Antiforgery: the global AutoValidateAntiforgeryToken filter (Program.cs) covers this POST.
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class AssistantController : Controller
    {
        // Also used by _Layout for the input's maxlength.
        public const int MaxMessageLength = 2000;
        private const int MessagesPerMinute = 10;

        // One limit per signed-in user. It is checked here and not by UseRateLimiter, which runs before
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

        public AssistantController(GeminiChatService chat)
        {
            _chat = chat;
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

            using var lease = UserLimiter.AttemptAcquire(userId);
            if (!lease.IsAcquired)
            {
                var wait = lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? retryAfter
                    : TimeSpan.FromMinutes(1);
                Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                return Error(StatusCodes.Status429TooManyRequests,
                    $"You can send {MessagesPerMinute} messages per minute. Please wait a little and try again.",
                    $"يمكنك إرسال {MessagesPerMinute} رسائل في الدقيقة. يرجى الانتظار قليلاً ثم المحاولة مرة أخرى.");
            }

            var result = await _chat.AskAsync(
                question,
                User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
                UiLanguage.Code(HttpContext),
                cancellationToken);

            // A provider 401/403 is never passed on as such: the page would read it as an expired OBE session.
            return result.Status switch
            {
                GeminiChatStatus.Success => Ok(new { reply = result.Text, truncated = result.Truncated }),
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
                GeminiChatStatus.TimedOut => Error(StatusCodes.Status504GatewayTimeout,
                    "The AI service took too long to answer. Please try again.",
                    "استغرقت خدمة الذكاء الاصطناعي وقتاً طويلاً. يرجى المحاولة مرة أخرى."),
                _ => Error(StatusCodes.Status503ServiceUnavailable,
                    "The AI service is not available now. Please try again later.",
                    "خدمة الذكاء الاصطناعي غير متاحة الآن. يرجى المحاولة لاحقاً.")
            };
        }

        private ObjectResult Error(int statusCode, string english, string arabic) =>
            StatusCode(statusCode, new { error = UiLanguage.IsArabic(HttpContext) ? arabic : english });
    }
}
