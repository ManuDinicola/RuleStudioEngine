using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Infrastructure.Files;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>Changes must apply even when file notifications are late, missing or no longer working.</summary>
public sealed class BackupCheckTests : IDisposable
{
    // The spec requires a change to apply within this time.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    // Longer than two backup checks and a debounce; only used to show that nothing more happens.
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(5);

    private readonly RuleSetFolder _folder = new();
    private readonly ListLoggerProvider _logs = new();
    private readonly MeterListener _listener = new();
    private ControlledLoader _loader = null!;
    private long _failures;

    private long Failures => Interlocked.Read(ref _failures);

    public void Dispose()
    {
        _listener.Dispose();
        _logs.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Without_any_file_notification_changes_still_apply()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        using var host = await StartAsync(_folder.Root, useFileNotifications: false);

        _folder.Write("loan.json", RuleSetFolder.Json("loan", 2));
        await Eventually(() => Highest(host) == 2);

        _folder.Write("loan.v3.json", RuleSetFolder.Json("loan", 3));
        await Eventually(() => Highest(host) == 3);

        _folder.Delete("loan.v3.json");
        await Eventually(() => Highest(host) == 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task One_bad_edit_is_loaded_and_counted_once(bool useFileNotifications)
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        using var host = await StartAsync(_folder.Root, useFileNotifications);

        _folder.Write("loan.json", "nonsense");
        await Eventually(() => Failures >= 1);
        await Task.Delay(Quiet, TestContext.Current.CancellationToken);

        Assert.Equal(1, Failures);
        Assert.Equal(2, _loader.Calls);
    }

    [Fact]
    public async Task Nothing_is_reloaded_while_nothing_changes()
    {
        _folder.Write("loan.json", RuleSetFolder.Json("loan", 1));
        using var host = await StartAsync(_folder.Root, useFileNotifications: true);

        await Task.Delay(Quiet, TestContext.Current.CancellationToken);

        Assert.Equal(1, _loader.Calls);
    }

    [Fact]
    public async Task Reloading_goes_on_after_the_folder_is_deleted_and_recreated()
    {
        var folder = _folder.PathOf("rules");
        var file = Path.Combine(folder, "loan.json");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(file, RuleSetFolder.Json("loan", 1), TestContext.Current.CancellationToken);
        using var host = await StartAsync(folder, useFileNotifications: true);

        Directory.Delete(folder, recursive: true);
        await Eventually(() => Failures >= 1);
        Assert.Equal(1, Highest(host));
        await Task.Delay(TimeSpan.FromSeconds(1.5), TestContext.Current.CancellationToken);

        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(file, RuleSetFolder.Json("loan", 2), TestContext.Current.CancellationToken);
        await Eventually(() => Highest(host) == 2);

        await File.WriteAllTextAsync(file, RuleSetFolder.Json("loan", 3), TestContext.Current.CancellationToken);
        await Eventually(() => Highest(host) == 3);
    }

    // The layout Kubernetes uses for a ConfigMap volume:
    //   loan.json -> ..data/loan.json,  ..data -> ..<revision>/
    // An update adds a new revision folder and renames a new link over ..data. loan.json never changes.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_config_map_style_update_applies(bool useFileNotifications)
    {
        WriteRevision("..first", 1);
        try
        {
            Directory.CreateSymbolicLink(_folder.PathOf("..data"), "..first");
            File.CreateSymbolicLink(_folder.PathOf("loan.json"), Path.Combine("..data", "loan.json"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("This machine does not allow creating symbolic links.");
        }

        using var host = await StartAsync(_folder.Root, useFileNotifications);
        Assert.Equal(1, Highest(host));

        WriteRevision("..second", 2);
        Directory.CreateSymbolicLink(_folder.PathOf("..data_tmp"), "..second");
        RenameOver(_folder.PathOf("..data_tmp"), _folder.PathOf("..data"));
        Directory.Delete(_folder.PathOf("..first"), recursive: true);

        await Eventually(() => Highest(host) == 2);
    }

    private static void RenameOver(string source, string destination)
    {
        // Renaming a link over a link is atomic on Linux; elsewhere the old link is removed first.
        if (OperatingSystem.IsWindows())
        {
            Directory.Delete(destination);
            Directory.Move(source, destination);
        }
        else
        {
            // .NET has no call that renames a link to a folder over another one; 'mv -T' is a single rename(2).
            using var mv = Process.Start("mv", ["-T", source, destination]);
            mv.WaitForExit();
            Assert.Equal(0, mv.ExitCode);
        }
    }

    private static int? Highest(IHost host) =>
        host.Services.GetRequiredService<IRuleSetProvider>().TryGet("loan", null, out var ruleSet)
            ? ruleSet.Version
            : null;

    private static async Task Eventually(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(elapsed.Elapsed < Deadline, "The expected change did not happen within 5 seconds.");
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
    }

    private void WriteRevision(string name, int version)
    {
        Directory.CreateDirectory(_folder.PathOf(name));
        _folder.Write(Path.Combine(name, "loan.json"), RuleSetFolder.Json("loan", version));
    }

    private async Task<IHost> StartAsync(string folder, bool useFileNotifications)
    {
        var host = RuleSetHost.Build(folder, _logs, configure: services =>
        {
            services.AddSingleton(new RuleSetWatcherSettings { UseFileNotifications = useFileNotifications });
            services.AddSingleton<IRuleSetLoader>(provider =>
                _loader = new ControlledLoader(ActivatorUtilities.CreateInstance<RuleSetLoader>(provider)));
        });

        var meterFactory = host.Services.GetRequiredService<IMeterFactory>();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory)
                && instrument.Name == "rules.ruleset.reload.failures")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, _, _) => Interlocked.Add(ref _failures, value));
        _listener.Start();

        await host.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }
}
