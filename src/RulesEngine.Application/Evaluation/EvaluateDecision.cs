using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Application.Evaluation;

/// <summary>Evaluates a context against a rule set or an inline expression. Stateless and thread-safe.</summary>
/// <param name="ruleSets">The loaded rule sets.</param>
/// <param name="reader">Reads inline expressions.</param>
/// <param name="validator">Validates inline expressions.</param>
/// <param name="registry">The registered rules.</param>
/// <param name="schemas">The registered context schemas.</param>
/// <param name="binder">Binds the context.</param>
/// <param name="evaluator">Evaluates the tree.</param>
public sealed class EvaluateDecision(
    IRuleSetProvider ruleSets,
    IExpressionReader reader,
    ExpressionValidator validator,
    IRuleRegistry registry,
    IContextSchemaRegistry schemas,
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
        ContextSchemaDescriptor schema;
        RuleSet? ruleSet = null;

        if (request.RuleSetId is { } id)
        {
            // Looked up once: a reload cannot change what this request evaluates or reports.
            if (!ruleSets.TryGet(id, request.RuleSetVersion, out ruleSet))
            {
                return ruleSets.IsUnavailable(id, request.RuleSetVersion)
                    ? new RuleSetUnavailable()
                    : new RuleSetNotFound();
            }

            root = ruleSet.Root;
            mode = ruleSet.Mode;
            schema = schemas.TryGet(ruleSet.ContextSchema, out var found)
                ? found
                : throw new InvalidOperationException(
                    $"Context schema '{ruleSet.ContextSchema}' is not registered.");
        }
        else
        {
            var expression = request.Expression
                ?? throw new ArgumentException("A rule set id or an expression is required.", nameof(request));
            var schemaId = request.ContextSchema
                ?? throw new ArgumentException("An expression needs a context schema.", nameof(request));

            var errors = new List<ValidationError>();
            if (!schemas.TryGet(schemaId, out var found))
            {
                errors.Add(ContextSchemaErrors.Unknown(schemaId));
            }

            var read = reader.Read(expression, ExpressionLocation);
            var validation = validator.Validate(read.Root, found, limits);

            if (!validation.IsOverNodeLimit)
            {
                errors.AddRange(read.Errors);
            }

            errors.AddRange(validation.Errors);
            if (errors.Count > 0 || validation.Root is null)
            {
                return new ExpressionInvalid(errors);
            }

            root = validation.Root;
            mode = EvaluationMode.ShortCircuit;
            schema = found!;
        }

        // The context must fit the whole schema, whatever the expression reads.
        var context = binder.Bind(request.Context, [RequirementOf(root, schema)]);
        if (context.Errors.Count > 0)
        {
            return new ContextInvalid(context.Errors);
        }

        // Conditions read the context JSON, which binding has just checked against the schema.
        var invoker = new BoundRuleInvoker(registry, context.Inputs, request.Context);
        var result = await evaluator.EvaluateAsync(root, request.Mode ?? mode, invoker, ct).ConfigureAwait(false);

        return new DecisionMade(result.Decision, ruleSet?.Id, ruleSet?.Version, result.Trace);
    }

    /// <summary>
    /// The record of the schema, with every rule of the tree that reads it, including rules that short-circuiting may
    /// skip. There may be none.
    /// </summary>
    private InputRequirement RequirementOf(Node root, ContextSchemaDescriptor schema)
    {
        var ruleIds = new List<string>();
        Collect(root, ruleIds);
        string[] distinct = [.. ruleIds.Distinct(StringComparer.Ordinal)];

        // Validation guarantees this for every tree; a rule that broke it would get no input.
        if (distinct.FirstOrDefault(id => InputTypeOf(id) != schema.ClrType) is { } mismatch)
        {
            throw new InvalidOperationException($"Rule '{mismatch}' does not read context schema '{schema.Id}'.");
        }

        return new InputRequirement(schema.ClrType, distinct);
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
