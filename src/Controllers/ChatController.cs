using AspNetCoreAIObservability.Logging;
using AspNetCoreAIObservability.Services;
using Microsoft.AspNetCore.Mvc;

namespace AspNetCoreAIObservability.Controllers;

[ApiController]
[Route("api/chat")]
public sealed class ChatController : ControllerBase
{
    private readonly IAiService _aiService;
    private readonly IPromptLogger _promptLogger;
    private readonly ILogger<ChatController> _logger;

    public ChatController(IAiService aiService, IPromptLogger promptLogger, ILogger<ChatController> logger)
    {
        _aiService = aiService;
        _promptLogger = promptLogger;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<ChatResponse>> Post([FromBody] ChatRequest body, CancellationToken ct)
    {
        var correlationId = HttpContext.Items["CorrelationId"]?.ToString() ?? "unknown";
        var userId = User.Identity?.Name ?? body.UserId ?? "anonymous";

        if (string.IsNullOrWhiteSpace(body.Prompt))
            return BadRequest(new { error = "Prompt cannot be empty", correlationId });

        _logger.LogInformation("Chat request received | Endpoint=/api/chat User={UserId} CorrelationId={CorrelationId}",
            userId, correlationId);

        try
        {
            var request = new AiRequest(body.Prompt, body.SystemPrompt, "/api/chat", userId,
                body.MaxTokens, body.Temperature);

            var response = await _aiService.ChatAsync(request, ct);

            return Ok(new ChatResponse(
                response.Content,
                response.Provider,
                response.Model,
                response.PromptTokens,
                response.CompletionTokens,
                response.LatencyMs,
                response.Cost,
                correlationId));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Chat request failed | CorrelationId={CorrelationId}", correlationId);
            return StatusCode(500, new { error = "AI provider failure", correlationId });
        }
    }

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok", timestamp = DateTime.UtcNow });
}

public sealed record ChatRequest(string Prompt, string? SystemPrompt = null, string? UserId = null, int? MaxTokens = null, double? Temperature = null);

public sealed record ChatResponse(
    string Content,
    string Provider,
    string Model,
    int PromptTokens,
    int CompletionTokens,
    long LatencyMs,
    decimal Cost,
    string CorrelationId);