using System.Buffers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Json;
using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Postgres;

/// <summary>
/// Loads every published version of the rule sets that are not archived, and validates each one on its own: an
/// invalid version is reported, not fatal.
/// </summary>
internal sealed class PostgresRuleSetLoader(
    PostgresConnections connections,
    IExpressionReader reader,
    JsonRuleSetDefinitionValidator validator,
    IOptions<EvaluationLimitOptions> options)
{
    // SPEC 2 section 9. The engine role needs select on these two tables only.
    private const string Query = """
        select v.rule_set_id, v.version, s.description, v.context_schema, v.evaluation_mode, v.expression
        from rules.rule_set_version v
        join rules.rule_set s on s.id = v.rule_set_id
        where v.status = 'Published' and s.archived_at is null
        """;

    /// <exception cref="Npgsql.NpgsqlException">The database could not be read.</exception>
    public async Task<PostgresRuleSetLoad> LoadAsync(CancellationToken ct)
    {
        // Read everything first, so that the connection goes back to the pool before validation starts.
        var rows = await ReadAsync(ct).ConfigureAwait(false);

        var limits = options.Value.Expression;
        var ruleSets = new List<LoadedRuleSet>();
        var invalid = new List<InvalidRuleSetVersion>();
        foreach (var row in rows)
        {
            var errors = new List<ValidationError>();
            try
            {
                if (Check(row, limits, errors) is { } loaded)
                {
                    ruleSets.Add(loaded);
                    continue;
                }
            }
            catch (Exception exception)
            {
                // A rule author's code runs during the check and may throw anything. That must not fail the load of
                // the other versions. A message can quote the row's values, so only the type is reported.
                errors = [new ValidationError("", $"the check threw {exception.GetType().FullName}")];
            }

            invalid.Add(new InvalidRuleSetVersion(row.Id, row.Version, errors));
        }

        return new PostgresRuleSetLoad(
            new RuleSetSnapshot(ruleSets, invalid.Select(version => (version.Id, version.Version))), invalid);
    }

    /// <summary>The version, or null when problems were added to <paramref name="errors"/>.</summary>
    private LoadedRuleSet? Check(PostgresRuleSetRow row, ExpressionLimits limits, List<ValidationError> errors)
    {
        var document = RuleSetDocumentReader.Read(Definition(row), reader, errors);
        var root = document is null ? null : validator.ValidateContent(document, limits, errors);
        if (errors.Count > 0)
        {
            return null;
        }

        // With no problem reported, the document and its tree are complete.
        var ruleSet = new RuleSet(
            row.Id, row.Version, document!.Description, document.Mode, root!, document.ContextSchema!);
        return new LoadedRuleSet(ruleSet, document.Json);
    }

    private async Task<List<PostgresRuleSetRow>> ReadAsync(CancellationToken ct)
    {
        var rows = new List<PostgresRuleSetRow>();
        await using var command = connections.Queries.CreateCommand(Query);
        await using var result = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await result.ReadAsync(ct).ConfigureAwait(false))
        {
            rows.Add(new PostgresRuleSetRow(
                result.GetString(0),
                result.GetInt32(1),
                result.IsDBNull(2) ? null : result.GetString(2),
                result.GetString(3),
                result.GetString(4),
                result.GetString(5)));
        }

        return rows;
    }

    /// <summary>
    /// The version as a rule-set definition, so that it is validated like a file and returned like one. The
    /// expression column holds the expression only; everything else comes from the other columns.
    /// </summary>
    private static ReadOnlyMemory<byte> Definition(PostgresRuleSetRow row)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("id", row.Id);
            writer.WriteNumber("version", row.Version);
            if (row.Description is not null)
            {
                writer.WriteString("description", row.Description);
            }

            writer.WriteString("evaluationMode", row.EvaluationMode);
            writer.WriteString("contextSchema", row.ContextSchema);
            writer.WritePropertyName("expression");

            // jsonb is always valid JSON. The reader checks the nesting depth and reports it as an error.
            writer.WriteRawValue(row.Expression, skipInputValidation: true);
            writer.WriteEndObject();
        }

        return buffer.WrittenMemory;
    }
}
