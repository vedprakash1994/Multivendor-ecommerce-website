using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Marketplace.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214072107_AddCategories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CategoryId",
            table: "Products",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("c0000000-0000-0000-0000-000000000008"));

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            table: "Products",
            type: "datetimeoffset",
            nullable: false,
            defaultValueSql: "SYSDATETIMEOFFSET()");

        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "Categories",
            columns: new[] { "Id", "Name", "Slug", "SortOrder" },
            values: new object[,]
            {
                { new Guid("c0000000-0000-0000-0000-000000000001"), "Coffee & Tea", "coffee-and-tea", 1 },
                { new Guid("c0000000-0000-0000-0000-000000000002"), "Ceramics", "ceramics", 2 },
                { new Guid("c0000000-0000-0000-0000-000000000003"), "Home & Living", "home-and-living", 3 },
                { new Guid("c0000000-0000-0000-0000-000000000004"), "Jewellery", "jewellery", 4 },
                { new Guid("c0000000-0000-0000-0000-000000000005"), "Clothing", "clothing", 5 },
                { new Guid("c0000000-0000-0000-0000-000000000006"), "Art & Prints", "art-and-prints", 6 },
                { new Guid("c0000000-0000-0000-0000-000000000007"), "Food & Pantry", "food-and-pantry", 7 },
                { new Guid("c0000000-0000-0000-0000-000000000008"), "Other", "other", 99 }
            });

        migrationBuilder.UpdateData(
            table: "Products",
            keyColumn: "Id",
            keyValue: new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
            columns: new[] { "CategoryId", "CreatedAt" },
            values: new object[] { new Guid("c0000000-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

        migrationBuilder.UpdateData(
            table: "Products",
            keyColumn: "Id",
            keyValue: new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"),
            columns: new[] { "CategoryId", "CreatedAt" },
            values: new object[] { new Guid("c0000000-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

        migrationBuilder.CreateIndex(
            name: "IX_Products_CategoryId",
            table: "Products",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Products_IsActive_CategoryId",
            table: "Products",
            columns: new[] { "IsActive", "CategoryId" });

        migrationBuilder.CreateIndex(
            name: "IX_Products_IsActive_Price",
            table: "Products",
            columns: new[] { "IsActive", "Price" });

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Name",
            table: "Categories",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Slug",
            table: "Categories",
            column: "Slug",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Products_Categories_CategoryId",
            table: "Products",
            column: "CategoryId",
            principalTable: "Categories",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Products_Categories_CategoryId",
            table: "Products");

        migrationBuilder.DropTable(
            name: "Categories");

        migrationBuilder.DropIndex(
            name: "IX_Products_CategoryId",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Products_IsActive_CategoryId",
            table: "Products");

        migrationBuilder.DropIndex(
            name: "IX_Products_IsActive_Price",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "CategoryId",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Products");
    }
}
