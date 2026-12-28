using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace library.minimalapi.tests.integration;

public sealed class BookErrorContractTests : IDisposable
{
    private readonly LibraryApiFactory _factory = new();

    [Theory]
    [InlineData("GET", "/book?isbn=%20", "isbn")]
    [InlineData("GET", "/search?searchTerm=%20", "searchTerm")]
    [InlineData("DELETE", "/book", "isbn")]
    public async Task MissingParameter_IdentifiesTheField(string method, string url, string field)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.NotEmpty(problem.Errors[field]);
    }

    [Fact]
    public async Task NonJsonBody_ReturnsUnsupportedMediaType()
    {
        using var client = _factory.CreateClient();
        using var body = new StringContent("a book", Encoding.UTF8, "text/plain");
        using var response = await client.PostAsync("/book", body);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(415, problem.Status);
    }

    [Fact]
    public async Task DevelopmentDocument_DescribesErrorResponses()
    {
        using var development = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = development.CreateClient();
        using var document = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        Assert.NotNull(document);
        var paths = document.RootElement.GetProperty("paths");

        void Expect(string route, string method, params string[] statuses)
        {
            var responses = paths.GetProperty(route).GetProperty(method).GetProperty("responses");
            foreach (var status in statuses)
            {
                var content = responses.GetProperty(status).GetProperty("content");
                Assert.True(content.TryGetProperty("application/problem+json", out _),
                    $"{method} {route} should document a problem response for {status}.");
            }
        }

        Expect("/books", "get", "400");
        Expect("/book", "get", "400", "404");
        Expect("/book", "post", "400", "409", "415");
        Expect("/book", "put", "400", "404", "415");
        Expect("/book", "delete", "400", "404");
        Expect("/search", "get", "400");
    }

    [Fact]
    public async Task OpenApiDocument_IsNotRegisteredInTesting()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
