namespace RulesEngine.Infrastructure.Tests;

/// <summary>The rule set of section 5.1 of the spec.</summary>
internal static class SampleRuleSet
{
    public const string Json = """
        {
          "id": "loan-eligibility",
          "version": 3,
          "contextSchema": "loan-application",
          "description": "Can the applicant get a consumer loan?",
          "evaluationMode": "ShortCircuit",
          "expression": {
            "kind": "and",
            "children": [
              {
                "kind": "rule", "order": 10, "rule": "applicant.minimum-age",
                "parameters": { "minimumAge": 18 }
              },
              {
                "kind": "or", "order": 20,
                "children": [
                  {
                    "kind": "rule", "order": 10, "rule": "applicant.country-in",
                    "parameters": { "countries": ["BE", "LU", "NL"] }
                  },
                  { "kind": "rule", "order": 20, "rule": "loan.has-guarantor" }
                ]
              },
              {
                "kind": "not", "order": 30,
                "children": [
                  { "kind": "rule", "order": 10, "rule": "applicant.is-blacklisted" }
                ]
              }
            ]
          }
        }
        """;
}
