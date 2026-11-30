using System.Globalization;
using System.Text;

namespace RulesEngine.Infrastructure.Files;

/// <summary>Which files of the folder are rule sets, and whether they changed.</summary>
internal static class RuleSetFiles
{
    /// <summary>Top-level <c>*.json</c> files in a stable order.</summary>
    public static string[] List(string folder) =>
        [.. Directory.EnumerateFiles(folder).Where(IsRuleSetFile).Order(StringComparer.Ordinal)];

    /// <summary>
    /// Describes the name, size and write time of every rule-set file, following links. It differs after a change
    /// that may need a reload.
    /// </summary>
    public static string Fingerprint(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return "no folder";
            }

            var fingerprint = new StringBuilder("folder");
            foreach (var path in List(folder))
            {
                // A link keeps its own size and time when what it points to is replaced, so look at the target.
                var target = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
                var file = new FileInfo(target);
                fingerprint.Append('\n').Append(Path.GetFileName(path)).Append('|').Append(target);
                if (file.Exists)
                {
                    fingerprint.Append(
                        CultureInfo.InvariantCulture, $"|{file.Length}|{file.LastWriteTimeUtc.Ticks}");
                }
            }

            return fingerprint.ToString();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "unreadable";
        }
    }

    // Names starting with a dot are hidden files, such as editor lock files.
    private static bool IsRuleSetFile(string path) =>
        string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase)
        && !Path.GetFileName(path).StartsWith('.');
}
