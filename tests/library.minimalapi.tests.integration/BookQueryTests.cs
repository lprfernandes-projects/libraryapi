using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Xunit;

namespace library.minimalapi.tests.integration;

public sealed class BookQueryTests : IDisposable
{
    private readonly LibraryApiFactory _factory = new();

    [Fact]
    public async Task Search_RespectsAccentsAndLiteralCharactersAfterRenaming()
    {
        using var client = _factory.CreateClient();
        await AddAsync(client, 1, "Algarve");
        var book = await AddAsync(client, 2, "Guia de Évora");

        async Task<Book[]> SearchAsync(string term) =>
            await ReadAsync(client, $"/search?searchTerm={Uri.EscapeDataString(term)}&pageSize=1");

        Assert.Equal(book, Assert.Single(await SearchAsync("évora")));
        Assert.Empty(await SearchAsync("evora"));
        Assert.Empty(await SearchAsync("%_"));

        var renamed = book with { Title = "Águeda 100%_local" };
        using var response = await client.PutAsJsonAsync($"/book?isbn={book.Isbn}", renamed);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Empty(await SearchAsync("évora"));
        Assert.Equal(renamed, Assert.Single(await SearchAsync("águeda")));
        Assert.Equal(renamed, Assert.Single(await SearchAsync("%_")));
    }

    [Theory]
    [InlineData("/books?")]
    [InlineData("/search?searchTerm=guide&")]
    public async Task Pages_OrderByTitleThenIsbnEvenWhenATitleSpansPages(string url)
    {
        using var client = _factory.CreateClient();
        var third = await AddAsync(client, 2, "B Guide");
        var first = await AddAsync(client, 3, "A Guide");
        var second = await AddAsync(client, 1, "B Guide");

        Assert.Equal(new[] { first, second }, await ReadAsync(client, url + "pageSize=2"));
        Assert.Equal(third, Assert.Single(await ReadAsync(client, url + "pageSize=2&page=2")));
        Assert.Empty(await ReadAsync(client, url + "pageSize=2&page=3"));
    }

    [Fact]
    public async Task Catalogue_DefaultsToTwentyBooksPerPage()
    {
        using var client = _factory.CreateClient();
        for (var i = 1; i <= 20; i++)
            await AddAsync(client, i, "Guide");
        var last = await AddAsync(client, 21, "Guide");

        Assert.Equal(20, (await ReadAsync(client, "/books")).Length);
        Assert.Equal(last, Assert.Single(await ReadAsync(client, "/books?page=2")));
    }

    [Theory]
    [InlineData("page=abc")]
    [InlineData("page=0")]
    [InlineData("pageSize=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=1073741825&pageSize=2")]
    public async Task Queries_RejectInvalidPagesOrOffsets(string query)
    {
        using var client = _factory.CreateClient();
        using var catalogue = await client.GetAsync("/books?" + query);
        using var search = await client.GetAsync("/search?searchTerm=guide&" + query);

        Assert.Equal(HttpStatusCode.BadRequest, catalogue.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, search.StatusCode);
    }

    private static async Task<Book> AddAsync(HttpClient client, int number, string title)
    {
        var book = new Book($"978000000{number:D4}", title, "Author", "Description",
            100, new DateOnly(2020, 1, 1));
        using var response = await client.PostAsJsonAsync("/book", book);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return book;
    }

    private static async Task<Book[]> ReadAsync(HttpClient client, string url)
    {
        var books = await client.GetFromJsonAsync<Book[]>(url);
        Assert.NotNull(books);
        return books;
    }

    public void Dispose() => _factory.Dispose();
}
