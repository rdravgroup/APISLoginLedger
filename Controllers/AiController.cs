using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Service;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace store_app_apis.Controllers
{
    [Route("api/ai")]
    [ApiController]
    [Authorize]
    public class AiController : ControllerBase
    {
        private readonly IAiChatService _aiChatService;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;
        private readonly IUsageTracker _usageTracker;
        private readonly ITelemetryService _telemetry;

        public AiController(IAiChatService aiChatService, IHttpClientFactory httpFactory, IConfiguration config, IUsageTracker usageTracker, ITelemetryService telemetry)
        {
            _aiChatService = aiChatService;
            _httpFactory = httpFactory;
            _config = config;
            _usageTracker = usageTracker;
            _telemetry = telemetry;
        }

        [HttpGet("status")]
        public IActionResult Status()
        {
            var apiKey = ResolveOpenAiApiKey();
            var openAiEndpoint = _config["Ai:OpenAI:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";
            var openAiModel = _config["Ai:OpenAI:Model"] ?? "gpt-4o-mini";
            var mcpEndpoint = _config["Ai:Mcp:Endpoint"];

            return Ok(new APIResponse
            {
                responseCode = 200,
                Result = "pass",
                Data = new
                {
                    localErpTools = true,
                    openAiConfigured = !string.IsNullOrWhiteSpace(apiKey),
                    openAiEndpoint,
                    openAiModel,
                    mcpConfigured = !string.IsNullOrWhiteSpace(mcpEndpoint),
                    mcpEndpoint = string.IsNullOrWhiteSpace(mcpEndpoint) ? null : mcpEndpoint,
                    activeMode = !string.IsNullOrWhiteSpace(apiKey) ? "openai_plus_local_erp_tools" : "local_erp_tools"
                }
            });
        }

        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] AiChatRequest request, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new APIResponse
                {
                    responseCode = 400,
                    Result = "fail",
                    ErrorMessage = "Message is required and must be 2000 characters or fewer."
                });
            }

            var context = BuildUserContext(request);
            if (!TryAcquireAiLimit(context, out var rateLimitResponse))
            {
                return rateLimitResponse;
            }

            var response = await _aiChatService.GetResponseAsync(request, context, cancellationToken);
            await RecordTelemetryAsync(request, context, response.Message, cancellationToken);

            return Ok(new APIResponse
            {
                responseCode = 200,
                Result = "pass",
                Data = response
            });
        }

        [HttpPost("chat/stream")]
        public async Task ChatStream([FromBody] AiChatRequest request, CancellationToken cancellationToken)
        {
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["X-Accel-Buffering"] = "no";
            Response.ContentType = "text/event-stream";

            if (!ModelState.IsValid)
            {
                await WriteSseAsync(new { error = "Message is required and must be 2000 characters or fewer." }, cancellationToken);
                await WriteDoneAsync(cancellationToken);
                return;
            }

            var context = BuildUserContext(request);
            if (!TryAcquireAiLimit(context, out _))
            {
                await WriteSseAsync(new { error = "Rate limit exceeded. Try again later." }, cancellationToken);
                await WriteDoneAsync(cancellationToken);
                return;
            }

            // The Angular widget uses this streaming endpoint. Route it through IAiChatService
            // so OpenAI tool-calling and local ERP fallback share the same safety path.
            await StreamLocalErpResponseAsync(request, context, cancellationToken);
        }

        private string? ResolveOpenAiApiKey()
        {
            var configured = _config["Ai:OpenAI:ApiKey"];
            if (!string.IsNullOrWhiteSpace(configured) && !configured.TrimStart().StartsWith("<"))
            {
                return configured;
            }

            var environmentKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            return string.IsNullOrWhiteSpace(environmentKey) ? null : environmentKey;
        }
        private AiChatUserContext BuildUserContext(AiChatRequest request)
        {
            var role = (User.FindFirst(ClaimTypes.Role)?.Value ?? User.FindFirst("Role")?.Value ?? string.Empty)
                .ToLowerInvariant()
                .Replace("-", "_")
                .Replace(" ", "_");

            return new AiChatUserContext
            {
                TokenCompanyId = User.FindFirst("CompanyId")?.Value,
                RequestedCompanyId = request.CompanyId,
                UserId = User.FindFirst(ClaimTypes.Name)?.Value ?? User.FindFirst("email")?.Value ?? "system",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0",
                Role = role,
                IsSuperDuperAdmin = role == "super_duper_admin" || role == "superduper",
                IsSuperAdmin = role == "super_duper_admin" || role == "superduper" || role == "super_admin" || role == "superadmin"
            };
        }

        private bool TryAcquireAiLimit(AiChatUserContext context, out IActionResult response)
        {
            var companyForLimit = context.EffectiveCompanyIdForWrite ?? context.EffectiveCompanyIdForRead ?? context.TokenCompanyId ?? "global";
            var limit = _config.GetValue<int>("Ai:RateLimit:RequestsPerMinute", 60);
            if (_usageTracker.TryAcquire(companyForLimit, limit, out _))
            {
                response = Ok();
                return true;
            }

            response = StatusCode(429, new APIResponse
            {
                responseCode = 429,
                Result = "fail",
                ErrorMessage = "Rate limit exceeded. Try again later."
            });
            return false;
        }

        private async Task StreamLocalErpResponseAsync(AiChatRequest request, AiChatUserContext context, CancellationToken cancellationToken)
        {
            var response = await _aiChatService.GetResponseAsync(request, context, cancellationToken);
            await RecordTelemetryAsync(request, context, response.Message, cancellationToken);

            await WriteSseAsync(new
            {
                choices = new[]
                {
                    new { delta = new { content = response.Message } }
                }
            }, cancellationToken);
            await WriteDoneAsync(cancellationToken);
        }

        private async Task StreamOpenAiResponseAsync(AiChatRequest request, AiChatUserContext context, string apiKey, CancellationToken cancellationToken)
        {
            var endpoint = _config["Ai:OpenAI:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";
            var model = _config["Ai:OpenAI:Model"] ?? "gpt-4o-mini";
            var client = _httpFactory.CreateClient();
            var systemPrompt = _config["Ai:OpenAI:SystemPrompt"] ??
                "You are CodeXClear ERP assistant. Answer concisely. For real ERP data/actions, tell the user you are using local ERP tools when available.";

            var payload = new
            {
                model,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = request.Message }
                },
                max_tokens = 800,
                temperature = 0.2,
                stream = true
            };

            var json = JsonSerializer.Serialize(payload);
            using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            httpReq.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            using var resp = await client.SendAsync(httpReq, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                await StreamLocalErpResponseAsync(request, context, cancellationToken);
                return;
            }

            using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var responseBuilder = new StringBuilder();

            while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.StartsWith("data: "))
                {
                    var data = line[6..];
                    if (data.Trim() == "[DONE]") break;
                    TryAppendOpenAiContent(data, responseBuilder);
                    await Response.WriteAsync($"data: {data}\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken);
                }
            }

            var responseText = responseBuilder.ToString();
            if (!string.IsNullOrWhiteSpace(responseText))
            {
                await RecordTelemetryAsync(request, context, responseText, cancellationToken);
            }

            await WriteDoneAsync(cancellationToken);
        }

        private static void TryAppendOpenAiContent(string data, StringBuilder responseBuilder)
        {
            try
            {
                using var json = JsonDocument.Parse(data);
                if (!json.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0) return;
                var choice = choices[0];
                if (choice.TryGetProperty("delta", out var delta) && delta.TryGetProperty("content", out var content))
                {
                    responseBuilder.Append(content.GetString());
                }
                else if (choice.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var messageContent))
                {
                    responseBuilder.Append(messageContent.GetString());
                }
            }
            catch
            {
                // Ignore malformed provider chunks.
            }
        }

        private async Task WriteSseAsync(object payload, CancellationToken cancellationToken)
        {
            var json = JsonSerializer.Serialize(payload);
            await Response.WriteAsync($"data: {json}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        private async Task WriteDoneAsync(CancellationToken cancellationToken)
        {
            await Response.WriteAsync("data: [DONE]\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        private async Task RecordTelemetryAsync(AiChatRequest request, AiChatUserContext context, string responseText, CancellationToken cancellationToken)
        {
            try
            {
                var company = context.EffectiveCompanyIdForRead ?? context.EffectiveCompanyIdForWrite ?? context.TokenCompanyId ?? request.CompanyId ?? "global";
                var estimatedTokens = (int)Math.Ceiling(((request.Message?.Length ?? 0) + responseText.Length) / 4.0);
                var snippet = responseText.Length > 2000 ? responseText[..2000] : responseText;
                await _telemetry.RecordConversationAsync(company, context.UserId, request.Message ?? string.Empty, snippet, estimatedTokens, cancellationToken);
            }
            catch
            {
                // Telemetry must never break chat.
            }
        }
    }
}



