# AGENTS.md

## Architecture

The ridesharing project is a modular monolith. Every module must be built on layer separation:

- **Domain** - isolated business logic. Must not depend on infrastructure.
- **Service** - orchestration of business logic and infrastructure.
- **Infrastructure** - integration with infrastructure.
- **Api** - classes that expose the module's interface to other modules, plus controllers.

## Infrastructure

- Create folders in `Infrastructure` whose names show which infrastructure they work with (e.g. `Postgres`, `Redis`, etc.).
- In the database folder, create a `Tables` folder. Each table's Fluent API configuration must be stored in its own separate file.
- The `DbContext` configuration must be stored directly in the database folder.
- Each module must work in its own database schema. This must be taken into account when configuring the `DbContext` (for example, `modelBuilder.HasDefaultSchema("bookings")`).
- All migrations must be stored separately in a `Migrations` folder. The `Migrations` folder must contain a separate folder for each module (e.g. `Migrations/Bookings`).

## Infrastructure Management

- Infrastructure (databases, caches, etc.) is managed through .NET Aspire in the `AppHost` project (`AppHost1`). Resource definitions and their configuration belong there.

## Repositories & Adapters

- For databases, the Repository pattern is not used. Entity Framework (`DbContext`) must be used directly.
- If no library provides an abstraction over an infrastructure tool, access that tool through a Repository or Adapter:
  - Use the **Repository** pattern when the tool stores data (interfaces in `Service/Repositories`, implementations in the tool's folder inside `Infrastructure`).
  - Use the **Adapter** suffix when the infrastructure tool does not store data (interfaces in `Service/Adapters`, implementations in the tool's folder inside `Infrastructure`).
- An SDK is not considered an abstraction.
- Infrastructure tool names must not leak into `Service`-layer interface names (for example, `IRouteCalculatorAdapter` instead of `IOsrmAdapter`), while the implementation class in `Infrastructure/<Tool>` is named after the tool (for example, `OsrmAdapter` in `Infrastructure/Osrm`).

## Api

- Module `Api` classes (used to expose a module's interface to other modules) must not use DTOs — only plain parameters.

## Naming

- Every class name must end with a suffix indicating its role: `BookingService`, `BookingsDbContext`, etc.

## DTOs

- DTOs must be stored in the `Dto` folder inside the `Service` layer.
- The `Dto` folder must contain two subfolders, `Request` and `Response`; DTOs are split accordingly:
  - `Request` - data the frontend sends to the server.
  - `Response` - data returned to the frontend.
- Every DTO name must end with `RequestDto`, `ResponseDto`, or just `Dto` if it is a nested DTO.
- Public methods of `Service` classes must accept only DTOs as parameters and return only DTOs. Private methods are exempt from this rule.

## Module Configuration

Every module must have its own configuration class named `<ModuleName>Module` that registers classes for dependency injection. Example:

```csharp
using Ridesharing.Bookings.Infrastructure.Database;
using Ridesharing.Bookings.Service;
using Microsoft.EntityFrameworkCore;

namespace Ridesharing.Bookings;

public static class BookingsModule
{
    public static IServiceCollection AddBookingsModule(this IServiceCollection service, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ridesharing");

        service.AddDbContext<BookingsDbContext>(options => options.UseSqlServer(connectionString));
        service.AddScoped<IBookingsService, BookingsService>();

        return service;
    }
}
```
