namespace RuleStudio.Application.Engine;

/// <summary>
/// The engine cannot be reached, refuses Studio, or answers something unexpected (HTTP 502,
/// <c>engine-unavailable</c>). The message is logged, so it never contains request data, response data or a token.
/// </summary>
public sealed class EngineUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
