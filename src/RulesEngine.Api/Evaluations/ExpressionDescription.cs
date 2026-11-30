namespace RulesEngine.Api.Evaluations;

/// <summary>Describes the untyped expression member in the OpenAPI document.</summary>
internal static class ExpressionDescription
{
    public const string Text =
        "An expression tree. Every node has a 'kind' ('rule', 'condition', 'and', 'or', 'xor' or 'not'), an "
        + "optional 'id' and, below a group, an 'order'. A 'rule' node names a code rule and its 'parameters'. A "
        + "'condition' node has a 'condition' { id, version, match ('all' or 'any'), clauses: 1 to 20 of "
        + "{ field, operator, value? } }; fields are dot paths into the context schema. A group has 'children'.";
}
