namespace library.minimalapi.Contracts;

public enum CreateBookResult
{
    Created,
    DuplicateIsbn
}

public interface IBookService
{
    Task<IReadOnlyList<Book>> ListAsync(string? searchTerm, int offset, int limit, CancellationToken cancellationToken);
    Task<Book?> GetByIsbnAsync(string isbn, CancellationToken cancellationToken);
    Task<bool> DeleteByIsbnAsync(string isbn, CancellationToken cancellationToken);
    Task<bool> UpdateByIsbnAsync(string isbn, Book book, CancellationToken cancellationToken);
    Task<CreateBookResult> CreateAsync(Book book, CancellationToken cancellationToken);
}
