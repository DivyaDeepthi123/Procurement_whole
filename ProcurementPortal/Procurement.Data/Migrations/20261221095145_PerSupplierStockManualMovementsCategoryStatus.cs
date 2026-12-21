using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    public partial class PerSupplierStockManualMovementsCategoryStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions");

            migrationBuilder.AddColumn<int>(
                name: "QuantityInStock",
                table: "ProductSuppliers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ReorderLevel",
                table: "ProductSuppliers",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "ProductSupplierId",
                table: "InventoryTransactions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Existing data: every offer starts with its product's reorder level, and the stock a product
            // already has is given to one of its offers (the preferred one, else the first active one, else the
            // first one), so Products.AvailableQuantity stays the sum of its offers' QuantityInStock.
            migrationBuilder.Sql(@"
UPDATE ps SET ps.ReorderLevel = p.ReorderLevel
FROM ProductSuppliers ps JOIN Products p ON p.ProductId = ps.ProductId;

WITH ranked AS (
    SELECT ps.ProductSupplierId, p.AvailableQuantity,
           ROW_NUMBER() OVER (PARTITION BY ps.ProductId
                              ORDER BY ps.IsPreferred DESC, ps.IsActive DESC, ps.ProductSupplierId) AS rn
    FROM ProductSuppliers ps JOIN Products p ON p.ProductId = ps.ProductId
)
UPDATE ps SET ps.QuantityInStock = r.AvailableQuantity
FROM ProductSuppliers ps JOIN ranked r ON r.ProductSupplierId = ps.ProductSupplierId
WHERE r.rn = 1;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductSuppliers_QuantityInStock",
                table: "ProductSuppliers",
                sql: "[QuantityInStock] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductSuppliers_ReorderLevel",
                table: "ProductSuppliers",
                sql: "[ReorderLevel] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_ProductSupplierId",
                table: "InventoryTransactions",
                column: "ProductSupplierId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions",
                sql: "(([TransactionType] = N'StockIn' AND [PurchaseRequestId] IS NULL) OR ([TransactionType] = N'StockOut' AND [PurchaseOrderId] IS NULL)) AND ([PurchaseOrderId] IS NOT NULL OR [PurchaseRequestId] IS NOT NULL OR [Remarks] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransactions_ProductSuppliers_ProductSupplierId",
                table: "InventoryTransactions",
                column: "ProductSupplierId",
                principalTable: "ProductSuppliers",
                principalColumn: "ProductSupplierId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransactions_ProductSuppliers_ProductSupplierId",
                table: "InventoryTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductSuppliers_QuantityInStock",
                table: "ProductSuppliers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductSuppliers_ReorderLevel",
                table: "ProductSuppliers");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_ProductSupplierId",
                table: "InventoryTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "QuantityInStock",
                table: "ProductSuppliers");

            migrationBuilder.DropColumn(
                name: "ReorderLevel",
                table: "ProductSuppliers");

            migrationBuilder.DropColumn(
                name: "ProductSupplierId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Categories");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions",
                sql: "([TransactionType] = N'StockIn' AND [PurchaseOrderId] IS NOT NULL AND [PurchaseRequestId] IS NULL) OR ([TransactionType] = N'StockOut' AND [PurchaseRequestId] IS NOT NULL AND [PurchaseOrderId] IS NULL)");
        }
    }
}
