using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using library.minimalapi.Data;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace library.minimalapi.tests.integration;

public sealed class ConcurrentBookCreationTests
{
    [Fact]
    public async Task CreateBook_ConcurrentRequestsForSameIsbn_PersistOnlyTheWinner()
    {
        var directory = Directory.CreateTempSubdirectory("library-api-");
        try
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(directory.FullName, "books.db"),
                Pooling = false
            }.ToString();
            var gate = new TwoWritersGate();
            using var source = new LibraryApiFactory();
            using var factory = source.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services =>
                {
                    // Give each request its own connection to the same temporary database.
                    services.RemoveAll<DbConnection>();
                    services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                    services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                    services.AddDbContext<ApplicationDbContext>(options =>
                        options.UseSqlite(connectionString).AddInterceptors(gate));
                }));
            using var client = factory.CreateClient();
            var first = new Book("9780132350884", "First title", "Author",
                "Description", 100, new DateOnly(2020, 1, 1));
            var second = first with { Title = "Second title" };

            var statuses = await Task.WhenAll(PostAsync(client, first), PostAsync(client, second));

            Assert.True(gate.BothWritersArrived);
            Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, statuses.Order());
            var winner = statuses[0] == HttpStatusCode.Created ? first : second;
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await db.Books.AsNoTracking().Where(b => b.Isbn == first.Isbn).ToListAsync();
            Assert.Equal(winner, Assert.Single(stored));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient client, Book book)
    {
        using var response = await client.PostAsJsonAsync("/book", book);
        return response.StatusCode;
    }

    // Both requests must get past any existence check before either can write.
    private sealed class TwoWritersGate : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private DbConnection? _firstConnection;

        public bool BothWritersArrived => _ready.Task.IsCompletedSuccessfully;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var connection = eventData.Context!.Database.GetDbConnection();
            var first = Interlocked.CompareExchange(ref _firstConnection, connection, null);
            if (first is not null)
            {
                Assert.NotSame(first, connection);
                _ready.TrySetResult();
            }

            await _ready.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }
    }
}
