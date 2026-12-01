using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Ridesharing.Monolith.Migrations.Geo
{
    /// <inheritdoc />
    public partial class InitialGeoMigration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "geo");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateTable(
                name: "geo_routes",
                schema: "geo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_point = table.Column<Point>(type: "geography(Point, 4326)", nullable: false),
                    end_point = table.Column<Point>(type: "geography(Point, 4326)", nullable: false),
                    route = table.Column<LineString>(type: "geography(LineString, 4326)", nullable: false),
                    distance_meters = table.Column<double>(type: "double precision", nullable: false),
                    duration_seconds = table.Column<double>(type: "double precision", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_geo_routes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_geo_routes_route",
                schema: "geo",
                table: "geo_routes",
                column: "route")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "geo_routes",
                schema: "geo");
        }
    }
}
