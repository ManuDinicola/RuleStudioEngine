using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace RuleStudio.Api.Tests;

/// <summary>
/// Keeps everything a logger is given as text: category, message, state values, the whole attached exception, and the
/// scopes, both when they begin and as they are when an entry is written.
/// </summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<string> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    // What an exception carries beside its text: a sink may write that as well.
    private static string DescribeData(Exception? exception)
    {
        var text = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            text.AddRange(current.Data.Keys.Cast<object>().Select(key => $"{key}={current.Data[key]}"));
        }

        return string.Join(' ', text);
    }

    // The values of structured state too: a message need not show them all.
    private static string Describe(object? state) =>
        state is IEnumerable<KeyValuePair<string, object?>> values
            ? $"{state} {string.Join(' ', values.Select(value => $"{value.Key}={value.Value}"))}"
            : Convert.ToString(state, CultureInfo.InvariantCulture) ?? "";

    private sealed class Logger(CapturingLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            provider.Entries.Enqueue($"{category} scope: {Describe(state)}");
            return provider._scopes.Push(state);
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var scopes = new List<string>();
            provider._scopes.ForEachScope((scope, list) => list.Add(Describe(scope)), scopes);
            provider.Entries.Enqueue(
                $"{category} {logLevel}: {formatter(state, exception)} {Describe(state)} {exception} "
                + $"{DescribeData(exception)} {string.Join(' ', scopes)}");
        }
    }
}
