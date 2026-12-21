using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Ridesharing.Monolith.Geo;
using Ridesharing.Monolith.Notifications;
using Ridesharing.Monolith.Rides;
using Ridesharing.Monolith.Shared.Messaging;
using Ridesharing.Monolith.Users;

var builder = WebApplication.CreateBuilder(args);

builder.AddMeilisearchClient("meilisearch");
builder.AddRabbitMQClient("rabbitmq");

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddMessagingModule(builder.Configuration);
builder.Services.AddGeoModule(builder.Configuration);
builder.Services.AddUsersModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddRidesModule(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContextTypes = Assembly.GetExecutingAssembly()
        .GetTypes()
        .Where(t =>
            !t.IsAbstract &&
            typeof(Migration).IsAssignableFrom(t))
        .Select(t =>
            t.GetCustomAttribute<DbContextAttribute>()?.ContextType)
        .Where(t => t is not null)
        .Distinct();

    foreach (var dbContextType in dbContextTypes)
    {
        if (scope.ServiceProvider.GetService(dbContextType!)
            is DbContext dbContext)
        {
            await dbContext.Database.MigrateAsync();
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Ridesharing API v1");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;