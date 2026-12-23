# ghlearning-cqrs-sample

[![.NET](https://github.com/gordon-hung/ghlearning-cqrs-sample/actions/workflows/dotnet.yml/badge.svg)](https://github.com/gordon-hung/ghlearning-cqrs-sample/actions/workflows/dotnet.yml) [![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/gordon-hung/ghlearning-cqrs-sample) [![codecov](https://codecov.io/gh/gordon-hung/ghlearning-cqrs-sample/graph/badge.svg?token=7GU2vKU1sT)](https://codecov.io/gh/gordon-hung/ghlearning-cqrs-sample)

**English** | [繁體中文](README.zh-TW.md)

## CQRS overview

This project applies the **CQRS** pattern to separate read operations (queries) from write operations (commands), giving a clear division of responsibilities and better maintainability.

CQRS is implemented **without MediatR**: the application layer defines its own `ICommand` / `IQuery` abstractions and handlers. Handlers are registered with **Scrutor** assembly scanning, and cross-cutting concerns are added as **decorators** (`LoggingDecorator`, `TracingCommandHandler`, `TracingQueryHandler`).

## Architecture layers

**Application layer** (`GHLearning.CQRSSample.Application`)
- Command and query handlers
- Business logic and validation rules
- Logging and tracing decorators; dependency injection for external services

**Core layer** (`GHLearning.CQRSSample.Core`)
- `IUserRepository`, `UserInfo`, `UserStatus` and parameter models

**Infrastructure layer** (`GHLearning.CQRSSample.Infrastructure`)
- Data access with Entity Framework Core and the **MongoDB** provider (`EasyDbContext`)
- Repository implementation and correlation ID provider

**Web API layer** (`GHLearning.CQRSSample.WebApi`)
- RESTful endpoints
- Request/response model mapping and HTTP routing

## Commands and queries

| Use case | Type | Endpoint |
|---|---|---|
| `Users/Create` | Command | `POST /api/Users` |
| `Users/GetByUsername` | Query | `GET /api/Users/{username}` |
| `Users/UpdateByPassword` | Command | `PATCH /api/Users/{username}/Password` |
| `Users/UpdateByStatusDelete` | Command | `DELETE /api/Users/{username}` |

### Usernames

- Creating a user whose username is already taken returns **409 Conflict**.
- Deleting only marks the user, so a deleted username can be registered again.
- A unique index on `username` that leaves out deleted users (`ux_users_username_not_deleted`) also blocks duplicates sent at the same time. It is created when the application starts. If the collection already contains duplicate usernames the index cannot be created: an error is logged and the application keeps running, so clean up the duplicates and restart.

### Example: updating a user's password

`UpdateUserByPasswordCommandHandler` shows the typical write flow:

1. Validate the user
2. Hash the password (BCrypt)
3. Update the database through `IUserRepository`

## Tech stack

- .NET 11 / ASP.NET Core Web API, Scalar API reference (`/scalar/v1`)
- EF Core + MongoDB (`MongoDB.EntityFrameworkCore`), BCrypt, FluentValidation, Scrutor
- OpenTelemetry, Serilog (Seq), Sentry
- xUnit + NSubstitute; CI with code coverage (Codecov) and JUnit test reports

## Getting started

Prerequisites: [.NET 11 SDK](https://dotnet.microsoft.com/download) and MongoDB (see `ConnectionStrings:MongoDb` in `appsettings.json`).

```bash
docker run -d --name mongo -p 27017:27017 -e MONGO_INITDB_ROOT_USERNAME=root -e MONGO_INITDB_ROOT_PASSWORD=1qaz2wsx mongo
dotnet restore
dotnet build
dotnet test
dotnet run --project src/GHLearning.CQRSSample.WebApi
```

## Benefits

1. **Separation of concerns** - commands and queries evolve independently.
2. **Testability** - dependency injection and interfaces make handlers easy to test.
3. **Extensibility** - modular design makes new features easy to add.
4. **Observability** - decorators add logging and tracing to every handler; CI keeps code quality in check.

## For AI agents

See [AGENTS.md](AGENTS.md) for repository conventions and commands.
