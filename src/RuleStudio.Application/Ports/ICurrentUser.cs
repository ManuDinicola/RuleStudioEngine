namespace RuleStudio.Application.Ports;

/// <summary>The user the current request is made by, as the audit log and four-eyes checks name them.</summary>
public interface ICurrentUser
{
    /// <summary>
    /// The user's name: <c>preferred_username</c> with Microsoft Entra ID, the configured or overridden name with
    /// DevAuth. Never empty.
    /// </summary>
    string Name { get; }
}
