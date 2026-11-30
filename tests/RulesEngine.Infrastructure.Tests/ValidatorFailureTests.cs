using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using RulesEngine.Application.Rules;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>A validator that throws is reported as an error; it must never crash loading.</summary>
public sealed class ValidatorFailureTests
{
    [Theory]
    [InlineData(typeof(MisappliedAttribute), """{ "count": 1, "name": "a" }""", "count")]
    [InlineData(typeof(MisappliedAttribute), """{ "count": 1 }""", "count")]
    [InlineData(typeof(ThrowingObjectValidation), """{ "name": "a" }""", "could not be validated")]
    public void A_validator_that_throws_is_a_binding_error(Type type, string json, string expected)
    {
        var binding = new JsonParameterBinder().Bind(
            new RuleDescriptor(
                "fake", "fake", typeof(object), typeof(object), type, (_, _, _) => default, "fake", false, "fake"),
            JsonElement.Parse(json));

        Assert.Null(binding.Value);
        Assert.Contains(binding.Errors, error => error.Contains(expected, StringComparison.Ordinal));
    }

    private sealed record MisappliedAttribute
    {
        [MinLength(1)]
        public required int Count { get; init; }

        public required string Name { get; init; }
    }

    private sealed record ThrowingObjectValidation : IValidatableObject
    {
        public required string Name { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            throw new InvalidOperationException("broken validator");
    }
}
