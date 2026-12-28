# Library API

[![Library API CI](https://github.com/lprfernandes-projects/libraryapi/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/lprfernandes-projects/libraryapi/actions/workflows/ci.yml) [![Application line coverage](https://raw.githubusercontent.com/lprfernandes-projects/libraryapi/refs/heads/coverage-badge/coverage.svg)](#line-coverage)

A book catalogue built with **ASP.NET Core Minimal APIs on .NET 10**. Clients can search by title and use a 13-digit ISBN to create, retrieve, update or delete a book. Entity Framework Core stores the catalogue in SQLite.

The ISBN is the book's primary key. Creating a book returns `201 Created` with its URL in the `Location` header. Submitting the same ISBN again returns `409 Conflict` and leaves the original entry unchanged.

## Run locally

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run the following commands.

```sh
git clone https://github.com/lprfernandes-projects/libraryapi.git
cd libraryapi
dotnet run --project src/library.minimalapi --launch-profile http
```

The `http` profile starts the API at `http://localhost:5018` in `Development`. On startup, EF Core applies pending migrations to `library.db` in the API project's content root.

The connection string comes from `ConnectionStrings:DefaultConnection` in [appsettings.json](src/library.minimalapi/appsettings.json). To choose another database, set the environment variable `ConnectionStrings__DefaultConnection` to a value such as `Data Source=another.db`. Relative file paths resolve against the API content root.

Open [Swagger UI](http://localhost:5018/swagger) to try the endpoints or inspect the [OpenAPI document](http://localhost:5018/openapi/v1.json). Both are available in `Development`.

## Try it

In a second terminal, use Bash and curl to add a book. The example assumes this ISBN is new to the catalogue.

```sh
curl -i 'http://localhost:5018/book' \
  -H 'Content-Type: application/json' \
  -d '{
    "isbn": "9780132350884",
    "title": "Clean Code",
    "author": "Robert C. Martin",
    "shortDescription": "A handbook of agile software craftsmanship.",
    "pageCount": 464,
    "releaseDate": "2008-08-01"
  }'
```

Look for `Location: /book?isbn=9780132350884` in the response. Repeat the request to see the conflict, then retrieve the book by ISBN or search for part of its title.

```sh
curl -i 'http://localhost:5018/book?isbn=9780132350884'
curl -i 'http://localhost:5018/search?searchTerm=clean'
```

## Endpoints

| Method | Route | Success | Selected error cases |
| --- | --- | --- | --- |
| GET | `/books` | `200` with a page of books | `400` invalid pagination |
| GET | `/book?isbn={isbn}` | `200` with the book | `400` missing ISBN, `404` unknown ISBN |
| GET | `/search?searchTerm={term}` | `200` with matching books | `400` missing or blank term, invalid pagination |
| POST | `/book` | `201` with the book and its location | `400` invalid ISBN format, `409` duplicate ISBN |
| PUT | `/book?isbn={isbn}` | `200` with the updated book | `400` ISBN mismatch, `404` unknown ISBN |
| DELETE | `/book?isbn={isbn}` | `204` with no body | `400` missing or blank ISBN, `404` unknown ISBN |

`PUT` takes the same JSON fields as `POST`. The ISBN in the body must match the query parameter. The [book model](src/library.minimalapi/Model/Book.cs) checks for exactly 13 digits without verifying the ISBN checksum.

### Pagination

`GET /books` and `GET /search` return JSON arrays ordered by title and then ISBN. Both start at `page=1` with `pageSize=20`. Set `pageSize` between 1 and 100. Pages beyond the last result return `[]`. Non-positive pages and offsets above 2,147,483,647 return `400`.

```sh
curl -i 'http://localhost:5018/books?page=1&pageSize=10'
curl -i 'http://localhost:5018/search?searchTerm=code&page=2&pageSize=5'
```

Clients that previously read the entire catalogue in one request should now request successive pages until a page contains fewer results than the page size.

### Title search

Search matches literal substrings with .NET ordinal case-insensitive comparison. The term `évora` matches `Évora` while `evora` does not. The characters `%` and `_` are literal. A SQLite function evaluates the current title, so a rename takes effect on the next search without rewriting existing records. This substring search can scan the catalogue.

### Error responses

`POST` and `PUT` require a JSON book. An absent body, the JSON literal `null` or malformed JSON returns `400`. A missing or null `shortDescription` also returns `400`. An empty description is allowed. A body sent as plain text returns `415`.

For errors, inspect the HTTP status and the `application/problem+json` body. Validation errors include an `errors` object keyed by field, or by `request` for binding failures. Missing books return `404` for lookup, update and deletion. The API returns `409` for a duplicate ISBN.

## Integration tests

From the repository root, run the suite with the .NET SDK. The API does not need to be running.

```sh
dotnet test tests/library.minimalapi.tests.integration/library.minimalapi.tests.integration.csproj
```

The xUnit suite exercises all six routes over HTTP. [Query tests](tests/library.minimalapi.tests.integration/BookQueryTests.cs) check page boundaries and title searches after a rename. [Configuration tests](tests/library.minimalapi.tests.integration/DatabaseConfigurationTests.cs) run migrations against isolated temporary files. [Endpoint tests](tests/library.minimalapi.tests.integration/BookEndpointsTests.cs) check status codes, response bodies and the `Location` header. [Contract tests](tests/library.minimalapi.tests.integration/BookContractTests.cs) use follow-up requests to verify that updates persist, deleted books disappear and a duplicate ISBN leaves the original book unchanged.

Most tests use their own [`LibraryApiFactory`](tests/library.minimalapi.tests.integration/LibraryApiFactory.cs). The factory starts the app in `Testing`, opens an in-memory SQLite connection and applies the same EF Core migrations used in development. Keeping that connection open lets requests within a test share data. Disposing the factory discards the database.

The [concurrency test](tests/library.minimalapi.tests.integration/ConcurrentBookCreationTests.cs) uses two connections to one temporary SQLite file. Both requests reach the save step before either can write. The test checks for one `201`, one `409` and a single stored book matching the successful request.

[Payload tests](tests/library.minimalapi.tests.integration/BookPayloadTests.cs) compare the catalogue before and after each rejected write. [Error contract tests](tests/library.minimalapi.tests.integration/BookErrorContractTests.cs) also check the documented error responses on an isolated Development host.

### Line coverage

The badge shows the percentage of executable application lines covered by the integration tests. It includes startup and configuration code. The [CI workflow](https://github.com/lprfernandes-projects/libraryapi/actions/workflows/ci.yml) reports build output (`obj/`) and EF Core migrations (`Migrations/`) separately and keeps the unfiltered Coverlet total in the run summary.

The badge updates when the workflow succeeds after a push to `main`.

## How a request reaches SQLite

For `POST /book`, follow the request through three files.

1. [`BookEndpoints.cs`](src/library.minimalapi/Endpoints/BookEndpoints.cs) maps the route to `CreateBookAsync`.
2. [`BookHandlers.cs`](src/library.minimalapi/Endpoints/BookHandlers.cs) calls `IBookService` and translates the result into an HTTP response.
3. [`BookService.cs`](src/library.minimalapi/Services/BookService.cs) inserts the book through EF Core. If two requests try to create the same ISBN, the SQLite primary key lets only one succeed. The service reports the duplicate to the handler, which returns `409`.
