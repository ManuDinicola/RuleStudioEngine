using System.Globalization;
using Microsoft.Extensions.Options;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>Loads every rule-set file of the folder and collects every error.</summary>
internal sealed class RuleSetLoader(
    RuleSetLocation location,
    IExpressionReader reader,
    ExpressionValidator validator,
    IOptions<RulesEngineOptions> options) : IRuleSetLoader
{
    public RuleSetLoad Load()
    {
        var folder = location.Folder;
        if (!Directory.Exists(folder))
        {
            return Failed(new RuleSetFileError(folder, "", "the rule-set folder does not exist"));
        }

        string[] files;
        try
        {
            files = RuleSetFiles.List(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(new RuleSetFileError(folder, "", "the rule-set folder could not be read"))
                with { CouldNotRead = true };
        }

        // An empty folder is more likely an accident than a wish to remove every rule set.
        if (files.Length == 0)
        {
            return Failed(new RuleSetFileError(folder, "", "the rule-set folder contains no *.json file"));
        }

        var limits = new ExpressionLimits(options.Value.MaxDepth, options.Value.MaxNodes);
        var ruleSets = new List<LoadedRuleSet>();
        var errors = new List<RuleSetFileError>();
        var definedIn = new Dictionary<(string Id, int Version), string>();

        var couldNotRead = false;
        foreach (var path in files)
        {
            couldNotRead |= !LoadFile(path, limits, ruleSets, errors, definedIn);
        }

        return errors.Count == 0
            ? new RuleSetLoad(new RuleSetSnapshot(ruleSets), [])
            : new RuleSetLoad(null, errors, couldNotRead);
    }

    private static RuleSetLoad Failed(RuleSetFileError error) => new(null, [error]);

    /// <summary>Returns false when the file could not be read.</summary>
    private bool LoadFile(
        string path,
        ExpressionLimits limits,
        List<LoadedRuleSet> ruleSets,
        List<RuleSetFileError> errors,
        Dictionary<(string Id, int Version), string> definedIn)
    {
        var file = Path.GetFileName(path);

        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            errors.Add(new RuleSetFileError(file, "", "could not be read"));
            return false;
        }

        var problems = new List<ValidationError>();
        var document = RuleSetDocumentReader.Read(content, reader, problems);
        Node? root = null;

        if (document?.Expression is { } expression)
        {
            var validation = validator.Validate(expression, limits);
            if (validation.IsOverNodeLimit)
            {
                problems.RemoveAll(
                    problem => problem.Location.StartsWith("expression", StringComparison.Ordinal));
            }

            problems.AddRange(validation.Errors);
            root = validation.Root;
        }

        // Checked even for an otherwise invalid file, so that all errors appear at once.
        if (document is { Id: { } id, Version: { } version } && !definedIn.TryAdd((id, version), file))
        {
            problems.Add(new ValidationError("", string.Create(
                CultureInfo.InvariantCulture,
                $"rule set '{id}' version {version} is already defined in {definedIn[(id, version)]}")));
        }

        if (problems.Count > 0)
        {
            errors.AddRange(problems.Select(
                problem => new RuleSetFileError(file, problem.Location, problem.Message)));
            return true;
        }

        // With no problem reported, the document and its tree are complete.
        var ruleSet = new RuleSet(
            document!.Id!, document.Version!.Value, document.Description, document.Mode, root!);
        ruleSets.Add(new LoadedRuleSet(ruleSet, document.Json));
        return true;
    }
}
