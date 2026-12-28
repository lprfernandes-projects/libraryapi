namespace library.minimalapi.Extensions;

public static class BookEndpoints
{
    private const string ContentType = "application/json";
    private const string Tag = "Books";
    private const string BaseRoute = "/book";

    public static void MapBookEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet($"{BaseRoute}s", BookHandlers.GetAllBooksAsync)
            .WithName("Get Books")
            .Produces<IEnumerable<Book>>()
            .ProducesValidationProblem()
            .WithTags(Tag);

        app.MapGet(BaseRoute, BookHandlers.GetBookByIsbnAsync)
            .WithName("Get book by Isbn")
            .Produces<Book>()
            .ProducesValidationProblem()
            .ProducesProblem(404)
            .WithTags(Tag);

        app.MapGet("/search", BookHandlers.SearchBooksByTitleAsync)
            .WithName("Search per Title")
            .Produces<IEnumerable<Book>>()
            .ProducesValidationProblem()
            .WithTags(Tag);

        app.MapPut(BaseRoute, BookHandlers.UpdateBookAsync)
            .WithName("Update book by Isbn")
            .Accepts<Book>(ContentType)
            .Produces<Book>()
            .ProducesValidationProblem()
            .ProducesProblem(404)
            .ProducesProblem(415)
            .WithTags(Tag);

        app.MapPost(BaseRoute, BookHandlers.CreateBookAsync)
            .WithName("Create book")
            .Accepts<Book>(ContentType)
            .Produces<Book>(201)
            .ProducesValidationProblem()
            .ProducesProblem(409)
            .ProducesProblem(415)
            .WithTags(Tag);

        app.MapDelete(BaseRoute, BookHandlers.DeleteBookAsync)
            .WithName("Delete book by Isbn")
            .Produces(204)
            .ProducesValidationProblem()
            .ProducesProblem(404)
            .WithTags(Tag);
    }
}
