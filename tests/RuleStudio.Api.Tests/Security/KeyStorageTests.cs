using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace RuleStudio.Api.Tests.Security;

/// <summary>
/// The Data Protection keys protect the sign-in cookie and the antiforgery tokens. Kept in a folder that outlives the
/// process, a restart signs nobody out.
/// </summary>
public sealed class KeyStorageTests : IDisposable
{
    private const string Setting = "RuleStudio:DataProtection:KeysPath";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("studio-keys-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task What_one_host_protects_the_next_one_reads_from_the_key_folder()
    {
        var keys = Path.Combine(_folder.FullName, "keys");
        string secret;
        await using (var first = new StudioApi().WithSetting(Setting, keys))
        {
            secret = Protector(first).Protect("signed in");
        }

        Assert.NotEmpty(Directory.GetFiles(keys, "key-*.xml"));
        await using var second = new StudioApi().WithSetting(Setting, keys);
        Assert.Equal("signed in", Protector(second).Unprotect(secret));
    }

    [Fact]
    public async Task The_keys_do_not_depend_on_where_Studio_is_installed()
    {
        await using var api = new StudioApi().WithSetting(Setting, _folder.FullName);

        var options = api.Services.GetRequiredService<IOptions<DataProtectionOptions>>();

        Assert.Equal("RuleStudio", options.Value.ApplicationDiscriminator);
    }

    [Fact]
    public async Task A_key_folder_that_cannot_be_written_stops_startup()
    {
        var file = Path.Combine(_folder.FullName, "taken");
        await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
        await using var api = new StudioApi().WithSetting(Setting, file);

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains(Setting, error.Message, StringComparison.Ordinal);
    }

    private static IDataProtector Protector(StudioApi api) =>
        api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
}
