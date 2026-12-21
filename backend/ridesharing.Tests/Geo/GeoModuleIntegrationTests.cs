using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ridesharing.Monolith.Geo.Api;
using Ridesharing.Monolith.Geo.Infrastructure.Postgres;
using Ridesharing.Monolith.Geo.Service;
using Ridesharing.Monolith.Geo.Service.Dto.Request;
using Ridesharing.Monolith.Geo.Service.Dto.Response;
using Ridesharing.Monolith.Geo.Service.Repositories;

namespace Ridesharing.Tests.Geo;

public sealed class GeoModuleIntegrationTests(GeoIntegrationTestFixture fixture)
    : IClassFixture<GeoIntegrationTestFixture>
{
    // Real Meilisearch document IDs from seed.dump (Bialystok, east -> west)
    private const string BialystokEastId = "addr_n1519295287"; // ul. Henryka Sienkiewicza 81/3, Białystok (53.140689, 23.172383)
    private const string BialystokEastLabel = "ul. Henryka Sienkiewicza 81/3, Białystok";
    private const string BialystokWestId = "addr_n277179479";  // ul. Wiatrakowa 5, Białystok (53.140486, 23.140615)
    private const string BialystokWestLabel = "ul. Wiatrakowa 5, Białystok";

    // Nearby passenger points along the same east -> west direction (within 1 km of route)
    private const string PassengerPickupNearEastId = "addr_n2279690410";   // ul. Henryka Sienkiewicza 81/9, Białystok (53.141128, 23.173425)
    private const string PassengerDropoffNearWestId = "addr_n277719303";   // ul. Narewska 11, Białystok (53.144738, 23.136244)

    // Choroszcz (~11 km west of Bialystok route: outside 1 km, inside 15 km)
    private const string FarChoroszczId = "place_n31577715";

    // Suwalki (~110 km north of Bialystok)
    private const string SuwalkiStartId = "addr_n935791805";
    private const string SuwalkiEndId = "addr_n935799639";

    [Fact]
    public async Task CalculateRouteAsync_ReturnsFullRouteFromOsrm_BetweenTwoPointsInPodlasie()
    {
        await using var scope = fixture.CreateScope();
        var geoService = scope.ServiceProvider.GetRequiredService<IGeoService>();

        var route = await geoService.CalculateRouteAsync(new CalculateRouteRequestDto(
            new GeoPointDto(53.140689, 23.172383),
            new GeoPointDto(53.140486, 23.140615)));

        Assert.True(route.RoutePoints.Count > 2, $"Expected detailed route polyline, got {route.RoutePoints.Count} points.");
        Assert.True(route.DistanceMeters > 1000, $"Expected route distance > 1000m, got {route.DistanceMeters}m.");
        Assert.True(route.DurationSeconds > 0, $"Expected route duration > 0s, got {route.DurationSeconds}s.");
    }

    [Fact]
    public async Task SaveRouteAsync_ResolvesLocationsAndPersistsAddressesAndRouteInPostGis()
    {
        await fixture.ResetDatabaseAsync();
        await using var scope = fixture.CreateScope();
        var geoApi = scope.ServiceProvider.GetRequiredService<GeoApi>();
        var dbContext = scope.ServiceProvider.GetRequiredService<GeoDbContext>();

        var savedRouteId = await geoApi.SaveRouteAsync(BialystokEastId, BialystokWestId);

        Assert.NotEqual(Guid.Empty, savedRouteId);

        var entityInDb = await dbContext.GeoRoutes
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == savedRouteId);

        Assert.NotNull(entityInDb);
        Assert.Equal(BialystokEastLabel, entityInDb.StartAddress);
        Assert.Equal(BialystokWestLabel, entityInDb.EndAddress);
        Assert.Equal(53.140689, entityInDb.StartPoint.Y, precision: 5);
        Assert.Equal(23.172383, entityInDb.StartPoint.X, precision: 5);
        Assert.Equal(53.140486, entityInDb.EndPoint.Y, precision: 5);
        Assert.Equal(23.140615, entityInDb.EndPoint.X, precision: 5);
        Assert.True(entityInDb.Route.NumPoints > 2);
        Assert.True(entityInDb.DistanceMeters > 1000);
        Assert.True(entityInDb.DurationSeconds > 0);
    }

    [Fact]
    public async Task FindRoutesNearbyAsync_FiltersByRadiusAndMatchingDirection()
    {
        await fixture.ResetDatabaseAsync();
        await using var scope = fixture.CreateScope();
        var geoApi = scope.ServiceProvider.GetRequiredService<GeoApi>();

        var forwardRouteId = await geoApi.SaveRouteAsync(BialystokEastId, BialystokWestId);
        var reverseRouteId = await geoApi.SaveRouteAsync(BialystokWestId, BialystokEastId);
        var suwalkiRouteId = await geoApi.SaveRouteAsync(SuwalkiStartId, SuwalkiEndId);

        // Passenger going East -> West within 1 km: should match ONLY forward route
        var forwardMatches = await geoApi.FindRoutesNearbyAsync(
            PassengerPickupNearEastId,
            PassengerDropoffNearWestId,
            radiusKilometers: 1);

        Assert.Single(forwardMatches);
        Assert.Equal(forwardRouteId, forwardMatches[0]);
        Assert.DoesNotContain(reverseRouteId, forwardMatches);
        Assert.DoesNotContain(suwalkiRouteId, forwardMatches);

        // Passenger going in reverse (West -> East) within 1 km: should match ONLY reverse route
        var reverseMatches = await geoApi.FindRoutesNearbyAsync(
            PassengerDropoffNearWestId,
            PassengerPickupNearEastId,
            radiusKilometers: 1);

        Assert.Single(reverseMatches);
        Assert.Equal(reverseRouteId, reverseMatches[0]);

        // Endpoint ~11 km away (Choroszcz): no match within 1 km, matches within 15 km
        var farMatchesWithin1Km = await geoApi.FindRoutesNearbyAsync(
            PassengerPickupNearEastId,
            FarChoroszczId,
            radiusKilometers: 1);
        Assert.Empty(farMatchesWithin1Km);

        var farMatchesWithin15Km = await geoApi.FindRoutesNearbyAsync(
            PassengerPickupNearEastId,
            FarChoroszczId,
            radiusKilometers: 15);
        Assert.Contains(forwardRouteId, farMatchesWithin15Km);
    }

    [Fact]
    public async Task FindNearbyRoutesAsync_ReturnsExpectedStartAndEndRoutePositions()
    {
        await fixture.ResetDatabaseAsync();
        await using var scope = fixture.CreateScope();
        var geoApi = scope.ServiceProvider.GetRequiredService<GeoApi>();
        var geoService = scope.ServiceProvider.GetRequiredService<IGeoService>();

        var routeId = await geoApi.SaveRouteAsync(BialystokEastId, BialystokWestId);

        var response = await geoService.FindNearbyRoutesAsync(new FindNearbyRoutesRequestDto(
            new GeoPointDto(53.141128, 23.173425),
            new GeoPointDto(53.144738, 23.136244),
            RadiusKilometers: 1));

        var matched = Assert.Single(response.Routes, r => r.Id == routeId);
        Assert.Equal(BialystokEastLabel, matched.StartAddress);
        Assert.Equal(BialystokWestLabel, matched.EndAddress);
        Assert.InRange(matched.StartRoutePosition, 0.0, 0.5);
        Assert.InRange(matched.EndRoutePosition, 0.5, 1.0);
        Assert.True(matched.StartRoutePosition < matched.EndRoutePosition);
    }

    [Fact]
    public async Task LocationRepository_FindByIdAsync_ReturnsLocationDocumentOrNull()
    {
        await using var scope = fixture.CreateScope();
        var locationRepository = scope.ServiceProvider.GetRequiredService<ILocationRepository>();

        var found = await locationRepository.FindByIdAsync(BialystokWestId);

        Assert.NotNull(found);
        Assert.Equal(BialystokWestId, found.Id);
        Assert.Equal("address", found.Type);
        Assert.Equal(BialystokWestLabel, found.Label);
        Assert.Equal(53.140486, found.Geo.Lat, precision: 5);
        Assert.Equal(23.140615, found.Geo.Lng, precision: 5);

        var missing = await locationRepository.FindByIdAsync("nonexistent_document_id");
        Assert.Null(missing);
    }

    [Fact]
    public async Task LocationRepository_FindByLabelAsync_SearchesLabelAndFiltersByType()
    {
        await using var scope = fixture.CreateScope();
        var locationRepository = scope.ServiceProvider.GetRequiredService<ILocationRepository>();

        var addressMatches = await locationRepository.FindByLabelAsync("Wiatrakowa 5", type: "address");

        Assert.NotEmpty(addressMatches);
        Assert.True(addressMatches.Count <= 5);
        Assert.All(addressMatches, item => Assert.Equal("address", item.Type));
        Assert.Contains(addressMatches, item => item.Id == BialystokWestId);

        var placeMatches = await locationRepository.FindByLabelAsync("Białystok", type: "place");

        Assert.NotEmpty(placeMatches);
        Assert.True(placeMatches.Count <= 5);
        Assert.All(placeMatches, item => Assert.Equal("place", item.Type));

        var wrongTypeMatches = await locationRepository.FindByLabelAsync("Wiatrakowa 5", type: "place");
        Assert.DoesNotContain(wrongTypeMatches, item => item.Id == BialystokWestId);
    }

    [Fact]
    public async Task SearchPlacesEndpoint_ReturnsIdAndLabelForPlaces()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/api/geo/places?label=Bia%C5%82ystok");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SearchLocationsResponseDto>();
        Assert.NotNull(payload);
        Assert.NotEmpty(payload.Items);
        Assert.All(payload.Items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Label));
            Assert.StartsWith("place_", item.Id);
        });
    }

    [Fact]
    public async Task SearchAddressesEndpoint_ReturnsIdAndLabelForAddresses()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/api/geo/addresses?label=Wiatrakowa%205");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<SearchLocationsResponseDto>();
        Assert.NotNull(payload);
        Assert.Contains(payload.Items, item =>
            item.Id == BialystokWestId && item.Label == BialystokWestLabel);
    }

    [Fact]
    public async Task GetRouteByIdEndpoint_ReturnsFullRouteDetails_OrNotFound()
    {
        await fixture.ResetDatabaseAsync();
        await using var scope = fixture.CreateScope();
        var geoApi = scope.ServiceProvider.GetRequiredService<GeoApi>();
        var savedRouteId = await geoApi.SaveRouteAsync(BialystokEastId, BialystokWestId);

        using var client = fixture.CreateClient();

        var response = await client.GetAsync($"/api/geo/routes/{savedRouteId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var route = await response.Content.ReadFromJsonAsync<RouteDetailsResponseDto>();
        Assert.NotNull(route);
        Assert.Equal(savedRouteId, route.Id);
        Assert.Equal(BialystokEastLabel, route.StartAddress);
        Assert.Equal(BialystokWestLabel, route.EndAddress);
        Assert.Equal(53.140689, route.StartPoint.Latitude, precision: 5);
        Assert.Equal(23.172383, route.StartPoint.Longitude, precision: 5);
        Assert.Equal(53.140486, route.EndPoint.Latitude, precision: 5);
        Assert.Equal(23.140615, route.EndPoint.Longitude, precision: 5);
        Assert.True(route.RoutePoints.Count > 2);
        Assert.True(route.DistanceMeters > 1000);
        Assert.True(route.DurationSeconds > 0);

        var missingResponse = await client.GetAsync($"/api/geo/routes/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    [Fact]
    public async Task GetRouteAsync_ReturnsSavedRouteWithAddresses_AndNullForUnknownId()
    {
        await fixture.ResetDatabaseAsync();
        await using var scope = fixture.CreateScope();
        var geoApi = scope.ServiceProvider.GetRequiredService<GeoApi>();

        var savedRouteId = await geoApi.SaveRouteAsync(BialystokEastId, BialystokWestId);

        var route = await geoApi.GetRouteAsync(savedRouteId);

        Assert.NotNull(route);
        Assert.Equal(savedRouteId, route.Id);
        Assert.Equal(BialystokEastLabel, route.StartAddress);
        Assert.Equal(BialystokWestLabel, route.EndAddress);
        Assert.Equal(53.140689, route.StartPoint.Latitude, precision: 5);
        Assert.Equal(23.140615, route.EndPoint.Longitude, precision: 5);
        Assert.True(route.RoutePoints.Count > 2);
        Assert.True(route.DistanceMeters > 1000);

        Assert.Null(await geoApi.GetRouteAsync(Guid.NewGuid()));
    }
}
