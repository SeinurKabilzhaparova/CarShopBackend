using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarShopFinal.Migrations
{
    /// <inheritdoc />
    public partial class AddCarSellerOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OwnerSellerId",
                table: "Cars",
                type: "uuid",
                nullable: true);

            // The one-to-one listing already records the seller for legacy published and draft cars.
            // Leave unlinked or orphaned cars unowned; never infer one user's ownership.
            migrationBuilder.Sql("""
                UPDATE "Cars" AS car
                SET "OwnerSellerId" = listing."SellerId"
                FROM "Listings" AS listing
                INNER JOIN "Sellers" AS seller ON seller."Id" = listing."SellerId"
                WHERE car."Id" = listing."CarId" AND car."OwnerSellerId" IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Cars_OwnerSellerId",
                table: "Cars",
                column: "OwnerSellerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Cars_Sellers_OwnerSellerId",
                table: "Cars",
                column: "OwnerSellerId",
                principalTable: "Sellers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cars_Sellers_OwnerSellerId",
                table: "Cars");

            migrationBuilder.DropIndex(
                name: "IX_Cars_OwnerSellerId",
                table: "Cars");

            migrationBuilder.DropColumn(
                name: "OwnerSellerId",
                table: "Cars");
        }
    }
}
