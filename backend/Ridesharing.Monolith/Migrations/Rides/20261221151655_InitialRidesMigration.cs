using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ridesharing.Monolith.Migrations.Rides
{
    /// <inheritdoc />
    public partial class InitialRidesMigration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "rides");

            migrationBuilder.CreateTable(
                name: "rides",
                schema: "rides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    driver_id = table.Column<Guid>(type: "uuid", nullable: false),
                    geo_route_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_location_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    destination_location_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    start_label = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    destination_label = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    departure_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    total_seats = table.Column<int>(type: "integer", nullable: false),
                    available_seats = table.Column<int>(type: "integer", nullable: false),
                    price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rides", x => x.id);
                    table.CheckConstraint("ck_rides_available_seats", "available_seats >= 0 AND available_seats <= total_seats");
                    table.CheckConstraint("ck_rides_price", "price >= 0");
                    table.CheckConstraint("ck_rides_total_seats", "total_seats >= 1");
                });

            migrationBuilder.CreateTable(
                name: "bookings",
                schema: "rides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ride_id = table.Column<Guid>(type: "uuid", nullable: false),
                    passenger_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seats = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookings", x => x.id);
                    table.CheckConstraint("ck_bookings_seats", "seats >= 1");
                    table.ForeignKey(
                        name: "FK_bookings_rides_ride_id",
                        column: x => x.ride_id,
                        principalSchema: "rides",
                        principalTable: "rides",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_passenger_id",
                schema: "rides",
                table: "bookings",
                column: "passenger_id");

            migrationBuilder.CreateIndex(
                name: "ux_bookings_open_per_passenger",
                schema: "rides",
                table: "bookings",
                columns: new[] { "ride_id", "passenger_id" },
                unique: true,
                filter: "status IN ('Pending', 'Accepted')");

            migrationBuilder.CreateIndex(
                name: "IX_rides_driver_id",
                schema: "rides",
                table: "rides",
                column: "driver_id");

            migrationBuilder.CreateIndex(
                name: "IX_rides_geo_route_id",
                schema: "rides",
                table: "rides",
                column: "geo_route_id");

            migrationBuilder.CreateIndex(
                name: "IX_rides_status_departure_at_utc",
                schema: "rides",
                table: "rides",
                columns: new[] { "status", "departure_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bookings",
                schema: "rides");

            migrationBuilder.DropTable(
                name: "rides",
                schema: "rides");
        }
    }
}
