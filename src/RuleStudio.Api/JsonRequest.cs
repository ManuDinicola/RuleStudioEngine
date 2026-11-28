using System.Text.Json;
using RuleStudio.Application;

namespace RuleStudio.Api;

/// <summary>
/// Reads a JSON request body. Instead of parameter binding, so that the size limit holds on every server and text
/// that cannot be decoded or stored is refused before it is bound.
/// </summary>
internal static class JsonRequest
{
    /// <summary>The largest body: 1 MB.</summary>
    public const int MaxBytes = 1024 * 1024;

    /// <param name="request">The request.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="options">
    /// For a body that may nest deeper than the default of 64 levels, which is enough for any other.
    /// </param>
    /// <returns>The value, or the problem to answer with.</returns>
    public static async Task<(T? Value, IResult? Problem)> ReadAsync<T>(
        HttpRequest request, CancellationToken ct, JsonSerializerOptions? options = null)
        where T : class
    {
        if (request.ContentLength > MaxBytes)
        {
            return (null, StudioProblems.PayloadTooLarge());
        }

        using var body = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (body.Length + read > MaxBytes)
            {
                return (null, StudioProblems.PayloadTooLarge());
            }

            body.Write(buffer, 0, read);
        }

        try
        {
            options ??= JsonSerializerOptions.Web;
            using var document = JsonDocument.Parse(
                body.GetBuffer().AsMemory(0, (int)body.Length),
                new JsonDocumentOptions { MaxDepth = options.MaxDepth });
            if (!InputText.IsClean(document.RootElement))
            {
                return (null, StudioProblems.RequestInvalid(
                    "The body has text with an unpaired surrogate or U+0000."));
            }

            return document.RootElement.Deserialize<T>(options) is { } value
                ? (value, null)
                : (null, StudioProblems.RequestInvalid("A body is required."));
        }
        catch (JsonException)
        {
            return (null, StudioProblems.RequestInvalid("The body is not the expected JSON."));
        }
    }
}
