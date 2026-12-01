var builder = DistributedApplication.CreateBuilder(args);

// PostgreSQL with PostGIS extension for storing spatial route data.
var postgres = builder.AddPostgres("postgres")
    .WithImage("postgis/postgis", "17-3.5");

var ridesharingDb = postgres.AddDatabase("ridesharingdb");

// OSRM routing engine backed by the pre-built Podlasie MLD road graph.
var osrmDataPath = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "data", "osrm"));

var osrm = builder.AddContainer("osrm", "ghcr.io/project-osrm/osrm-backend")
    .WithBindMount(osrmDataPath, "/data", isReadOnly: true)
    .WithHttpEndpoint(targetPort: 5000, name: "http")
    .WithArgs("osrm-routed", "--algorithm", "mld", "/data/podlaskie-261128.osrm");

// Meilisearch instance seeded once from seed.dump into a persistent volume.
var meilisearchDataPath = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "data", "meilisearch"));
var masterKey = builder.AddParameter("meilisearch-master-key", secret: true);

var meilisearch = builder.AddMeilisearch("meilisearch", masterKey: masterKey, port: 7700)
    .WithImageTag("v1.54.0")
    .WithBindMount(meilisearchDataPath, "/dumps", isReadOnly: true)
    .WithEnvironment("MEILI_IMPORT_DUMP", "/dumps/seed.dump")
    .WithEnvironment("MEILI_IGNORE_DUMP_IF_DB_EXISTS", "true")
    .WithDataVolume();

// Main API project wired to Postgres, Meilisearch, and OSRM.
builder.AddProject<Projects.Ridesharing_Monolith>("RidesharingMonolith")
    .WithReference(ridesharingDb)
    .WaitFor(ridesharingDb)
    .WithReference(meilisearch)
    .WaitFor(meilisearch)
    .WithEnvironment("Osrm__BaseUrl", osrm.GetEndpoint("http"))
    .WaitFor(osrm);

builder.Build().Run();
