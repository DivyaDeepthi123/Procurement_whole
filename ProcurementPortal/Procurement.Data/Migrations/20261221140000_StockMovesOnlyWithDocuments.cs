using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    // Manual stock in / stock out was removed: stock only moves when a purchase order is received (Fulfilled)
    // or a purchase request is approved. Every movement must point at that document again.
    public partial class StockMovesOnlyWithDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions",
                sql: "([TransactionType] = N'StockIn' AND [PurchaseOrderId] IS NOT NULL AND [PurchaseRequestId] IS NULL) OR ([TransactionType] = N'StockOut' AND [PurchaseRequestId] IS NOT NULL AND [PurchaseOrderId] IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryTransactions_Reference",
                table: "InventoryTransactions",
                sql: "(([TransactionType] = N'StockIn' AND [PurchaseRequestId] IS NULL) OR ([TransactionType] = N'StockOut' AND [PurchaseOrderId] IS NULL)) AND ([PurchaseOrderId] IS NOT NULL OR [PurchaseRequestId] IS NOT NULL OR [Remarks] IS NOT NULL)");
        }
    }
}
