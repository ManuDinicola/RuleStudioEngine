namespace RulesEngine.Api.Evaluations;

/// <summary>The log messages of an evaluation. None carries the context, the trace or a rule reason.</summary>
internal static partial class EvaluationLog
{
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Evaluation {EvaluationId} of rule set {RuleSetId} version {RuleSetVersion}: "
            + "decision {Decision} in {DurationMs} ms")]
    public static partial void Decided(
        ILogger logger, Guid evaluationId, string ruleSetId, int? ruleSetVersion, bool decision, double durationMs);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Rule {RuleId} at {Path} failed in evaluation {EvaluationId}: {Failure}")]
    public static partial void RuleFailed(
        ILogger logger, string ruleId, string path, Guid evaluationId, string failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error: {Failure}")]
    public static partial void Unexpected(ILogger logger, string failure);
}
