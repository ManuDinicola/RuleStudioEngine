using RuleStudio.Application.TestCases;
using RuleStudio.Domain;

namespace RuleStudio.Application.Ports;

/// <summary>
/// The stored test cases. It is one unit of work: what is added, changed or removed is written by
/// <see cref="TrySaveAsync"/>, together with the audit events of the same request.
/// </summary>
public interface ITestCaseStore
{
    /// <summary>The test cases of a rule set, ordered by name. Changes to them are not saved.</summary>
    Task<IReadOnlyList<TestCase>> ListAsync(string ruleSetId, CancellationToken ct);

    /// <summary>Whether the rule set has a test case.</summary>
    Task<bool> AnyAsync(string ruleSetId, CancellationToken ct);

    /// <summary>One test case of a rule set. Changes to it are saved.</summary>
    Task<TestCase?> FindAsync(string ruleSetId, Guid id, CancellationToken ct);

    /// <summary>Adds a test case.</summary>
    void Add(TestCase testCase);

    /// <summary>Removes a test case.</summary>
    void Remove(TestCase testCase);

    /// <summary>Writes the unit of work in one transaction.</summary>
    /// <returns>
    /// <see langword="false"/>, with nothing written, when the name is already used, or the test case or its rule set
    /// went away since it was read.
    /// </returns>
    Task<bool> TrySaveAsync(CancellationToken ct);
}
