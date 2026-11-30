using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Application.Ports;
using RuleStudio.Application.TestCases;
using RuleStudio.Domain;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Infrastructure.TestCases;

internal sealed class TestCaseStore(RuleStudioDbContext context) : ITestCaseStore
{
    public async Task<IReadOnlyList<TestCase>> ListAsync(string ruleSetId, CancellationToken ct) =>
        await context.TestCases.AsNoTracking()
            .Where(testCase => testCase.RuleSetId == ruleSetId)
            .OrderBy(testCase => testCase.Name)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<bool> AnyAsync(string ruleSetId, CancellationToken ct) =>
        context.TestCases.AnyAsync(testCase => testCase.RuleSetId == ruleSetId, ct);

    public Task<TestCase?> FindAsync(string ruleSetId, Guid id, CancellationToken ct) =>
        context.TestCases.SingleOrDefaultAsync(
            testCase => testCase.RuleSetId == ruleSetId && testCase.Id == id, ct);

    public void Add(TestCase testCase) => context.TestCases.Add(testCase);

    public void Remove(TestCase testCase) => context.TestCases.Remove(testCase);

    public async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation,
        })
        {
            return false;
        }
    }
}
