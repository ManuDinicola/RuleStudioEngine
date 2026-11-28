namespace RuleStudio.Application.Engine;

/// <summary>The engine refuses a request because of its size (HTTP 413, <c>payload-too-large</c>).</summary>
public sealed class EngineRequestTooLargeException() : Exception("The request is over the engine's size limit.");
