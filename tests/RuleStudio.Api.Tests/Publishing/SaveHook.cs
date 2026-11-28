using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>
/// Runs an action once, in the middle of a request: just before the first save that matches. In a publish that is
/// after the locks are taken and before the commit.
/// </summary>
internal sealed class SaveHook : SaveChangesInterceptor
{
    private Func<DbContext, bool>? _matches;
    private Func<Task>? _action;

    public void Arm(Func<DbContext, bool> matches, Func<Task> action) => (_action, _matches) = (action, matches);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_matches?.Invoke(eventData.Context!) == true && Interlocked.Exchange(ref _action, null) is { } action)
        {
            await action();
        }

        return result;
    }
}
