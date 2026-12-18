using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OBE.Services
{
    public enum GeminiChatStatus
    {
        Success,
        NotConfigured,
        RequestRejected,
        AccessDenied,
        QuotaExceeded,
        Blocked,
        OutputLimitReached,
        EmptyReply,
        TimedOut,
        Unavailable
    }

    /// <param name="Text">The reply; set only when <paramref name="Status"/> is Success.</param>
    /// <param name="Truncated">The reply stopped at the output limit, so it may be incomplete.</param>
    public sealed record GeminiChatResult(GeminiChatStatus Status, string? Text = null, bool Truncated = false);

    /// <summary>
    /// Sends one question to the Google Gemini generateContent API. Each call is independent: nothing is stored.
    /// It has no database access, so only the question, the fixed instructions, the role and the interface language
    /// leave the server. The API key, the question, the reply and provider error bodies are never logged.
    /// </summary>
    public class GeminiChatService
    {
        // Program.cs hides this header in the HttpClient logs.
        public const string ApiKeyHeader = "x-goog-api-key";

        // Listed on the Gemini API Free Tier on 2026-12-18. Override with Gemini:Model.
        private const string DefaultModel = "gemini-3.8-flash";

        // The limit may also cover the model's thinking tokens, so it is larger than a normal answer needs.
        private const int MaxOutputTokens = 2048;

        private const string InstructionsResource = "OBE.AssistantInstructions.md";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private static readonly Lazy<string?> Instructions = new(LoadInstructions);

        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GeminiChatService> _logger;

        public GeminiChatService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<GeminiChatService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        /// <param name="message">The user's question, already validated.</param>
        /// <param name="userRole">Role from the authenticated claims, never from the browser.</param>
        /// <param name="uiLanguage">"ar" or "en"; used only when the language of the question is unclear.</param>
        /// <param name="cancellationToken">Cancelled when the browser drops the request.</param>
        public async Task<GeminiChatResult> AskAsync(
            string message,
            string userRole,
            string uiLanguage,
            CancellationToken cancellationToken = default)
        {
            var apiKey = _configuration["Gemini:ApiKey"]?.Trim();
            var model = _configuration["Gemini:Model"]?.Trim();
            if (string.IsNullOrEmpty(model))
            {
                model = DefaultModel;
            }

            // Checked here so that a malformed value never reaches a header, a URL or an exception message.
            if (string.IsNullOrEmpty(apiKey) || !apiKey.All(c => c > ' ' && c < 127))
            {
                _logger.LogWarning("Gemini is not configured: Gemini:ApiKey is missing or malformed.");
                return new GeminiChatResult(GeminiChatStatus.NotConfigured);
            }
            if (!model.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.'))
            {
                _logger.LogWarning("Gemini is not configured: Gemini:Model is not a valid model name.");
                return new GeminiChatResult(GeminiChatStatus.NotConfigured);
            }
            var instructions = Instructions.Value;
            if (instructions == null)
            {
                _logger.LogError("The embedded assistant instructions are missing.");
                return new GeminiChatResult(GeminiChatStatus.NotConfigured);
            }

            var systemText = instructions
                .Replace("{{user_role}}", userRole)
                .Replace("{{ui_language}}", uiLanguage == "ar" ? "Arabic" : "English");

            // The question stays in "contents", separate from the instructions.
            var requestBody = new
            {
                system_instruction = new { parts = new[] { new { text = systemText } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = message } } } },
                generationConfig = new
                {
                    maxOutputTokens = MaxOutputTokens,
                    thinkingConfig = new { thinkingLevel = "low" }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, $"models/{model}:generateContent");
            request.Headers.Add(ApiKeyHeader, apiKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

            try
            {
                using var response = await _httpClient.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Gemini API returned status code {StatusCode}.", (int)response.StatusCode);
                    return new GeminiChatResult(MapError(response.StatusCode));
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                var reply = await JsonSerializer.DeserializeAsync<GenerateContentResponse>(
                    stream, JsonOptions, cancellationToken);
                return ReadReply(reply);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Gemini API request timed out.");
                return new GeminiChatResult(GeminiChatStatus.TimedOut);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException)
            {
                // Only the type: a message could quote part of the reply.
                _logger.LogWarning("Gemini API request failed ({ErrorType}).", ex.GetType().Name);
                return new GeminiChatResult(GeminiChatStatus.Unavailable);
            }
        }

        private static GeminiChatStatus MapError(HttpStatusCode statusCode) => (int)statusCode switch
        {
            400 or 404 => GeminiChatStatus.RequestRejected,
            401 or 403 => GeminiChatStatus.AccessDenied,
            429 => GeminiChatStatus.QuotaExceeded,
            408 or 504 => GeminiChatStatus.TimedOut,
            _ => GeminiChatStatus.Unavailable
        };

        private GeminiChatResult ReadReply(GenerateContentResponse? response)
        {
            if (!string.IsNullOrEmpty(response?.PromptFeedback?.BlockReason))
            {
                return new GeminiChatResult(GeminiChatStatus.Blocked);
            }

            var candidate = response?.Candidates?.FirstOrDefault();
            var finishReason = candidate?.FinishReason;
            if (finishReason is "SAFETY" or "RECITATION" or "BLOCKLIST" or "PROHIBITED_CONTENT" or "SPII")
            {
                return new GeminiChatResult(GeminiChatStatus.Blocked);
            }

            // Thought parts are the model's working, not its answer.
            var parts = candidate?.Content?.Parts ?? new List<Part?>();
            var text = string.Concat(parts.Where(p => p != null && p.Thought != true).Select(p => p!.Text)).Trim();
            var truncated = finishReason == "MAX_TOKENS";

            if (text.Length == 0)
            {
                _logger.LogWarning("Gemini API returned no text (output limit reached: {Truncated}).", truncated);
                return new GeminiChatResult(
                    truncated ? GeminiChatStatus.OutputLimitReached : GeminiChatStatus.EmptyReply);
            }
            return new GeminiChatResult(GeminiChatStatus.Success, text, truncated);
        }

        private static string? LoadInstructions()
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(InstructionsResource);
            if (stream == null)
            {
                return null;
            }
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        // Only the response fields that are used.
        private sealed record GenerateContentResponse(List<Candidate?>? Candidates, PromptFeedback? PromptFeedback);
        private sealed record PromptFeedback(string? BlockReason);
        private sealed record Candidate(Content? Content, string? FinishReason);
        private sealed record Content(List<Part?>? Parts);
        private sealed record Part(string? Text, bool? Thought);
    }
}
