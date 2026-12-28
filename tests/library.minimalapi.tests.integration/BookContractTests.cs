using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Xunit;

namespace library.minimalapi.tests.integration;

public sealed class BookContractTests : IDisposable
{
    private readonly LibraryApiFactory _factory = new();

    private static readonly Book Original = new(
        "9780132350884", "Clean Code", "Robert C. Martin",
        "A handbook of software craftsmanship.", 464, new DateOnly(2008, 8, 1));

    private static string BookUrl => $"/book?isbn={Original.Isbn}";

    [Fact]
    public async Task UpdateBook_PersistsChangesAcrossRequests()
    {
        using var client = _factory.CreateClient();
        await AddBookAsync(client, Original);
        var updated = Original with { PageCount = 500, Title = "Revised title" };

        using var response = await client.PutAsJsonAsync(BookUrl, updated);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await client.GetFromJsonAsync<Book>(BookUrl);
        Assert.Equal(updated, stored);
    }

    [Fact]
    public async Task DeleteBook_RemovesTheBookFromSubsequentLookups()
    {
        using var client = _factory.CreateClient();
        await AddBookAsync(client, Original);
        Assert.Equal(Original, await client.GetFromJsonAsync<Book>(BookUrl));

        using var deleted = await client.DeleteAsync(BookUrl);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var lookup = await client.GetAsync(BookUrl);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Fact]
    public async Task CreateBook_RejectsDuplicateIsbnWithoutOverwritingOriginal()
    {
        using var client = _factory.CreateClient();
        await AddBookAsync(client, Original);
        var duplicate = Original with { Title = "Conflicting title" };

        using var response = await client.PostAsJsonAsync("/book", duplicate);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Original, await client.GetFromJsonAsync<Book>(BookUrl));
    }

    [Fact]
    public async Task SearchBooks_MatchesPartialTitleIgnoringCaseAndExcludesOtherBooks()
    {
        using var client = _factory.CreateClient();
        await AddBookAsync(client, Original);
        await AddBookAsync(client, Original with { Isbn = "9780201616224", Title = "Other title" });

        var matches = await client.GetFromJsonAsync<Book[]>("/search?searchTerm=lEaN");

        Assert.NotNull(matches);
        Assert.Equal(Original, Assert.Single(matches));
    }

    [Theory]
    [InlineData("GET", "/book")]
    [InlineData("GET", "/search")]
    [InlineData("GET", "/search?searchTerm=%20%20")]
    [InlineData("DELETE", "/book")]
    [InlineData("DELETE", "/book?isbn=%20%20")]
    public async Task BookEndpoints_RejectInvalidQueryParameters(string method, string url)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateBook_RequiresQueryIsbnEvenWhenBodyIncludesIt()
    {
        using var client = _factory.CreateClient();
        await AddBookAsync(client, Original);

        using var response = await client.PutAsJsonAsync("/book", Original with { PageCount = 120 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(Original, await client.GetFromJsonAsync<Book>(BookUrl));
    }

    private static async Task AddBookAsync(HttpClient client, Book book)
    {
        using var response = await client.PostAsJsonAsync("/book", book);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
