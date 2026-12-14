using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214065915_AddSellers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Sellers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ShopName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                AppliedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ReviewedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sellers", x => x.Id);
                table.ForeignKey(
                    name: "FK_Sellers_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Sellers_ShopName",
            table: "Sellers",
            column: "ShopName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Sellers_Status",
            table: "Sellers",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Sellers_UserId",
            table: "Sellers",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Sellers");
    }
}
