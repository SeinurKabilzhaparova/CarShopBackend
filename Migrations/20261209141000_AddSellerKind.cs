using CarShopFinal.Persistance.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShopFinal.Migrations;

[DbContext(typeof(CarDbContext))]
[Migration("20261209141000_AddSellerKind")]
public class AddSellerKind : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Existing seller profiles keep working as private sellers until explicitly classified.
        migrationBuilder.AddColumn<int>(
            name: "Kind", table: "Sellers", type: "integer", nullable: false, defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Kind", table: "Sellers");
    }
}
