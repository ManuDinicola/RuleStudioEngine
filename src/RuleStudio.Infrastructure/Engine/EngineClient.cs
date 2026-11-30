using System.Buffers;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;

namespace RuleStudio.Infrastructure.Engine;

/// <summary>The engine over HTTP. One instance, which keeps the catalog.</summary>
internal sealed class EngineClient(IHttpClientFactory clients, TimeProvider time) : IEngineClient
{
    private const string RulesPath = "api/v1/rules";
    private const string ContextSchemasPath = "api/v1/context-schemas";
    private const string ValidatePath = "api/v1/rulesets/validate";
    private const string EvaluationsPath = "api/v1/evaluations";

    private static readonly TimeSpan CatalogLifetime = TimeSpan.FromSeconds(60);

    // Strict, so that an answer with something missing is not taken for an empty one.
    private static readonly JsonSerializerOptions ReadOptions = new(JsonSerializerOptions.Web)
    {
        MaxDepth = ExpressionBuilder.MaxJsonDepth,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private volatile Cached<EngineCodeRule>? _codeRules;
    private volatile Cached<EngineContextSchema>? _contextSchemas;

    public async Task<IReadOnlyList<EngineCodeRule>> GetCodeRulesAsync(CancellationToken ct)
    {
        var cached = _codeRules;
        if (cached is null || IsExpired(cached.FetchedAt))
        {
            _codeRules = cached = await FetchAsync<EngineCodeRule>(RulesPath, ct).ConfigureAwait(false);
        }

        return cached.Items;
    }

    public async Task<IReadOnlyList<EngineContextSchema>> GetContextSchemasAsync(CancellationToken ct)
    {
        var cached = _contextSchemas;
        if (cached is null || IsExpired(cached.FetchedAt))
        {
            _contextSchemas = cached =
                await FetchAsync<EngineContextSchema>(ContextSchemasPath, ct).ConfigureAwait(false);
        }

        return cached.Items;
    }

    public async Task<IReadOnlyList<Problem>> ValidateAsync(
        EngineRuleSetDefinition definition, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(definition);
        using var content = Body(writer =>
        {
            writer.WriteString("id", definition.Id);
            writer.WriteNumber("version", definition.Version);
            writer.WriteString("contextSchema", definition.ContextSchema);
            writer.WriteString("evaluationMode", definition.EvaluationMode);
            WriteExpression(writer, definition.Expression);
        });

        var reply = await SendAsync(HttpMethod.Post, ValidatePath, content, ct).ConfigureAwait(false);
        if (reply.Status != HttpStatusCode.OK)
        {
            throw Refused(reply, ValidatePath);
        }

        var validation = Read<ValidationReply>(reply, ValidatePath);
        if (validation.Valid)
        {
            return [];
        }

        return validation.Errors.Count > 0
            ? ToProblems(validation.Errors, reply, ValidatePath)
            : throw Unexpected(reply, ValidatePath);
    }

    public async Task<EngineEvaluation> EvaluateAsync(
        string contextSchema, JsonNode expression, JsonElement context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(expression);
        using var content = Body(writer =>
        {
            writer.WriteString("contextSchema", contextSchema);
            WriteExpression(writer, expression);
            writer.WritePropertyName("context");
            if (context.ValueKind == JsonValueKind.Undefined)
            {
                writer.WriteNullValue();
            }
            else
            {
                // As it was received: the engine judges it. It was parsed already, so it is valid JSON.
                writer.WriteRawValue(context.GetRawText(), skipInputValidation: true);
            }

            writer.WriteStartObject("options");
            writer.WriteString("evaluationMode", "Full");
            writer.WriteBoolean("includeTrace", true);
            writer.WriteEndObject();
        });

        var reply = await SendAsync(HttpMethod.Post, EvaluationsPath, content, ct).ConfigureAwait(false);
        if (reply.Status == HttpStatusCode.OK)
        {
            var decision = Read<DecisionReply>(reply, EvaluationsPath);
            return decision.Trace.All(entry => entry is not null)
                ? new EngineDecision(
                    decision.Decision,
                    decision.DurationMs,
                    [.. decision.Trace.Select(e => new EngineNodeResult(e.NodeId, e.Result, e.Reason))])
                : throw Unexpected(reply, EvaluationsPath);
        }

        return (reply.Status, ProblemType(reply)) switch
        {
            (HttpStatusCode.BadRequest, "context-invalid") => new EngineContextInvalid(
                Errors<EngineContextError>(reply, EvaluationsPath)),

            // Studio writes the rest of the request, so what the engine cannot read is in the context.
            (HttpStatusCode.BadRequest, "request-invalid") => new EngineContextInvalid(
                [.. Errors<ErrorReply>(reply, EvaluationsPath)
                    .Select(error => new EngineContextError("", Message(error)))]),
            (HttpStatusCode.UnprocessableEntity, "expression-invalid") => new EngineExpressionInvalid(
                ToProblems(Errors<ErrorReply>(reply, EvaluationsPath), reply, EvaluationsPath)),
            (HttpStatusCode.InternalServerError, "rule-failed") => ToRuleFailure(reply),
            _ => throw Refused(reply, EvaluationsPath),
        };
    }

    private static EngineRuleFailure ToRuleFailure(Reply reply)
    {
        var failure = Read<RuleFailedReply>(reply, EvaluationsPath);
        return new EngineRuleFailure(failure.RuleId, failure.NodeId);
    }

    private static string Message(ErrorReply error) =>
        error.Location.Length == 0 ? error.Message : $"{error.Location}: {error.Message}";

    private static IReadOnlyList<Problem> ToProblems(IReadOnlyList<ErrorReply> errors, Reply reply, string path) =>
        errors.Count > 0
            ? [.. errors.Select(e => new Problem(e.Code, ProblemSeverities.Error, e.NodeId, Message(e)))]
            : throw Unexpected(reply, path);

    private static IReadOnlyList<T> Errors<T>(Reply reply, string path)
    {
        var errors = Read<ErrorsReply<T>>(reply, path).Errors;
        return errors.All(error => error is not null) ? errors : throw Unexpected(reply, path);
    }

    private static string? ProblemType(Reply reply)
    {
        try
        {
            return JsonSerializer.Deserialize<ProblemReply>(reply.Body, ReadOptions)?.Type;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The exception that explains a JSON failure can quote the answer, so it is not kept.
    private static T Read<T>(Reply reply, string path)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(reply.Body, ReadOptions) ?? throw Unexpected(reply, path);
        }
        catch (JsonException)
        {
            throw Unexpected(reply, path);
        }
    }

    private static Exception Refused(Reply reply, string path) =>
        reply.Status == HttpStatusCode.RequestEntityTooLarge
            ? new EngineRequestTooLargeException()
            : Unexpected(reply, path);

    private static EngineUnavailableException Unexpected(Reply reply, string path) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"The engine answered {path} with an unexpected {(int)reply.Status} response."));

    private static void WriteExpression(Utf8JsonWriter writer, JsonNode expression)
    {
        writer.WritePropertyName("expression");
        expression.WriteTo(writer, ExpressionBuilder.SerializerOptions);
    }

    private static ByteArrayContent Body(Action<Utf8JsonWriter> writeMembers)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(
            buffer, new JsonWriterOptions { MaxDepth = ExpressionBuilder.MaxJsonDepth }))
        {
            writer.WriteStartObject();
            writeMembers(writer);
            writer.WriteEndObject();
        }

        var content = new ByteArrayContent(buffer.WrittenSpan.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    private bool IsExpired(long fetchedAt) => time.GetElapsedTime(fetchedAt) >= CatalogLifetime;

    // Only a good answer is kept. Callers that arrive together may each fetch; that is cheap and rare.
    private async Task<Cached<T>> FetchAsync<T>(string path, CancellationToken ct)
        where T : class
    {
        var started = time.GetTimestamp();
        var reply = await SendAsync(HttpMethod.Get, path, null, ct).ConfigureAwait(false);
        if (reply.Status != HttpStatusCode.OK)
        {
            throw Unexpected(reply, path);
        }

        var items = Read<T[]>(reply, path);
        return items.All(item => item is not null)
            ? new Cached<T>(Array.AsReadOnly(items), started)
            : throw Unexpected(reply, path);
    }

    private async Task<Reply> SendAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        try
        {
            using var client = clients.CreateClient(EngineHttp.ClientName);
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content };

            // The whole body is read here, within the client's timeout.
            using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
            return new Reply(response.StatusCode, await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new EngineUnavailableException($"The engine did not answer {path} in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new EngineUnavailableException($"The engine could not be reached for {path}.", exception);
        }
    }

    private sealed record Cached<T>(IReadOnlyList<T> Items, long FetchedAt);

    private sealed record Reply(HttpStatusCode Status, byte[] Body);

    private sealed record ProblemReply(string? Type = null);

    private sealed record ErrorsReply<T>(IReadOnlyList<T> Errors);

    private sealed record ErrorReply(string Location, string Message, string Code, string? NodeId = null);

    private sealed record ValidationReply(bool Valid, IReadOnlyList<ErrorReply> Errors);

    private sealed record DecisionReply(bool Decision, double DurationMs, IReadOnlyList<TraceReply> Trace);

    private sealed record TraceReply(string Result, string? NodeId = null, string? Reason = null);

    private sealed record RuleFailedReply(string RuleId, string? NodeId = null);
}
