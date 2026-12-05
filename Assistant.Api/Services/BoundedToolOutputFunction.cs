using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Assistant.Api.Services;

/// <summary>Limits the combined tool output included in a single model request.</summary>
internal sealed class BoundedToolOutputFunction(
    AIFunction innerFunction,
    ToolOutputBudget outputBudget)
    : DelegatingAIFunction(innerFunction)
{
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        if (outputBudget.IsExhausted)
        {
            return outputBudget.GetExhaustedNotice();
        }

        var result = await InnerFunction.InvokeAsync(arguments, cancellationToken);
        return outputBudget.Apply(SerializeResult(result));
    }

    private static string SerializeResult(object? result)
        => result switch
        {
            null => string.Empty,
            string value => value,
            JsonElement { ValueKind: JsonValueKind.String } value
                => value.GetString() ?? string.Empty,
            JsonElement value => value.GetRawText(),
            _ => JsonSerializer.Serialize(result)
        };
}

/// <summary>Thread-safe per-chat budget for tool result text.</summary>
internal sealed class ToolOutputBudget
{
    private const string TruncatedNotice =
        "\n[Tool output shortened: per-request output limit reached.]";
    private const string ExhaustedNotice =
        "Per-request tool output limit reached. Answer using the information already gathered.";

    private readonly object _sync = new();
    private int _remainingCharacters;
    private bool _noticeReturned;

    public ToolOutputBudget(int maximumCharacters)
    {
        _remainingCharacters = maximumCharacters - ExhaustedNotice.Length;
    }

    public bool IsExhausted
    {
        get
        {
            lock (_sync)
            {
                return _remainingCharacters == 0;
            }
        }
    }

    public string Apply(string output)
    {
        lock (_sync)
        {
            if (_remainingCharacters == 0)
            {
                return GetExhaustedNoticeCore();
            }

            if (output.Length <= _remainingCharacters)
            {
                _remainingCharacters -= output.Length;
                return output;
            }

            var availableContentCharacters = Math.Max(
                0,
                _remainingCharacters - TruncatedNotice.Length);
            var contentLength = Math.Min(availableContentCharacters, output.Length);
            var noticeLength = Math.Min(
                TruncatedNotice.Length,
                _remainingCharacters - contentLength);
            var boundedOutput = output[..contentLength] + TruncatedNotice[..noticeLength];
            _remainingCharacters = 0;
            _noticeReturned = true;
            return boundedOutput;
        }
    }

    public string GetExhaustedNotice()
    {
        lock (_sync)
        {
            return GetExhaustedNoticeCore();
        }
    }

    private string GetExhaustedNoticeCore()
    {
        if (_noticeReturned)
        {
            return string.Empty;
        }

        _noticeReturned = true;
        return ExhaustedNotice;
    }
}
