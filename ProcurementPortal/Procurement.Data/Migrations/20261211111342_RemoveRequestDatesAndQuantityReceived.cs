using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRequestDatesAndQuantityReceived : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "ApprovalDate",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "RequestDate",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "QuantityReceived",
                table: "PurchaseOrderItems");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests",
                sql: "([ApproverId] IS NULL AND [Status] IN (N'Pending', N'Cancelled')) OR ([ApproverId] IS NOT NULL AND [Status] <> N'Pending')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovalDate",
                table: "PurchaseRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RequestDate",
                table: "PurchaseRequests",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "QuantityReceived",
                table: "PurchaseOrderItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests",
                sql: "([ApproverId] IS NULL AND [ApprovalDate] IS NULL AND [Status] IN (N'Pending', N'Cancelled')) OR ([ApproverId] IS NOT NULL AND [ApprovalDate] IS NOT NULL AND [Status] <> N'Pending')");
        }
    }
}
