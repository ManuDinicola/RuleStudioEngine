using System.Text.Json;
using RulesEngine.Application.Contexts;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>An input type that rejects a value is bad input, not a server error.</summary>
public sealed class RejectingInputTests
{
    [Fact]
    public void A_value_the_input_type_rejects_is_a_context_error_that_does_not_repeat_it()
    {
        var binding = new JsonContextBinder().Bind(
            JsonElement.Parse("""{ "code": "SECRET-VALUE" }"""),
            [new InputRequirement(typeof(Rejecting), ["fake"])]);

        var error = Assert.Single(binding.Errors);
        Assert.DoesNotContain("SECRET", error.Message, StringComparison.Ordinal);
        Assert.Empty(binding.Inputs);
    }

    private sealed record Rejecting
    {
        private readonly string _code = "";

        public required string Code
        {
            get => _code;
            init => _code = value.Length <= 2
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, "too long");
        }
    }
}
