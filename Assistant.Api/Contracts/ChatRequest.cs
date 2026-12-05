namespace Assistant.Api.Contracts;

/// <summary>Incoming message submitted to the assistant.</summary>
/// <param name="Message">The text to send to the assistant.</param>
public sealed record ChatRequest(string Message);
