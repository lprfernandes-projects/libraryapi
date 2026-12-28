using library.minimalapi.Contracts;

namespace library.minimalapi.Extensions;

public static class BookHandlers
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public static Task<IResult> GetAllBooksAsync(
        IBookService bookService, CancellationToken cancellationToken,
        int page = 1, int pageSize = DefaultPageSize) =>
        ListBooksAsync(bookService, null, page, pageSize, cancellationToken);

    public static async Task<IResult> SearchBooksByTitleAsync(
        string? searchTerm, IBookService bookService, CancellationToken cancellationToken,
        int page = 1, int pageSize = DefaultPageSize)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return Invalid(nameof(searchTerm), "Enter a search term.");

        return await ListBooksAsync(bookService, searchTerm, page, pageSize, cancellationToken);
    }

    private static async Task<IResult> ListBooksAsync(
        IBookService bookService, string? searchTerm, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1)
            return Invalid(nameof(page), "Page numbers start at 1.");
        if (pageSize is < 1 or > MaxPageSize)
            return Invalid(nameof(pageSize), $"Choose a page size between 1 and {MaxPageSize}.");

        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue)
            return Invalid(nameof(page), "The requested page is too far into the catalogue.");

        var books = await bookService.ListAsync(searchTerm, (int)offset, pageSize, cancellationToken);
        return Results.Ok(books);
    }

    public static async Task<IResult> GetBookByIsbnAsync(
        string? isbn, IBookService bookService, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(isbn)) return MissingIsbn();

        var book = await bookService.GetByIsbnAsync(isbn, cancellationToken);
        return book is null ? BookNotFound() : Results.Ok(book);
    }

    public static async Task<IResult> CreateBookAsync(
        Book? book, IBookService bookService, CancellationToken cancellationToken)
    {
        if (book is null) return MissingBook();

        var result = await bookService.CreateAsync(book, cancellationToken);
        if (result == CreateBookResult.DuplicateIsbn)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Duplicate ISBN",
                detail: "A book with this ISBN already exists.");
        }

        return Results.Created($"/book?isbn={book.Isbn}", book);
    }

    public static async Task<IResult> UpdateBookAsync(
        string? isbn, Book? book, IBookService bookService, CancellationToken cancellationToken)
    {
        if (book is null) return MissingBook();
        if (string.IsNullOrWhiteSpace(isbn)) return MissingIsbn();
        if (isbn != book.Isbn)
            return Invalid(nameof(isbn), "The query ISBN must match the ISBN in the book.");

        var updated = await bookService.UpdateByIsbnAsync(isbn, book, cancellationToken);
        return updated ? Results.Ok(book) : BookNotFound();
    }

    public static async Task<IResult> DeleteBookAsync(
        string? isbn, IBookService bookService, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(isbn)) return MissingIsbn();

        var deleted = await bookService.DeleteByIsbnAsync(isbn, cancellationToken);
        return deleted ? Results.NoContent() : BookNotFound();
    }

    private static IResult MissingBook() => Invalid("book", "A book is required.");

    private static IResult MissingIsbn() => Invalid("isbn", "An ISBN is required.");

    private static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    private static IResult BookNotFound() =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Book not found",
            detail: "No book was found with this ISBN.");
}
