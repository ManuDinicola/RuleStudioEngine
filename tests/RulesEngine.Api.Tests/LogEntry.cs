using Microsoft.Extensions.Logging;

namespace RulesEngine.Api.Tests;

internal sealed record LogEntry(string Category, LogLevel Level, string Message);
