using Microsoft.AspNetCore.DataProtection;

namespace RuleStudio.Api.Security;

/// <summary>
/// Where the Data Protection keys are kept. They protect the sign-in cookie and the antiforgery tokens, so keys that
/// are lost at a restart, or differ between instances, sign users out and make their changes fail. With
/// <c>RuleStudio:DataProtection:KeysPath</c> set, they are files in that folder, which must outlive the process and be
/// shared by all instances. The files are <em>not encrypted</em>: whoever reads them can forge a sign-in, so only
/// Studio may read the folder. Without the setting, ASP.NET Core's own default applies.
/// </summary>
internal static class KeyStorage
{
    private const string Setting = "RuleStudio:DataProtection:KeysPath";

    public static IServiceCollection AddKeyStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var path = configuration[Setting];
        if (string.IsNullOrWhiteSpace(path))
        {
            return services;
        }

        var folder = Writable(path);

        // The name keeps the keys usable when Studio is installed somewhere else: the default is the install folder.
        services.AddDataProtection().SetApplicationName("RuleStudio").PersistKeysToFileSystem(folder);
        return services;
    }

    // Data Protection would only fail at the first request that needs a key.
    private static DirectoryInfo Writable(string path)
    {
        try
        {
            var folder = Directory.CreateDirectory(path);
            using var probe = new FileStream(
                Path.Combine(folder.FullName, $".probe-{Guid.NewGuid():N}"),
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);
            return folder;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new InvalidOperationException($"{Setting}: '{path}' is not a folder Studio can write to.", error);
        }
    }
}
