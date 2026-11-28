namespace RulesEngine.Api.Tests;

internal static class Requests
{
    public const string Evaluations = "/api/v1/evaluations";

    /// <summary>The development header of a caller with the Studio role.</summary>
    public const string StudioAuthorization = "DevAuth RulesEngine.Studio";

    /// <summary>The context of section 6.1 of the spec.</summary>
    public const string Context = """
        {
          "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
          "amount": 25000,
          "hasGuarantor": true
        }
        """;

    /// <summary>The request of section 6.1 of the spec.</summary>
    public const string Spec = $$"""
        {
          "ruleSetId": "loan-eligibility",
          "ruleSetVersion": 3,
          "context": {{Context}},
          "options": { "evaluationMode": "ShortCircuit", "includeTrace": true }
        }
        """;

    /// <summary>The context schema member of an inline request or a rule-set definition.</summary>
    public const string Schema = """
        "contextSchema": "loan-application"
        """;

    public const string Guarantor = """{ "kind": "rule", "rule": "loan.has-guarantor" }""";

    public static string ForRuleSet(string context = Context) =>
        $$"""{ "ruleSetId": "loan-eligibility", "context": {{context}} }""";

    public static string Inline(string expression, string context = Context) =>
        $$"""{ {{Schema}}, "expression": {{expression}}, "context": {{context}} }""";
}
