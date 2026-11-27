using System.Text.Json.Serialization;
using RulesEngine.Api;
using RulesEngine.Application;
using RulesEngine.Infrastructure;
using RulesEngine.Rules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
builder.Services.AddRuleSets(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();
builder.Services.AddSingleton<RuleErrorMetrics>();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

var app = builder.Build();

// Create every rule now, so that a missing dependency stops startup instead of failing a request.
app.Services.GetRequiredService<IRuleRegistry>();

app.UseExceptionHandler();

// One group, so that authentication can be added to every endpoint with RequireAuthorization().
var api = app.MapGroup("/api/v1");
api.MapEvaluations();
api.MapRules();
api.MapRuleSets();

app.MapOpenApi();

app.Run();
