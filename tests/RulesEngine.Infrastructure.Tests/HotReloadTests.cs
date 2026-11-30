using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Infrastructure.Files;

namespace RulesEngine.Infrastructure.Tests;

public sealed class HotReloadTests : IAsyncLifetime
{
    // The spec requires a change to apply within this time.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    // Longer than the debounce delay; only used to show that nothing happens.
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1.5);

    private readonly RuleSetFolder _folder = new();
    private readonly ListLoggerProvider _logs = new();
    private readonly MeterListener _listener = new();
    private IHost _host = null!;
    private ControlledLoader _loader = null!;
    private long _failures;

    private IRuleSetProvider Provider => _host.Services.GetRequiredService<IRuleSetProvider>();

    private long Failures => Interlocked.Read(ref _failures);

    public async ValueTask InitializeAsync()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        _host = RuleSetHost.Build(
            _folder.Root,
            _logs,
            configure: services => services.AddSingleton<IRuleSetLoader>(provider =>
                _loader = new ControlledLoader(ActivatorUtilities.CreateInstance<RuleSetLoader>(provider))));

        var meterFactory = _host.Services.GetRequiredService<IMeterFactory>();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            // Only this host's meter: other tests run their own hosts at the same time.
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory)
                && instrument.Meter.Name == "RulesEngine"
                && instrument.Name == "rules.ruleset.reload.failures")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, _, _) => Interlocked.Add(ref _failures, value));
        _listener.Start();

        await _host.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
        _listener.Dispose();
        _logs.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task A_valid_edit_applies()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));

        await Eventually(() => Highest("loan") == 2);
        Assert.False(Provider.TryGet("loan", 1, out _));
        Assert.Equal(0, Failures);
    }

    [Fact]
    public async Task A_new_file_adds_a_higher_version_and_a_removed_file_removes_it()
    {
        _folder.Write("loan.v2.json", RuleSetFolder.Json("loan", 2));
        await Eventually(() => Highest("loan") == 2);

        _folder.Delete("loan.v2.json");

        await Eventually(() => Highest("loan") == 1);
    }

    [Fact]
    public async Task An_invalid_edit_keeps_the_previous_snapshot_counts_and_logs()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2, "no.such-rule"));

        await Eventually(() => Failures >= 1);
        Assert.Equal(1, Highest("loan"));
        Assert.Contains(_logs.Entries, entry => entry.Level == LogLevel.Error
            && entry.Message.Contains("loan.json", StringComparison.Ordinal)
            && entry.Message.Contains("no.such-rule", StringComparison.Ordinal));
    }

    [Fact]
    public async Task One_bad_file_blocks_a_good_change_in_another_file()
    {
        _folder.Write("bad.json", "{");
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));

        await Eventually(() => Failures >= 1);

        Assert.Equal(1, Highest("loan"));
    }

    [Fact]
    public async Task A_rule_set_obtained_before_a_reload_does_not_change()
    {
        Assert.True(Provider.TryGet("loan", null, out var before));
        var listBefore = Provider.RuleSets;

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));
        await Eventually(() => Highest("loan") == 2);

        Assert.Equal(1, before.Version);
        Assert.Equal(1, Assert.Single(listBefore).Version);
    }

    [Fact]
    public async Task Deleting_every_file_keeps_the_previous_snapshot()
    {
        _folder.Delete("loan.json");

        await Eventually(() => Failures >= 1);

        Assert.Equal(1, Highest("loan"));
    }

    [Fact]
    public async Task A_half_written_file_keeps_the_previous_snapshot_until_it_is_complete()
    {
        var complete = RuleSetFolder.Json("loan", 2);

        _folder.Write("loan.json", complete[..20]);
        await Eventually(() => Failures >= 1);
        Assert.Equal(1, Highest("loan"));

        _folder.Write("loan.json", complete);
        await Eventually(() => Highest("loan") == 2);
    }

    [Fact]
    public async Task A_locked_file_keeps_the_previous_snapshot_and_loads_once_released()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "File locks are only enforced on Windows.");

        await using (var held = new FileStream(
            _folder.PathOf("loan.json"), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await held.WriteAsync(
                System.Text.Encoding.UTF8.GetBytes(RuleSetFolder.Json("loan", 2)),
                TestContext.Current.CancellationToken);
            await held.FlushAsync(TestContext.Current.CancellationToken);
            await Eventually(() => Failures >= 1);
            Assert.Equal(1, Highest("loan"));
        }

        await Eventually(() => Highest("loan") == 2);
    }

    [Fact]
    public async Task A_change_made_during_a_reload_is_not_lost()
    {
        using var reading = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        _loader.AfterLoad = call =>
        {
            if (call == 2)
            {
                reading.Set();
                release.Wait(Deadline);
            }
        };
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));
        await Eventually(() => reading.IsSet);

        // The running reload has already read version 2.
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 3));
        release.Set();

        await Eventually(() => Highest("loan") == 3);
    }

    [Fact]
    public async Task A_fix_after_a_bad_edit_applies()
    {
        _folder.Write("loan.json", "nonsense");
        await Eventually(() => Failures >= 1);

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));

        await Eventually(() => Highest("loan") == 2);
    }

    [Fact]
    public async Task Writes_close_together_cause_one_reload()
    {
        for (var version = 2; version <= 6; version++)
        {
            _folder.Write("loan.json", RuleSetFolder.Json("loan", version));
        }

        await Eventually(() => Highest("loan") == 6);
        await Task.Delay(Quiet, TestContext.Current.CancellationToken);

        // One load at startup and one for the burst.
        Assert.Equal(2, _loader.Calls);
    }

    [Fact]
    public async Task An_unexpected_exception_counts_as_a_failure_and_reloading_goes_on()
    {
        _loader.AfterLoad = call =>
        {
            if (call == 2)
            {
                throw new InvalidOperationException("unexpected");
            }
        };

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));
        await Eventually(() => Failures == 1);
        Assert.Equal(1, Highest("loan"));

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 3));

        await Eventually(() => Highest("loan") == 3);
    }

    [Fact]
    public async Task Stopping_the_host_stops_reloading()
    {
        await _host.StopAsync(TestContext.Current.CancellationToken);

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));
        await Task.Delay(Quiet, TestContext.Current.CancellationToken);

        Assert.Equal(1, _loader.Calls);
    }

    private int? Highest(string id) => Provider.TryGet(id, null, out var ruleSet) ? ruleSet.Version : null;

    private static async Task Eventually(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(elapsed.Elapsed < Deadline, "The expected change did not happen within 5 seconds.");
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
    }
}
