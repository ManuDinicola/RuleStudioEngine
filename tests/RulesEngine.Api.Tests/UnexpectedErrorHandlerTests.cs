using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RulesEngine.Api.Http;

namespace RulesEngine.Api.Tests;

public sealed class UnexpectedErrorHandlerTests
{
    [Theory]
    [InlineData(StatusCodes.Status400BadRequest, "request-invalid")]
    [InlineData(StatusCodes.Status408RequestTimeout, "request-invalid")]
    [InlineData(StatusCodes.Status413PayloadTooLarge, "payload-too-large")]
    public async Task A_server_rejection_keeps_its_status_without_the_exception_message(int status, string type)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        using var body = new MemoryStream();
        context.Response.Body = body;

        var handled = await new UnexpectedErrorHandler(NullLogger<UnexpectedErrorHandler>.Instance)
            .TryHandleAsync(
                context,
                new BadHttpRequestException("SECRET-VALUE", status),
                TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(status, context.Response.StatusCode);
        var problem = JsonElement.Parse(body.ToArray());
        Assert.Equal(type, problem.GetProperty("type").GetString());
        Assert.DoesNotContain("SECRET", problem.GetRawText(), StringComparison.Ordinal);
        if (type == "request-invalid")
        {
            Assert.Single(problem.GetProperty("errors").EnumerateArray());
        }
    }
}
