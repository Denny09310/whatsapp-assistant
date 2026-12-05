namespace Assistant.Api.Contracts;

/// <summary>Reply returned by the assistant.</summary>
/// <param name="Reply">The assistant's reply text.</param>
public sealed record ChatResponse(string Reply);
