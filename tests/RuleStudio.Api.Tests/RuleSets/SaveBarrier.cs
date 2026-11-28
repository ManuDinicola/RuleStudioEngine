using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RuleStudio.Api.Tests.RuleSets;

/// <summary>Once armed, holds saves back until that number of them has arrived.</summary>
internal sealed class SaveBarrier : SaveChangesInterceptor
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waiting;
    private int _expected;

    public void Arm(int saves) => _expected = saves;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_expected > 0)
        {
            if (Interlocked.Increment(ref _waiting) == _expected)
            {
                _released.SetResult();
            }

            // A request that never saves must fail the test, not hang it.
            await _released.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        }

        return result;
    }
}
