using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace RulesEngine.Api.Tests;

public sealed class LoggingTests
{
    [Fact]
    public void Console_logs_are_json_with_scopes()
    {
        using var api = new TestApi { CaptureDefaultLevels = true };
        using var client = api.StartClient();

        var console = api.Services.GetRequiredService<IOptionsMonitor<ConsoleLoggerOptions>>().CurrentValue;
        var json = api.Services.GetRequiredService<IOptionsMonitor<JsonConsoleFormatterOptions>>().CurrentValue;

        Assert.Equal(ConsoleFormatterNames.Json, console.FormatterName);
        Assert.True(json.IncludeScopes);
        Assert.True(json.UseUtcTimestamp);
    }

    [Fact]
    public void Framework_request_logs_are_off_by_default()
    {
        using var api = new TestApi { CaptureDefaultLevels = true };
        using var client = api.StartClient();

        var configuration = api.Services.GetRequiredService<IConfiguration>();

        Assert.Equal("Warning", configuration["Logging:LogLevel:Microsoft.AspNetCore"]);
        Assert.Equal("Information", configuration["Logging:LogLevel:Default"]);
    }
}
