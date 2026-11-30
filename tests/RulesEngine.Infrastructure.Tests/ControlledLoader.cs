using RulesEngine.Infrastructure.Files;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>The real loader, with hooks to count, delay or break a load.</summary>
internal sealed class ControlledLoader(IRuleSetLoader inner) : IRuleSetLoader
{
    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    /// <summary>Runs after the folder was read, with the number of this call.</summary>
    public Action<int>? AfterLoad { get; set; }

    public RuleSetLoad Load()
    {
        var call = Interlocked.Increment(ref _calls);
        var load = inner.Load();
        AfterLoad?.Invoke(call);
        return load;
    }
}
