using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>Runs an action once, just before the first query whose text contains the given part is sent.</summary>
internal sealed class CommandHook : DbCommandInterceptor
{
    private string? _part;
    private Func<Task>? _action;

    public void Arm(string part, Func<Task> action) => (_action, _part) = (action, part);

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (_part is { } part && command.CommandText.Contains(part, StringComparison.Ordinal)
            && Interlocked.Exchange(ref _action, null) is { } action)
        {
            await action();
        }

        return result;
    }
}
