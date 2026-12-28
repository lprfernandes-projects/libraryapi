using library.minimalapi.Contracts;
using library.minimalapi.Data;
using library.minimalapi.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace library.minimalapi.Extensions;

public static class BuilderExtensions
{
    public static void InstallServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddOpenApi();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        builder.Services.AddDbContext<ApplicationDbContext>((services, options) =>
        {
            var config = services.GetRequiredService<IConfiguration>();
            var environment = services.GetRequiredService<IWebHostEnvironment>();
            var configured = config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(configured))
                throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection.");

            var connection = new SqliteConnectionStringBuilder(configured);
            var path = connection.DataSource;
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("DefaultConnection needs a SQLite data source.");

            if (path != ":memory:" && connection.Mode != SqliteOpenMode.Memory
                && !path.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
                && !Path.IsPathRooted(path))
            {
                connection.DataSource = Path.GetFullPath(path, environment.ContentRootPath);
            }

            options.UseSqlite(connection.ToString());
        });

        builder.Services.AddScoped<IBookService, BookService>();
    }
}
