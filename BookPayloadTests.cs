using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using library.minimalapi.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace library.minimalapi.tests.integration;

public sealed class BookPayloadTests : IDisposable
{
    private readonly LibraryApiFactory _factory = new();
    private static readonly Book Original = new("9780132350884", "Clean Code", "Robert C. Martin",
        "A handbook of software craftsmanship.", 464, new DateOnly(2008, 8, 1));

    [Fact]
    public async Task EmptyDescription_IsPreserved()
    {
        using var client = _factory.CreateClient();
        var book = Original with { ShortDescription = string.Empty };

        using var response = await client.PostAsJsonAsync("/book", book);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(book, await client.GetFromJsonAsync<Book>($"/book?isbn={book.Isbn}"));
    }

    [Fact]
    public async Task NonKeyConstraintFailure_IsNotReportedAsADuplicateIsbn()
    {
        // Bypass HTTP validation to exercise the persistence error filter directly.
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IBookService>();
        var invalid = Original with { ShortDescription = null! };

        var error = await Assert.ThrowsAsync<DbUpdateException>(
            () => service.CreateAsync(invalid, CancellationToken.None));
        var sqlite = Assert.IsType<SqliteException>(error.InnerException);
        Assert.Equal(1299, sqlite.SqliteExtendedErrorCode); // SQLITE_CONSTRAINT_NOTNULL
    }

    [Theory]
    [InlineData("POST", null)]
    [InlineData("POST", "null")]
    [InlineData("POST", "{")]
    [InlineData("PUT", null)]
    [InlineData("PUT", "null")]
    [InlineData("PUT", "{")]
    public async Task MissingOrMalformedBody_LeavesCatalogueIntact(string method, string? json)
    {
        await AssertRejectedAsync(method, json);
    }

    [Theory]
    [InlineData("POST", true)]
    [InlineData("POST", false)]
    [InlineData("PUT", true)]
    [InlineData("PUT", false)]
    public async Task MissingOrNullDescription_LeavesCatalogueIntact(string method, bool omit)
    {
        var payload = new JsonObject
        {
            ["isbn"] = method == "POST" ? "9780201616224" : Original.Isbn,
            ["title"] = "Another title",
            ["author"] = Original.Author,
            ["pageCount"] = 100,
            ["releaseDate"] = "2024-01-01"
        };
        if (!omit) payload["shortDescription"] = null;

        await AssertRejectedAsync(method, payload.ToJsonString());
    }

    private async Task AssertRejectedAsync(string method, string? json)
    {
        using var client = _factory.CreateClient();
        using var seed = await client.PostAsJsonAsync("/book", Original);
        Assert.Equal(HttpStatusCode.Created, seed.StatusCode);
        var before = await client.GetFromJsonAsync<Book[]>("/books");
        Assert.NotNull(before);
        Assert.Equal(Original, Assert.Single(before));

        var url = method == "POST" ? "/book" : $"/book?isbn={Original.Isbn}";
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (json is not null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.NotEmpty(problem.Errors);

        var after = await client.GetFromJsonAsync<Book[]>("/books");
        Assert.NotNull(after);
        Assert.Equal(before, after);
    }

    public void Dispose() => _factory.Dispose();
}
