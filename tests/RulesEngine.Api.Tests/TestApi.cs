using System.Diagnostics.Metrics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Api.Tests;

/// <summary>The real service in memory, with captured logs, a spy on rule calls and the rule error metric.</summary>
internal sealed class TestApi : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string> _settings = [];
    private readonly MeterListener _listener = new();
    private readonly List<string> _ruleErrors = [];
    private bool _listening;

    public CapturedLogs Logs { get; } = new();

    public SpyRules Rules { get; } = new();

    /// <summary>Overrides the default minimum log level of the service.</summary>
    public bool CaptureDefaultLevels { get; init; }

    /// <summary>
    /// The <c>Authorization</c> header of every request. By default a caller with the Studio role, which inline
    /// expressions and rule-set validation require; null sends none.
    /// </summary>
    public string? Authorization { get; init; } = Requests.StudioAuthorization;

    /// <summary>The host environment. Null keeps the test host's default, Development.</summary>
    public string? EnvironmentName { get; init; }

    /// <summary>One entry per count of <c>rules.errors</c>: the rule tag.</summary>
    public IReadOnlyList<string> RuleErrors
    {
        get
        {
            lock (_ruleErrors)
            {
                return [.. _ruleErrors];
            }
        }
    }

    private readonly List<Action<IServiceCollection>> _services = [];

    /// <summary>Replaces services after the service registered its own.</summary>
    public TestApi WithServices(Action<IServiceCollection> configure)
    {
        _services.Add(configure);
        return this;
    }

    /// <summary>Sets a setting outside the <c>RulesEngine</c> section.</summary>
    public TestApi WithHostSetting(string key, string value)
    {
        _settings[key] = value;
        return this;
    }

    public TestApi With(string setting, string value)
    {
        _settings[$"RulesEngine:{setting}"] = value;
        return this;
    }

    public async Task<ApiResponse> PostAsync(string path, string body, string contentType = "application/json")
    {
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return await PostAsync(path, content);
    }

    public async Task<ApiResponse> PostAsync(string path, HttpContent content)
    {
        using var client = StartClient();
        using var response = await client.PostAsync(path, content, TestContext.Current.CancellationToken);
        return await ApiResponse.ReadAsync(response);
    }

    public async Task<ApiResponse> GetAsync(string path)
    {
        using var client = StartClient();
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        return await ApiResponse.ReadAsync(response);
    }

    public HttpClient StartClient()
    {
        var client = CreateClient();
        ListenForRuleErrors();
        return client;
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        if (Authorization is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", Authorization);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (EnvironmentName is not null)
        {
            builder.UseEnvironment(EnvironmentName);
        }

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(Logs);
            if (!CaptureDefaultLevels)
            {
                logging.SetMinimumLevel(LogLevel.Trace);
            }
        });
        builder.ConfigureTestServices(services =>
        {
            var real = services.Single(service => service.ServiceType == typeof(IRuleRegistry));
            services.Remove(real);
            services.AddSingleton<IRuleRegistry>(provider =>
                Rules.Wrap((IRuleRegistry)real.ImplementationFactory!(provider)));
            services.AddSingleton<IHostLifetime, HeldStart>();
            foreach (var configure in _services)
            {
                configure(services);
            }
        });
    }

    // Starts like the base method, but the service waits until this thread is watching its start (see HeldStart).
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = builder.Build();
        var lifetime = (HeldStart)host.Services.GetRequiredService<IHostLifetime>();

        // Everything StartAsync does with the host's services happens before it returns.
        var started = host.StartAsync();
        lifetime.Release();
        started.GetAwaiter().GetResult();
        return host;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _listener.Dispose();
        }

        base.Dispose(disposing);
    }

    private void ListenForRuleErrors()
    {
        if (_listening)
        {
            return;
        }

        _listening = true;
        var meterFactory = Services.GetRequiredService<IMeterFactory>();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            // Only this service's meter: other tests run their own at the same time.
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory) && instrument.Name == "rules.errors")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            lock (_ruleErrors)
            {
                for (var i = 0; i < value; i++)
                {
                    _ruleErrors.Add((string)tags.ToArray().Single(tag => tag.Key == "rule").Value!);
                }
            }
        });
        _listener.Start();
    }
}
