using Microsoft.Extensions.Logging;

namespace RulesEngine.Api.Tests;

/// <summary>Only the general OTLP endpoint turns export on. An operator must not find that out by missing data.</summary>
public sealed class IgnoredEndpointTests
{
    private const string General = "OTEL_EXPORTER_OTLP_ENDPOINT";

    // Never contacted when ignored. The credentials must not reach the log.
    private const string Url = "http://user:SECRET-TOKEN@127.0.0.1:1";

    [Theory]
    [InlineData("OTEL_EXPORTER_OTLP_TRACES_ENDPOINT")]
    [InlineData("OTEL_EXPORTER_OTLP_METRICS_ENDPOINT")]
    public void A_signal_endpoint_without_the_general_one_is_warned_about_by_name_only(string setting)
    {
        using var api = new TestApi().WithHostSetting(setting, Url);

        using var client = api.StartClient();

        var warning = Assert.Single(
            api.Logs.Entries,
            entry => entry.Level == LogLevel.Warning && entry.Message.Contains(setting, StringComparison.Ordinal));
        Assert.Contains("nothing is exported", warning.Message, StringComparison.Ordinal);
        Assert.Contains(General, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Logs.Entries, entry => entry.Message.Contains("SECRET", StringComparison.Ordinal)
            && entry.Category.StartsWith("RulesEngine", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://127.0.0.1:1")]
    public void Nothing_is_warned_about_without_an_ignored_endpoint(string? general)
    {
        using var api = new TestApi();
        if (general is not null)
        {
            api.WithHostSetting(General, general).WithHostSetting("OTEL_EXPORTER_OTLP_TRACES_ENDPOINT", general);
        }

        using var client = api.StartClient();

        Assert.DoesNotContain(
            api.Logs.Entries, entry => entry.Message.Contains("nothing is exported", StringComparison.Ordinal));
    }
}
