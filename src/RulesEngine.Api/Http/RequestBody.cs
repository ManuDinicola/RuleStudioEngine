using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.AspNetCore.Http.Features;
using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Http;

/// <summary>Reads a request body as strict JSON, never reading more than the size limit allows.</summary>
internal static class RequestBody
{
    // Deep enough that a too-deep expression is reported as an invalid expression, not as invalid JSON.
    private static readonly JsonDocumentOptions ParserOptions = new()
    {
        MaxDepth = 256,
        AllowDuplicateProperties = false,
    };

    public static async Task<RequestBodyRead> ReadObjectAsync(HttpRequest request, int maxBytes, CancellationToken ct)
    {
        var content = await ReadLimitedAsync(request, maxBytes, ct).ConfigureAwait(false);
        if (content is null)
        {
            return Failed(ApiProblems.PayloadTooLarge());
        }

        return request.HasJsonContentType()
            ? Parse(content)
            : Failed(ApiProblems.UnsupportedMediaType());
    }

    /// <summary>Returns null when the body is larger than <paramref name="maxBytes"/>.</summary>
    private static async Task<byte[]?> ReadLimitedAsync(HttpRequest request, int maxBytes, CancellationToken ct)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        // The server has its own limit; it must not be the smaller one.
        var serverLimit = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (serverLimit is { IsReadOnly: false } && serverLimit.MaxRequestBodySize <= maxBytes)
        {
            serverLimit.MaxRequestBodySize = maxBytes + 1L;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static RequestBodyRead Parse(byte[] content)
    {
        ReadOnlyMemory<byte> utf8 = content;
        if (utf8.Span.StartsWith(Encoding.UTF8.Preamble))
        {
            utf8 = utf8[Encoding.UTF8.Preamble.Length..];
        }

        if (!Utf8.IsValid(utf8.Span))
        {
            return Invalid("the body is not valid UTF-8");
        }

        try
        {
            using var document = JsonDocument.Parse(utf8, ParserOptions);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? new RequestBodyRead(document.RootElement.Clone(), null)
                : Invalid("the body must be a JSON object");
        }
        catch (JsonException exception)
        {
            // The exception message can quote the body, so only the position is passed on.
            return Invalid(string.Create(
                CultureInfo.InvariantCulture,
                $"the body is not valid JSON (line {exception.LineNumber + 1}, position {exception.BytePositionInLine + 1})"));
        }
        catch (InvalidOperationException)
        {
            // Raised when a name is decoded, for example an unpaired surrogate escape.
            return Invalid("the body contains a string that cannot be read");
        }
    }

    private static RequestBodyRead Invalid(string message) =>
        Failed(ApiProblems.RequestInvalid([new ValidationError("", message)]));

    private static RequestBodyRead Failed(IResult problem) => new(default, problem);
}
