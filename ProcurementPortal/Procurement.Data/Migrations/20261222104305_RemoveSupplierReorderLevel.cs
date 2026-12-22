using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Procurement.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSupplierReorderLevel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductSuppliers_ReorderLevel",
                table: "ProductSuppliers");

            migrationBuilder.DropColumn(
                name: "ReorderLevel",
                table: "ProductSuppliers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReorderLevel",
                table: "ProductSuppliers",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductSuppliers_ReorderLevel",
                table: "ProductSuppliers",
                sql: "[ReorderLevel] >= 0");
        }
    }
}
