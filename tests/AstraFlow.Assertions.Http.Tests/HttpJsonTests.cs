using System.Net;
using System.Text;
using Xunit;

namespace AstraFlow.Assertions.Http.Tests;

public class HttpJsonTests
{
    [Fact]
    public async Task InvalidUtf8CannotMatchAReplacementCharacter()
    {
        using var response = new HttpResponseMessage { Content = new ByteArrayContent([34, 255, 34]) };
        response.Content.Headers.ContentType = new("application/json");
        var error = await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            response.Should().HaveJsonEquivalentToAsync("\"\uFFFD\""));
        Assert.DoesNotContain("\uFFFD", error.Message);
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            response.Should().HaveJsonAtAsync("", "\"\uFFFD\""));
        using var valid = Response("\"\uFFFD\"");
        await valid.Should().HaveJsonEquivalentToAsync("\"\uFFFD\"");
    }

    [Fact]
    public async Task EquivalentJson_AllowsReorderedKeysAndSupportsEscapedJsonPointers()
    {
        const string body = """{"a/b":[{"~key":"value"}],"id":1}""";
        using var response = Response(body, "application/vnd.demo+json");
        var result = await response.Should().BeSuccessful().HaveJsonEquivalentToAsync(
            """{"id":1,"a/b":[{"~key":"\u0076alue"}]}""");
        await result.And.HaveJsonAtAsync("/a~1b/0/~0key", "\"value\"");
        await result.And.HaveJsonAtAsync("", body);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("""{"key":1,"key":1}""", """{"key":1}""")]
    [InlineData("""{"key":"secret"}""", """{"Key":"secret"}""")]
    [InlineData("""["secret",2]""", """[2,"secret"]""")]
    [InlineData("""{"secret":1""", "null")]
    [InlineData("""{"secret":1}""", "null")]
    [InlineData("9007199254740992", "9007199254740993")]
    public async Task InvalidOrDifferentBodies_AreRejectedWithoutExposingValues(string body, string expected)
    {
        using var response = Response(body);
        var error = await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => response.Should().HaveJsonEquivalentToAsync(expected));
        Assert.DoesNotContain("secret", error.ToString());
    }

    [Theory]
    [InlineData("/01")]
    [InlineData("/-")]
    [InlineData("/ 0")]
    [InlineData("/0/missing")]
    public async Task InvalidArrayIndexesAndMissingPathsFail(string pointer)
    {
        using var response = Response("[null,null]");
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() => response.Should().HaveJsonAtAsync(pointer, "null"));
    }

    [Fact]
    public async Task MalformedPointerOrExpectedBody_IsCallerError()
    {
        using var response = Response("{}");
        await Assert.ThrowsAsync<ArgumentException>(() => response.Should().HaveJsonAtAsync("/~2", "true"));
        await Assert.ThrowsAsync<ArgumentException>(() => response.Should().HaveJsonEquivalentToAsync("{"));
    }

    [Fact]
    public async Task ProblemDetails_RequiresMatchingStatusTypeAndExactValidationFields()
    {
        using var response = Response("""{"type":"urn:bad","status":422,"errors":{"Name":["secret"],"Code":["invalid"]}}""",
            "application/problem+json", HttpStatusCode.UnprocessableEntity);
        await response.Should().HaveProblemDetailsAsync(HttpStatusCode.UnprocessableEntity, "urn:bad");
        await response.Should().HaveValidationProblemAsync(HttpStatusCode.UnprocessableEntity, ["Code", "Name"]);
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            response.Should().HaveProblemDetailsAsync(HttpStatusCode.UnprocessableEntity, "urn:other"));
        var error = await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            response.Should().HaveValidationProblemAsync(HttpStatusCode.UnprocessableEntity, ["Name"]));
        Assert.DoesNotContain("secret", error.ToString());
    }

    [Theory]
    [InlineData("""{"status":400,"errors":{"A":[]}}""")]
    [InlineData("""{"status":400,"errors":{"A":[42]}}""")]
    [InlineData("""{"status":401,"errors":{"A":["message"]}}""")]
    [InlineData("""{"status":400,"errors":{"A":["message"],"A":["other"]}}""")]
    public async Task InvalidProblemDocument_Fails(string body)
    {
        using var response = Response(body, "application/problem+json", HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            response.Should().HaveValidationProblemAsync(HttpStatusCode.BadRequest, ["A"]));
    }

    [Fact]
    public async Task CancellationAndIncorrectMediaTypesAreNotIgnored()
    {
        using var response = Response("{}", "text/plain");
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            response.Should().HaveJsonEquivalentToAsync("{}", new CancellationToken(true)));
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() => response.Should().HaveJsonEquivalentToAsync("{}"));
        using var jsonProblem = Response("""{"status":400}""", status: HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<AstraFlowAssertionException>(() =>
            jsonProblem.Should().HaveProblemDetailsAsync(HttpStatusCode.BadRequest));
    }

    private static HttpResponseMessage Response(string body, string contentType = "application/json",
        HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, contentType) };
}
