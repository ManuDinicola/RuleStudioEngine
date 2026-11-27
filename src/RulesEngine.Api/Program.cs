using RulesEngine.Application;
using RulesEngine.Infrastructure;
using RulesEngine.Rules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
builder.Services.AddRuleSets(builder.Configuration);

var app = builder.Build();

// Create every rule now, so that a missing dependency stops startup instead of failing a request.
app.Services.GetRequiredService<IRuleRegistry>();

app.Run();
