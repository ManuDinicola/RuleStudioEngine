using System.Text.Json;
using RulesEngine.Application.Contexts;
using RulesEngine.Infrastructure.Json;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ContextBinderTests
{
    private static readonly string[] LoanRuleIds = ["applicant.minimum-age", "applicant.country-in"];

    private const string SpecContext = """
        {
          "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
          "amount": 25000,
          "hasGuarantor": true
        }
        """;

    [Fact]
    public void The_spec_context_binds()
    {
        var binding = BindLoan(SpecContext);

        Assert.Empty(binding.Errors);
        var loan = Assert.IsType<LoanApplication>(binding.Inputs[typeof(LoanApplication)]);
        Assert.Equal(
            new LoanApplication
            {
                Applicant = new Applicant { Age = 34, CountryCode = "FR", IsBlacklisted = false },
                Amount = 25000m,
                HasGuarantor = true,
            },
            loan);
    }

    [Fact]
    public void Names_ignore_case_unknown_fields_are_ignored_and_optional_members_default()
    {
        var binding = BindLoan(
            """{ "APPLICANT": { "Age": 20, "countrycode": "BE", "shoeSize": 42 }, "Amount": 1, "extra": [1, null] }""");

        Assert.Empty(binding.Errors);
        var loan = (LoanApplication)binding.Inputs[typeof(LoanApplication)];
        Assert.Equal(20, loan.Applicant.Age);
        Assert.Equal("BE", loan.Applicant.CountryCode);
        Assert.False(loan.HasGuarantor);
    }

    [Fact]
    public void A_missing_age_names_the_field_and_the_rules_that_need_it()
    {
        var binding = BindLoan("""{ "applicant": { "countryCode": "BE" }, "amount": 1 }""");

        var error = Assert.Single(binding.Errors);
        Assert.Equal("applicant.age", error.Field);
        Assert.Equal("is required", error.Message);
        Assert.Equal(LoanRuleIds, error.RuleIds);
        Assert.Empty(binding.Inputs);
    }

    [Fact]
    public void All_errors_are_reported_together()
    {
        var binding = BindLoan("""{ "applicant": { "countryCode": 5 } }""");

        Assert.Equal(
            ["amount", "applicant.age", "applicant.countryCode"],
            binding.Errors.Select(error => error.Field).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_missing_object_is_reported_once()
    {
        var binding = BindLoan("""{ "amount": 1 }""");

        Assert.Equal("applicant", Assert.Single(binding.Errors).Field);
    }

    [Theory]
    [InlineData("""{ "applicant": { "age": 1, "countryCode": null }, "amount": 1 }""", "applicant.countryCode")]
    [InlineData("""{ "applicant": null, "amount": 1 }""", "applicant")]
    [InlineData("""{ "applicant": { "age": null, "countryCode": "BE" }, "amount": 1 }""", "applicant.age")]
    [InlineData("""{ "applicant": { "age": 1, "countryCode": "BE" }, "amount": 1, "hasGuarantor": null }""", "hasGuarantor")]
    public void Null_for_a_non_nullable_member_is_an_error(string json, string field)
    {
        var error = Assert.Single(BindLoan(json).Errors);

        Assert.Equal(field, error.Field);
        Assert.Equal("must not be null", error.Message);
    }

    [Theory]
    [InlineData("\"34\"")]
    [InlineData("34.5")]
    [InlineData("1e99")]
    [InlineData("99999999999")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[34]")]
    public void A_value_that_is_not_a_whole_number_in_range_is_an_error(string age)
    {
        var binding = BindLoan($$"""{ "applicant": { "age": {{age}}, "countryCode": "BE" }, "amount": 1 }""");

        var error = Assert.Single(binding.Errors);
        Assert.Equal("applicant.age", error.Field);
        Assert.Equal("has the wrong type", error.Message);
    }

    [Theory]
    [InlineData("""{ "applicant": { "age": "SECRET-VALUE", "countryCode": "BE" }, "amount": 1 }""")]
    [InlineData("""{ "applicant": "SECRET-VALUE", "amount": 1 }""")]
    [InlineData("""{ "applicant": { "age": 1, "countryCode": ["SECRET-VALUE"] }, "amount": "SECRET-VALUE" }""")]
    [InlineData("\"SECRET-VALUE\"")]
    public void Errors_never_repeat_context_values(string json)
    {
        var binding = BindLoan(json);

        Assert.NotEmpty(binding.Errors);
        Assert.All(binding.Errors, error =>
        {
            Assert.DoesNotContain("SECRET", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET", error.Field, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("""{ "applicant": { "age": 17, "Age": 40, "countryCode": "BE" }, "amount": 1 }""")]
    [InlineData("""{ "applicant": { "age": 17, "age": 40, "countryCode": "BE" }, "amount": 1 }""")]
    public void A_field_sent_twice_is_an_error(string json)
    {
        var error = Assert.Single(BindLoan(json).Errors);

        Assert.Equal("applicant.age", error.Field);
        Assert.Equal("appears more than once", error.Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("5")]
    [InlineData("null")]
    public void A_context_that_is_not_an_object_is_one_error_at_the_root(string json)
    {
        var error = Assert.Single(BindLoan(json).Errors);

        Assert.Equal("", error.Field);
        Assert.Equal("must be a JSON object", error.Message);
        Assert.Equal(LoanRuleIds, error.RuleIds);
    }

    [Fact]
    public void An_absent_context_is_one_error_at_the_root()
    {
        var binding = new JsonContextBinder().Bind(default, [new InputRequirement(typeof(LoanApplication), LoanRuleIds)]);

        Assert.Equal("", Assert.Single(binding.Errors).Field);
    }

    [Fact]
    public void Nested_lists_report_indexed_paths_and_reject_null_elements()
    {
        var binding = Bind(
            """{ "items": [ { "name": "a" }, { }, null ], "tags": ["x", null] }""",
            new InputRequirement(typeof(Basket), ["basket.rule"]));

        Assert.Equal(
            [("items[1].name", "is required"), ("items[2]", "must not be null"), ("tags[1]", "must not be null")],
            binding.Errors.Select(error => (error.Field, error.Message)));
    }

    [Fact]
    public void A_field_missing_for_two_input_types_is_one_error_listing_both_rules()
    {
        var binding = Bind(
            "{ }",
            new InputRequirement(typeof(NeedsAmount), ["first.rule"]),
            new InputRequirement(typeof(AlsoNeedsAmount), ["second.rule"]));

        var error = Assert.Single(binding.Errors);
        Assert.Equal("amount", error.Field);
        Assert.Equal(["first.rule", "second.rule"], error.RuleIds);
    }

    [Fact]
    public void An_input_type_listed_twice_is_bound_once_and_its_rules_are_combined()
    {
        var requirements = new[]
        {
            new InputRequirement(typeof(NeedsAmount), ["first.rule"]),
            new InputRequirement(typeof(NeedsAmount), ["second.rule", "first.rule"]),
        };

        var bound = Bind("""{ "amount": 3 }""", requirements);
        var failed = Bind("{ }", requirements);

        Assert.Equal(new NeedsAmount { Amount = 3 }, Assert.Single(bound.Inputs).Value);
        Assert.Equal(["first.rule", "second.rule"], Assert.Single(failed.Errors).RuleIds);
    }

    [Fact]
    public void Positional_records_are_validated_too()
    {
        var binding = Bind("{ \"name\": null }", new InputRequirement(typeof(Positional), ["positional.rule"]));

        Assert.Equal(
            ["count", "name"],
            binding.Errors.Select(error => error.Field).Order(StringComparer.Ordinal));
    }

    private static ContextBinding BindLoan(string json) =>
        Bind(json, new InputRequirement(typeof(LoanApplication), LoanRuleIds));

    private static ContextBinding Bind(string json, params InputRequirement[] requirements) =>
        new JsonContextBinder().Bind(JsonElement.Parse(json), requirements);

    private sealed record Item
    {
        public required string Name { get; init; }
    }

    private sealed record Basket
    {
        public required IReadOnlyList<Item> Items { get; init; }

        public IReadOnlyList<string> Tags { get; init; } = [];
    }

    private sealed record NeedsAmount
    {
        public required decimal Amount { get; init; }
    }

    private sealed record AlsoNeedsAmount
    {
        public required int Amount { get; init; }
    }

    private sealed record Positional(string Name, int Count);
}
