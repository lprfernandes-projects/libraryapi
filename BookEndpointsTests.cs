using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;

namespace library.minimalapi.tests.integration;

public class BookEndpointsTests : IDisposable
{
    private readonly LibraryApiFactory _factory = new();


    public void Dispose()
    {
        _factory.Dispose();
    }


    [Fact]
    public async Task CreateBook_CreatesBook_WhenDataIsCorrect()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();

        //Act
        var result = await httpClient.PostAsJsonAsync("/book", book);
        var createdBook = await result.Content.ReadFromJsonAsync<Book>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.Created);
        createdBook.Should().NotBeNull();
        createdBook.Should().BeEquivalentTo(book);
        result.Headers.Location.Should().Be($"/book?isbn={book.Isbn}");
    }

    [Fact]
    public async Task CreateBook_Fails_WhenIsbnIsInvalid()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook() with { Isbn = "INVALID" };

        //Act
        var result = await httpClient.PostAsJsonAsync("/book", book);
        var validation = await result.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        validation.Should().NotBeNull();
        validation.Errors.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreateBook_Fails_WhenBookExists()
    {
        // Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();

        // Act
        var firstResponse = await httpClient.PostAsJsonAsync("/book", book);
        var result = await httpClient.PostAsJsonAsync("/book", book);

        // Assert
        firstResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        await AssertProblemAsync(result, HttpStatusCode.Conflict);
    }


    [Fact]
    public async Task GetBook_ReturnsBook_WhenBookExists()
    {
        // Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();
        await httpClient.PostAsJsonAsync("/book", book);

        // Act
        var result = await httpClient.GetAsync($"/book?isbn={book.Isbn}");
        var existingBook = await result.Content.ReadFromJsonAsync<Book>();

        // Assert

        result.StatusCode.Should().Be(HttpStatusCode.OK);
        existingBook.Should().BeEquivalentTo(book);
    }


    [Fact]
    public async Task GetBook_ReturnsNotFound_WhenBookNotExist()
    {
        // Arrange
        var httpClient = _factory.CreateClient();
        var isbn = GenerateIsbn();

        // Act
        var result = await httpClient.GetAsync($"/book?isbn={isbn}");

        // Assert

        await AssertProblemAsync(result, HttpStatusCode.NotFound);
    }


    [Fact]
    public async Task GetAllBooks_ReturnsAllBooks_WhenBooksExist()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();
        await httpClient.PostAsJsonAsync("/book", book);
        var books = new List<Book>() { book };

        //Act

        var result = await httpClient.GetAsync("/books");
        var createdBooks = await result.Content.ReadFromJsonAsync<List<Book>>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        createdBooks.Should().NotBeNull();
        createdBooks.Should().BeEquivalentTo(books);
    }

    [Fact]
    public async Task GetAllBooks_ReturnsNoBooks_WhenNoBooksExist()
    {
        //Arrange
        var httpClient = _factory.CreateClient();

        //Act

        var result = await httpClient.GetAsync("/books");
        var createdBooks = await result.Content.ReadFromJsonAsync<List<Book>>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        createdBooks.Should().BeEmpty();
    }


    [Fact]
    public async Task SearchBooks_ReturnsBooks_WhenTitleMatches()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook("Clean code");
        await httpClient.PostAsJsonAsync("/book", book);
        var books = new List<Book>() { book };

        //Act

        var result = await httpClient.GetAsync("/search?SearchTerm=code");
        var foundBooks = await result.Content.ReadFromJsonAsync<List<Book>>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        foundBooks.Should().NotBeNull();
        foundBooks.Should().BeEquivalentTo(books);
    }

    [Fact]
    public async Task UpdateBook_UpdatesBook_WhenDataIsCorrect()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook() with { PageCount = 100 };
        await httpClient.PostAsJsonAsync("/book", book);

        //Act
        var updatedBook = book with { PageCount = 69 };
        var result = await httpClient.PutAsJsonAsync($"/book?isbn={book.Isbn}", updatedBook);

        var returnedBook = await result.Content.ReadFromJsonAsync<Book>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        returnedBook.Should().NotBeNull();
        returnedBook.Should().BeEquivalentTo(updatedBook);
    }

    [Fact]
    public async Task UpdateBook_DoesNotUpdatesBook_WhenDataIsIncorrect()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();
        await httpClient.PostAsJsonAsync("/book", book);

        //Act
        var updatedBook = book with { Title = string.Empty };
        var result = await httpClient.PutAsJsonAsync($"/book?isbn={book.Isbn}", updatedBook);
        var validation = await result.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        validation.Should().NotBeNull();
        validation.Errors.Should().NotBeEmpty();
    }


    [Fact]
    public async Task UpdateBook_DoesNotUpdateBook_WhenBookIsNotFound()
    {
        // Arrange
        using var httpClient = _factory.CreateClient();
        var updatedBook = GenerateBook() with
        {
            Isbn = "1000000000000"
        };

        // Act
        var result = await httpClient.PutAsJsonAsync(
            $"/book?isbn={updatedBook.Isbn}",
            updatedBook);

        // Assert
        await AssertProblemAsync(result, HttpStatusCode.NotFound);
    }


    [Fact]
    public async Task UpdateBook_DoesNotUpdatesBook_WhenIsbnDontMatch()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var updatedBook = GenerateBook() with { Isbn = "0000000000001" };

        //Act
        var result = await httpClient.PutAsJsonAsync("/book?isbn=0000000000000", updatedBook);
        var error = await result.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();

        //Assert
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Assert.Equal("application/problem+json", result.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(error);
        Assert.Equal(400, error.Status);
        Assert.Contains("isbn", error.Errors.Keys);
    }


    [Fact]
    public async Task DeleteBook_ReturnsNoContent_WhenBookExist()
    {
        //Arrange
        var httpClient = _factory.CreateClient();
        var book = GenerateBook();
        await httpClient.PostAsJsonAsync("/book", book);

        // Act
        var result = await httpClient.DeleteAsync($"/book?isbn={book.Isbn}");

        // Assert
        result.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteBook_ReturnsNotFound_WhenBookNotExist()
    {
        // Arrange
        var httpClient = _factory.CreateClient();
        var isbn = GenerateIsbn();

        // Act
        var result = await httpClient.DeleteAsync($"/book?isbn={isbn}");

        // Assert
        await AssertProblemAsync(result, HttpStatusCode.NotFound);
    }


    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)status, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
    }

    private Book GenerateBook(string title = "ABC")
    {
        return new Book(
            GenerateIsbn(),
            title,
            "LF",
            "This is a description of a book",
            Random.Shared.Next(1, 1000),
            new DateOnly(2026, 1, 1));
    }

    private string GenerateIsbn()
    {
        return $"000000{Random.Shared.Next(0, 10_000_000):D7}";
    }
}