using RulesEngine.Domain;

namespace RulesEngine.Application;

/// <summary>Evaluates a context against a rule set or an inline expression. Stateless and thread-safe.</summary>
/// <param name="ruleSets">The loaded rule sets.</param>
/// <param name="reader">Reads inline expressions.</param>
/// <param name="validator">Validates inline expressions.</param>
/// <param name="registry">The registered rules.</param>
/// <param name="binder">Binds the context.</param>
/// <param name="evaluator">Evaluates the tree.</param>
public sealed class EvaluateDecision(
    IRuleSetProvider ruleSets,
    IExpressionReader reader,
    ExpressionValidator validator,
    IRuleRegistry registry,
    IContextBinder binder,
    ExpressionEvaluator evaluator)
{
    private const string ExpressionLocation = "expression";

    /// <summary>Validates everything first; rules run only when all input is valid.</summary>
    /// <exception cref="RuleFailedException">A rule threw.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    public async ValueTask<EvaluationOutcome> ExecuteAsync(
        EvaluationRequest request, ExpressionLimits limits, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(limits);

        Node root;
        EvaluationMode mode;
        RuleSet? ruleSet = null;

        if (request.RuleSetId is { } id)
        {
            // Looked up once: a reload cannot change what this request evaluates or reports.
            if (!ruleSets.TryGet(id, request.RuleSetVersion, out ruleSet))
            {
                return new RuleSetNotFound();
            }

            root = ruleSet.Root;
            mode = ruleSet.Mode;
        }
        else
        {
            var expression = request.Expression
                ?? throw new ArgumentException("A rule set id or an expression is required.", nameof(request));

            var read = reader.Read(expression, ExpressionLocation);
            var validation = validator.Validate(read.Root, limits);

            ValidationError[] errors = validation.IsOverNodeLimit
                ? [.. validation.Errors]
                : [.. read.Errors, .. validation.Errors];
            if (errors.Length > 0 || validation.Root is null)
            {
                return new ExpressionInvalid(errors);
            }

            root = validation.Root;
            mode = EvaluationMode.ShortCircuit;
        }

        var context = binder.Bind(request.Context, RequirementsOf(root));
        if (context.Errors.Count > 0)
        {
            return new ContextInvalid(context.Errors);
        }

        var result = await evaluator
            .EvaluateAsync(root, request.Mode ?? mode, new BoundRuleInvoker(registry, context.Inputs), ct)
            .ConfigureAwait(false);

        return new DecisionMade(result.Decision, ruleSet?.Id, ruleSet?.Version, result.Trace);
    }

    /// <summary>What every rule of the tree reads, including rules that short-circuiting may skip.</summary>
    private InputRequirement[] RequirementsOf(Node root)
    {
        var ruleIds = new List<string>();
        Collect(root, ruleIds);

        return
        [
            .. ruleIds
                .Distinct(StringComparer.Ordinal)
                .GroupBy(InputTypeOf)
                .Select(group => new InputRequirement(group.Key, [.. group])),
        ];
    }

    // Recursion is safe: a validated tree is no deeper than the depth limit.
    private static void Collect(Node node, List<string> ruleIds)
    {
        switch (node)
        {
            case RuleNode rule:
                ruleIds.Add(rule.RuleId);
                break;

            case GroupNode group:
                foreach (var child in group.Children)
                {
                    Collect(child, ruleIds);
                }

                break;
        }
    }

    private Type InputTypeOf(string ruleId) =>
        registry.TryGet(ruleId, out var rule)
            ? rule.InputType
            : throw new InvalidOperationException($"Rule '{ruleId}' is not registered.");
}
