using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Ridesharing.Monolith.Geo;

var builder = WebApplication.CreateBuilder(args);

// Register Aspire client integrations, MVC controllers, OpenAPI, and application modules.
builder.AddMeilisearchClient("meilisearch");
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddGeoModule(builder.Configuration);

var app = builder.Build();

// Apply all pending EF Core migrations for every module DbContext discovered from the Migrations folder.
using (var scope = app.Services.CreateScope())
{
    var dbContextTypes = Assembly.GetExecutingAssembly()
        .GetTypes()
        .Where(t => !t.IsAbstract && typeof(Migration).IsAssignableFrom(t))
        .Select(t => t.GetCustomAttribute<DbContextAttribute>()?.ContextType)
        .Where(t => t is not null)
        .Distinct();

    foreach (var dbContextType in dbContextTypes)
    {
        if (scope.ServiceProvider.GetService(dbContextType!) is DbContext dbContext)
        {
            await dbContext.Database.MigrateAsync();
        }
    }
}

if (app.Environment.IsDevelopment())
{
    // Expose OpenAPI JSON at /openapi/v1.json and Swagger UI at /swagger.
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Ridesharing API v1");
    });
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

public partial class Program;
