namespace RuleStudio.Api.Auth;

/// <summary>The Entra app roles of Rule Studio. Each one includes the rights of the one before it.</summary>
internal static class StudioRoles
{
    public const string Viewer = "RuleStudio.Viewer";
    public const string Editor = "RuleStudio.Editor";
    public const string Publisher = "RuleStudio.Publisher";

    /// <summary>All roles, lowest first.</summary>
    public static readonly IReadOnlyList<string> All = [Viewer, Editor, Publisher];
}
