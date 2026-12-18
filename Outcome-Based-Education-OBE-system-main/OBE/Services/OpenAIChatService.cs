
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OBE.Services
{
    public class OpenAIChatService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<OpenAIChatService> _logger;

        public OpenAIChatService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<OpenAIChatService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<string> GetResponseAsync(
            string message,
            CancellationToken cancellationToken = default)
        {
            var apiKey = _configuration["OpenAI:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "OpenAI API key is not configured.");
            }

            var model = _configuration["OpenAI:Model"]
                        ?? "gpt-6.3-astra";

            var requestBody = new
            {
                model,
                input = message,
                store = false
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "responses");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json");

            using var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "OpenAI API returned status code {StatusCode}.",
                    (int)response.StatusCode);

                throw new HttpRequestException(
                    $"OpenAI API request failed with status code {(int)response.StatusCode}.");
            }

            await using var responseStream =
                await response.Content.ReadAsStreamAsync(cancellationToken);

            using var json = await JsonDocument.ParseAsync(
                responseStream,
                cancellationToken: cancellationToken);

            var output = new StringBuilder();

            if (json.RootElement.TryGetProperty("output", out var items))
            {
                foreach (var item in items.EnumerateArray())
                {
                    if (!item.TryGetProperty("content", out var content))
                        continue;

                    foreach (var part in content.EnumerateArray())
                    {
                        if (part.TryGetProperty("type", out var type)
                            && type.GetString() == "output_text"
                            && part.TryGetProperty("text", out var text))
                        {
                            output.Append(text.GetString());
                        }
                    }
                }
            }

            return output.Length > 0
                ? output.ToString()
                : "No text response was returned.";
        }
    }
}
