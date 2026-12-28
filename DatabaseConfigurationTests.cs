using library.minimalapi.Contracts;
using library.minimalapi.Data;
using library.minimalapi.Extensions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace library.minimalapi.tests.integration;

public sealed class DatabaseConfigurationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("library-config-");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfiguredDatabase_SupportsWritesAndSearchAtTheExpectedPath(bool relative)
    {
        var file = Path.Combine(_root.FullName, "custom catalogue.db");
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = relative ? Path.GetFileName(file) : file,
            Pooling = false
        };
        await using var app = BuildApp(connection.ToString());
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var effective = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal(file, effective.DataSource);
        Assert.False(effective.Pooling);

        await db.Database.MigrateAsync();
        var service = scope.ServiceProvider.GetRequiredService<IBookService>();
        var book = new Book("9780132350884", "Évora", "Author", "",
            100, new DateOnly(2020, 1, 1));
        Assert.Equal(CreateBookResult.Created, await service.CreateAsync(book, CancellationToken.None));
        var matches = await service.ListAsync("évora", 0, 20, CancellationToken.None);
        Assert.Equal(book, Assert.Single(matches));
        Assert.True(File.Exists(file));
        Assert.False(File.Exists(Path.Combine(_root.FullName, "library.db")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("Pooling=False")]
    public async Task MissingSettings_DoNotCreateAFallbackDatabase(string? configured)
    {
        await using var app = BuildApp(configured);
        using var scope = app.Services.CreateScope();
        var error = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        Assert.Contains("DefaultConnection", error.Message);
        Assert.Empty(_root.GetFiles("*.db"));
    }

    private WebApplication BuildApp(string? configured)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
            ContentRootPath = _root.FullName
        });
        builder.Configuration["ConnectionStrings:DefaultConnection"] = configured;
        builder.InstallServices();
        return builder.Build();
    }

    public void Dispose() => _root.Delete(recursive: true);
}
