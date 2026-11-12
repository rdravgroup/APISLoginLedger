using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using store_app_apis.Modal;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace store_app_apis.Service
{
    public class AiChatService : IAiChatService
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<AiChatService> _logger;
            private readonly ITelemetryService _telemetry;

        public AiChatService(IHttpClientFactory httpFactory, IConfiguration config, ILogger<AiChatService> logger, ITelemetryService telemetry)
        {
            _httpFactory = httpFactory;
            _config = config;
            _logger = logger;
            _telemetry = telemetry;
        }

        public async Task<AiChatResponse> GetResponseAsync(AiChatRequest request, AiChatUserContext userContext, CancellationToken cancellationToken = default)
        {
            // Prefer explicit configuration, then environment variable
            var apiKey = _config["Ai:OpenAI:ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            var endpoint = _config["Ai:OpenAI:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";
            var model = _config["Ai:OpenAI:Model"] ?? "gpt-3.5-turbo";

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogWarning("AI API key not configured. Returning fallback response.");
                return new AiChatResponse
                {
                    Message = "AI service is not configured on the server. Please contact your administrator.",
                    TimestampUtc = DateTime.UtcNow
                };
            }

            try
            {
                var client = _httpFactory.CreateClient("ai-client");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                var systemPrompt = _config["Ai:OpenAI:SystemPrompt"] ??
                    "You are CodeXClear ERP assistant. Answer concisely and only refer to billing, ledger, invoices, customers, products, purchases, and reports when relevant.";

                var payload = new
                {
                    model = model,
                    messages = new[] {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = request.Message }
                    },
                    max_tokens = 500,
                    temperature = 0.2
                };

                var json = JsonSerializer.Serialize(payload);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await client.PostAsync(endpoint, content, cancellationToken);

                var body = await resp.Content.ReadAsStringAsync(cancellationToken);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("AI provider returned non-success {Status}. Body: {Body}", resp.StatusCode, body);
                    return new AiChatResponse { Message = "AI provider returned an error. Try again later.", TimestampUtc = DateTime.UtcNow };
                }

                // Try to parse OpenAI-like response
                using var doc = JsonDocument.Parse(body);
                int tokens = 0;
                if (doc.RootElement.TryGetProperty("usage", out var usageEl))
                {
                    try { tokens = usageEl.GetProperty("total_tokens").GetInt32(); } catch { tokens = 0; }
                }
                if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                {
                    var first = choices[0];
                    if (first.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var contentEl))
                    {
                        var text = contentEl.GetString() ?? string.Empty;
                        text = SanitizeText(text);
                        // record telemetry (best effort)
                        try { await _telemetry.RecordConversationAsync(request.CompanyId ?? userContext.TokenCompanyId ?? "global", userContext.UserId, request.Message, text.Length > 2000 ? text.Substring(0, 2000) : text, tokens); } catch { }
                        return new AiChatResponse { Message = Truncate(text, 3000), TimestampUtc = DateTime.UtcNow };
                    }
                    // Some providers return 'text' directly
                    if (first.TryGetProperty("text", out var textEl))
                    {
                        var text = textEl.GetString() ?? string.Empty;
                        text = SanitizeText(text);
                        try { await _telemetry.RecordConversationAsync(request.CompanyId ?? userContext.TokenCompanyId ?? "global", userContext.UserId, request.Message, text.Length > 2000 ? text.Substring(0, 2000) : text, tokens); } catch { }
                        return new AiChatResponse { Message = Truncate(text, 3000), TimestampUtc = DateTime.UtcNow };
                    }
                }

                // Generic fallback: return raw body truncated
                var fallback = SanitizeText(body);
                try { await _telemetry.RecordConversationAsync(request.CompanyId ?? userContext.TokenCompanyId ?? "global", userContext.UserId, request.Message, fallback.Length > 2000 ? fallback.Substring(0, 2000) : fallback, 0); } catch { }
                return new AiChatResponse { Message = Truncate(fallback, 3000), TimestampUtc = DateTime.UtcNow };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while calling AI provider");
                return new AiChatResponse { Message = "Internal error while contacting AI provider.", TimestampUtc = DateTime.UtcNow };
            }
        }

        private static string SanitizeText(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            // Remove control characters
            var sb = new System.Text.StringBuilder(input.Length);
            foreach (var c in input)
            {
                if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t') continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.Length <= max) return text;
            return text.Substring(0, max) + "...";
        }
    }
}
