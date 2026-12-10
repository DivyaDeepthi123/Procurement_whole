using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupplierPricesAndRequestItemSupplier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequestItems_ProductId",
                table: "PurchaseRequestItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductSuppliers_ProductId",
                table: "ProductSuppliers");

            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "Products");

            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "PurchaseRequestItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ProductSuppliers_ProductId_SupplierId",
                table: "ProductSuppliers",
                columns: new[] { "ProductId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestItems_ProductId_SupplierId",
                table: "PurchaseRequestItems",
                columns: new[] { "ProductId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestItems_SupplierId",
                table: "PurchaseRequestItems",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSuppliers_ProductId_Preferred",
                table: "ProductSuppliers",
                column: "ProductId",
                unique: true,
                filter: "[IsPreferred] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequestItems_ProductSuppliers_ProductId_SupplierId",
                table: "PurchaseRequestItems",
                columns: new[] { "ProductId", "SupplierId" },
                principalTable: "ProductSuppliers",
                principalColumns: new[] { "ProductId", "SupplierId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequestItems_Suppliers_SupplierId",
                table: "PurchaseRequestItems",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "SupplierId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequestItems_ProductSuppliers_ProductId_SupplierId",
                table: "PurchaseRequestItems");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequestItems_Suppliers_SupplierId",
                table: "PurchaseRequestItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequestItems_ProductId_SupplierId",
                table: "PurchaseRequestItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequestItems_SupplierId",
                table: "PurchaseRequestItems");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ProductSuppliers_ProductId_SupplierId",
                table: "ProductSuppliers");

            migrationBuilder.DropIndex(
                name: "IX_ProductSuppliers_ProductId_Preferred",
                table: "ProductSuppliers");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "PurchaseRequestItems");

            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "Products",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequestItems_ProductId",
                table: "PurchaseRequestItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSuppliers_ProductId",
                table: "ProductSuppliers",
                column: "ProductId");
        }
    }
}
