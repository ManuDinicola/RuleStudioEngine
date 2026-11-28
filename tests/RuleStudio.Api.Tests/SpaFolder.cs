namespace RuleStudio.Api.Tests;

/// <summary>A built SPA in a temporary folder: <c>index.html</c> and one script.</summary>
internal sealed class SpaFolder : IDisposable
{
    public const string Index = "<!doctype html><title>Rule Studio</title><script type=\"module\" src=\"/assets/app.js\"></script>";

    public const string Script = "console.log('studio');";

    public SpaFolder()
    {
        Directory.CreateDirectory(System.IO.Path.Combine(Path, "assets"));
        File.WriteAllText(System.IO.Path.Combine(Path, "index.html"), Index);
        File.WriteAllText(System.IO.Path.Combine(Path, "assets", "app.js"), Script);
    }

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "studio-spa-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
