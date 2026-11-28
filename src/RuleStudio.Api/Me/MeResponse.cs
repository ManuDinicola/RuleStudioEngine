namespace RuleStudio.Api.Me;

/// <summary>The signed-in user, what the SPA may show them, and the token for changing calls.</summary>
/// <param name="Name">The user's name, as the audit log records it.</param>
/// <param name="Roles">The Studio roles the user has, including those a higher role implies, lowest first.</param>
/// <param name="CanEdit">Editor or Publisher.</param>
/// <param name="CanPublish">Publisher.</param>
/// <param name="FourEyes">Whether the last editor of a draft is kept from publishing it.</param>
/// <param name="AntiforgeryToken">Sent back in the <c>X-XSRF-TOKEN</c> header on every changing API call.</param>
internal sealed record MeResponse(
    string Name,
    IReadOnlyList<string> Roles,
    bool CanEdit,
    bool CanPublish,
    bool FourEyes,
    string AntiforgeryToken);
