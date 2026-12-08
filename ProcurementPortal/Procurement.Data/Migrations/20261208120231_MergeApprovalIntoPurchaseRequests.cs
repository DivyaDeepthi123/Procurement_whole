using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    public partial class MergeApprovalIntoPurchaseRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalHistory");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Categories");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalComments",
                table: "PurchaseRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovalDate",
                table: "PurchaseRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ApproverId",
                table: "PurchaseRequests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_ApproverId",
                table: "PurchaseRequests",
                column: "ApproverId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests",
                sql: "([ApproverId] IS NULL AND [ApprovalDate] IS NULL AND [Status] IN (N'Pending', N'Cancelled')) OR ([ApproverId] IS NOT NULL AND [ApprovalDate] IS NOT NULL AND [Status] <> N'Pending')");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequests_Users_ApproverId",
                table: "PurchaseRequests",
                column: "ApproverId",
                principalTable: "Users",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequests_Users_ApproverId",
                table: "PurchaseRequests");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_ApproverId",
                table: "PurchaseRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PurchaseRequests_Approval",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "ApprovalComments",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "ApprovalDate",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "ApproverId",
                table: "PurchaseRequests");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "ApprovalHistory",
                columns: table => new
                {
                    ApprovalId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApproverId = table.Column<int>(type: "int", nullable: false),
                    RequestId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ActionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalHistory", x => x.ApprovalId);
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_PurchaseRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "PurchaseRequests",
                        principalColumn: "RequestId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_Users_ApproverId",
                        column: x => x.ApproverId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_ApproverId",
                table: "ApprovalHistory",
                column: "ApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_RequestId",
                table: "ApprovalHistory",
                column: "RequestId");
        }
    }
}
