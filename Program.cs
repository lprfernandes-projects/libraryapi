using library.minimalapi.Data;
using library.minimalapi.Extensions;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.InstallServices();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => { options.SwaggerEndpoint("/openapi/v1.json", "Library API v1"); });

    using var scope = app.Services.CreateScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    dbContext.Database.Migrate();
}

app.UseHttpsRedirection();

// Binding failures, such as malformed JSON, can occur before a handler runs.
app.UseStatusCodePages(context =>
{
    var http = context.HttpContext;
    var status = http.Response.StatusCode;
    var problem = status == StatusCodes.Status400BadRequest
        ? Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["request"] = ["The request could not be read. Check the JSON and query parameters."]
        })
        : Results.Problem(statusCode: status);
    return problem.ExecuteAsync(http);
});

app.MapBookEndpoints();

app.Run();
