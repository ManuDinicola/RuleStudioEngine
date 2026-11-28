using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RuleStudio.Api.Tests.Conditions;

/// <summary>Once armed, holds condition row locks back until that number of requests is about to take one.</summary>
internal sealed class LockBarrier : DbCommandInterceptor
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waiting;
    private int _expected;

    public void Arm(int requests) => _expected = requests;

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (_expected > 0 && command.CommandText.Contains("for update", StringComparison.Ordinal))
        {
            if (Interlocked.Increment(ref _waiting) == _expected)
            {
                _released.SetResult();
            }

            // A request that never asks for the lock must fail the test, not hang it.
            await _released.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        }

        return result;
    }
}
