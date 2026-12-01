using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ridesharing.Monolith.Migrations.Geo
{
    /// <inheritdoc />
    public partial class AddRouteAddresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "end_address",
                schema: "geo",
                table: "geo_routes",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "start_address",
                schema: "geo",
                table: "geo_routes",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "end_address",
                schema: "geo",
                table: "geo_routes");

            migrationBuilder.DropColumn(
                name: "start_address",
                schema: "geo",
                table: "geo_routes");
        }
    }
}
