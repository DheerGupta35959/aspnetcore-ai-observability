using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AspNetCoreAIObservability.Configuration;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Context;

namespace AspNetCoreAIObservability.Logging;

public interface IPromptLogger
{
    string Sanitize(string input);
    string Hash(string input);
    string Mask(string input);
    void LogPrompt(string prompt, string provider, string model);
    void LogCompletion(string completion, string provider, string model);
}

public sealed class PromptLogger : IPromptLogger
{
    private static readonly Regex EmailRegex = new(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled);
    private static readonly Regex PhoneRegex = new(@"\b\d{3}[-.\s]?\d{3}[-.\s]?\d{4}\b", RegexOptions.Compiled);
    private static readonly Regex ApiKeyRegex = new(@"(sk-[a-zA-Z0-9]{20,}|gsk_[a-zA-Z0-9]{20,}|AIza[a-zA-Z0-9_-]{35})", RegexOptions.Compiled);
    private static readonly Regex CreditCardRegex = new(@"\b(?:\d{4}[-\s]?){3}\d{4}\b", RegexOptions.Compiled);
    private static readonly Regex SsnRegex = new(@"\b\d{3}-\d{2}-\d{4}\b", RegexOptions.Compiled);

    private readonly LoggingOptions _options;
    private readonly Serilog.ILogger _logger;

    public PromptLogger(IOptions<LoggingOptions> options, Serilog.ILogger? logger = null)
    {
        _options = options.Value;
        _logger = logger ?? Log.ForContext<PromptLogger>();
    }

    public string Hash(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes)[..16];
    }

    public string Mask(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var result = input;

        if (_options.MaskEmails)
            result = EmailRegex.Replace(result, "***@***.***");
        if (_options.MaskSecrets)
        {
            result = ApiKeyRegex.Replace(result, "[REDACTED:API_KEY]");
            result = CreditCardRegex.Replace(result, "****-****-****-****");
            result = SsnRegex.Replace(result, "***-**-****");
            result = PhoneRegex.Replace(result, "***-***-****");
        }

        foreach (var pattern in _options.AdditionalMaskPatterns ?? [])
        {
            var customRegex = new Regex(pattern, RegexOptions.Compiled);
            result = customRegex.Replace(result, "[REDACTED]");
        }

        return result;
    }

    public string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var masked = Mask(input);

        if (_options.MaxPromptLength > 0 && masked.Length > _options.MaxPromptLength)
        {
            var truncated = masked[.._options.MaxPromptLength];
            return $"{truncated}...[TRUNCATED:orig={input.Length}chars]";
        }
        return masked;
    }

    public void LogPrompt(string prompt, string provider, string model)
    {
        if (!_options.LogPrompts) return;

        if (_options.LogFullPrompts)
        {
            var sanitized = Sanitize(prompt);
            using (LogContext.PushProperty("Prompt", sanitized))
            using (LogContext.PushProperty("Provider", provider))
            using (LogContext.PushProperty("Model", model))
            using (LogContext.PushProperty("PromptLength", prompt.Length))
            using (LogContext.PushProperty("PromptHash", Hash(prompt)))
            {
                _logger.Information("AI prompt sent to {Provider}/{Model}", provider, model);
            }
        }
        else
        {
            using (LogContext.PushProperty("Provider", provider))
            using (LogContext.PushProperty("Model", model))
            using (LogContext.PushProperty("PromptLength", prompt.Length))
            using (LogContext.PushProperty("PromptHash", Hash(prompt)))
            {
                _logger.Information("AI prompt sent to {Provider}/{Model} (length={PromptLength})", provider, model, prompt.Length);
            }
        }
    }

    public void LogCompletion(string completion, string provider, string model)
    {
        if (!_options.LogPrompts) return;

        using (LogContext.PushProperty("Provider", provider))
        using (LogContext.PushProperty("Model", model))
        using (LogContext.PushProperty("CompletionLength", completion.Length))
        using (LogContext.PushProperty("CompletionHash", Hash(completion)))
        {
            _logger.Information("AI completion received from {Provider}/{Model} (length={CompletionLength})", provider, model, completion.Length);
        }
    }
}