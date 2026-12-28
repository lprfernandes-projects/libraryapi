using library.minimalapi.Contracts;
using library.minimalapi.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace library.minimalapi.Services;

public class BookService : IBookService
{
    private readonly ApplicationDbContext _dbContext;

    public BookService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Book>> ListAsync(
        string? searchTerm, int offset, int limit, CancellationToken cancellationToken)
    {
        IQueryable<Book> query = searchTerm is null ? _dbContext.Books : MatchingTitles(searchTerm);
        return await query.AsNoTracking()
            .OrderBy(book => book.Title)
            .ThenBy(book => book.Isbn)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<Book?> GetByIsbnAsync(string isbn, CancellationToken cancellationToken)
    {
        return _dbContext.Books.AsNoTracking()
            .SingleOrDefaultAsync(book => book.Isbn == isbn, cancellationToken);
    }

    public async Task<CreateBookResult> CreateAsync(Book book, CancellationToken cancellationToken)
    {
        // Books.Isbn is the primary key. Let SQLite arbitrate concurrent inserts.
        const int sqliteConstraintPrimaryKey = 1555;
        var entry = _dbContext.Books.Add(book);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return CreateBookResult.Created;
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqliteException { SqliteExtendedErrorCode: sqliteConstraintPrimaryKey }
            && ex.Entries.Count == 1 && ReferenceEquals(ex.Entries[0].Entity, book))
        {
            entry.State = EntityState.Detached;
            return CreateBookResult.DuplicateIsbn;
        }
    }

    public async Task<bool> DeleteByIsbnAsync(string isbn, CancellationToken cancellationToken)
    {
        var deleted = await _dbContext.Books
            .Where(book => book.Isbn == isbn)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted == 1;
    }

    public async Task<bool> UpdateByIsbnAsync(string isbn, Book book, CancellationToken cancellationToken)
    {
        var updated = await _dbContext.Books
            .Where(existing => existing.Isbn == isbn)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.Title, book.Title)
                .SetProperty(b => b.Author, book.Author)
                .SetProperty(b => b.ShortDescription, book.ShortDescription)
                .SetProperty(b => b.PageCount, book.PageCount)
                .SetProperty(b => b.ReleaseDate, book.ReleaseDate), cancellationToken);
        return updated == 1;
    }

    private IQueryable<Book> MatchingTitles(string searchTerm)
    {
        // SQLite's built-in lower() only handles ASCII. Keep filtering in the
        // query, with the same literal, case-insensitive comparison for all titles.
        var connection = (SqliteConnection)_dbContext.Database.GetDbConnection();
        connection.CreateFunction<string, string, bool>("library_contains",
            static (title, term) => title.Contains(term, StringComparison.OrdinalIgnoreCase),
            isDeterministic: true);

        return _dbContext.Books
            .FromSql($"SELECT * FROM Books WHERE library_contains(Title, {searchTerm}) = 1");
    }
}
