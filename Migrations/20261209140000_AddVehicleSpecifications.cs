using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShopFinal.Migrations;

public partial class AddVehicleSpecifications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Mileage", table: "Cars", type: "integer", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "FuelType", table: "Cars", type: "character varying(40)", maxLength: 40, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "Transmission", table: "Cars", type: "character varying(40)", maxLength: 40, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Mileage", table: "Cars");
        migrationBuilder.DropColumn(name: "FuelType", table: "Cars");
        migrationBuilder.DropColumn(name: "Transmission", table: "Cars");
    }
}
