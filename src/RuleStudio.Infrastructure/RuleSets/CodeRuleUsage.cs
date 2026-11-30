using Microsoft.EntityFrameworkCore;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.RuleSets;

// A rule set uses a rule when its draft or one of its published versions has a node for it. Archived rule sets and
// retired versions do not count.
internal sealed class CodeRuleUsage(RuleStudioDbContext context) : ICodeRuleUsage
{
    public async Task<IReadOnlyDictionary<string, int>> CountAsync(CancellationToken ct)
    {
        var rows = await context.Database
            .SqlQuery<CodeRuleCount>($"""
                select node ->> 'rule' as "Rule", count(distinct graphs.rule_set_id)::int as "RuleSets"
                from (
                    select rule_set_id, graph from rules.rule_set_draft
                    union all
                    select rule_set_id, graph from rules.rule_set_version where status = 'Published'
                ) as graphs
                join rules.rule_set on rule_set.id = graphs.rule_set_id and rule_set.archived_at is null
                cross join lateral jsonb_array_elements(graphs.graph -> 'nodes') as node
                where node ->> 'type' = 'codeRule' and node ->> 'rule' is not null
                group by node ->> 'rule'
                """)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.ToDictionary(row => row.Rule, row => row.RuleSets, StringComparer.Ordinal);
    }
}
