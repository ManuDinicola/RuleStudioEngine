using System.Globalization;
using RuleStudio.Application.Ports;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.Audit;

/// <summary>The audit log (SPEC 2 section 7).</summary>
public sealed class AuditService(IAuditReader reader)
{
    /// <summary>Events per page, when not asked otherwise.</summary>
    public const int DefaultPageSize = 50;

    /// <summary>The most events per page.</summary>
    public const int MaxPageSize = 200;

    /// <summary>The longest entity id or actor to filter on.</summary>
    public const int MaxFilterLength = 200;

    /// <summary>A page of the events that match the query.</summary>
    public async Task<RuleSetResult<AuditPage>> QueryAsync(AuditQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page < 1)
        {
            return Invalid("page: 1 or more.");
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            return Invalid(string.Create(CultureInfo.InvariantCulture, $"pageSize: 1 to {MaxPageSize}."));
        }

        AuditEntityType? entityType = null;
        if (!string.IsNullOrEmpty(query.EntityType))
        {
            // By name only: Enum.TryParse would also take numbers.
            if (!Enum.GetNames<AuditEntityType>().Contains(query.EntityType, StringComparer.Ordinal))
            {
                return Invalid($"entityType: one of {string.Join(", ", Enum.GetNames<AuditEntityType>())}.");
            }

            entityType = Enum.Parse<AuditEntityType>(query.EntityType);
        }

        if (!IsFilterText(query.EntityId) || !IsFilterText(query.Actor))
        {
            return Invalid(string.Create(
                CultureInfo.InvariantCulture,
                $"entityId and actor: at most {MaxFilterLength} characters, without U+0000."));
        }

        // The database takes times in UTC only.
        var filter = new AuditFilter(
            entityType,
            string.IsNullOrEmpty(query.EntityId) ? null : query.EntityId,
            string.IsNullOrEmpty(query.Actor) ? null : query.Actor,
            query.From?.ToUniversalTime(),
            query.To?.ToUniversalTime());
        return new RuleSetResult<AuditPage>(
            await reader.ReadAsync(filter, query.Page, query.PageSize, ct).ConfigureAwait(false), RuleSetError.None);
    }

    private static bool IsFilterText(string? text) =>
        text is null || (text.Length <= MaxFilterLength && InputText.IsClean(text));

    private static RuleSetResult<AuditPage> Invalid(string detail) => new(null, RuleSetError.Invalid, detail);
}
