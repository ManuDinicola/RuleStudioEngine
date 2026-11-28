using Microsoft.Extensions.Hosting;

namespace RulesEngine.Api.Tests;

/// <summary>
/// Holds the service's startup until the test is watching it. The test host starts the service on a second thread,
/// which disposes the host when startup fails. The test's thread reads that host's services before it waits for the
/// outcome, so if it is slower, it gets an <see cref="ObjectDisposedException"/> instead of the startup error.
/// </summary>
internal sealed class HeldStart : IHostLifetime
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release() => _released.SetResult();

    // The first thing a host does when it starts: nothing that can fail has run yet.
    public Task WaitForStartAsync(CancellationToken cancellationToken) => _released.Task.WaitAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
