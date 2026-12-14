using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Marketplace.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214070811_AddSellerProducts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "Products",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<byte[]>(
            name: "RowVersion",
            table: "Products",
            type: "rowversion",
            rowVersion: true,
            nullable: false,
            defaultValue: new byte[0]);

        migrationBuilder.UpdateData(
            table: "Products",
            keyColumn: "Id",
            keyValue: new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
            column: "Description",
            value: "Medium roast, whole beans, 250 g.");

        migrationBuilder.UpdateData(
            table: "Products",
            keyColumn: "Id",
            keyValue: new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"),
            column: "Description",
            value: "Hand-thrown stoneware mug, 350 ml.");

        migrationBuilder.InsertData(
            table: "Users",
            columns: new[] { "Id", "Email", "PasswordHash", "Role" },
            values: new object[,]
            {
                { new Guid("33333333-3333-3333-3333-333333333333"), "demo-roastery@marketlane.local", "AA==", "Seller" },
                { new Guid("44444444-4444-4444-4444-444444444444"), "demo-clay@marketlane.local", "AA==", "Seller" }
            });

        migrationBuilder.InsertData(
            table: "Sellers",
            columns: new[] { "Id", "AppliedAt", "Description", "RejectionReason", "ReviewedAt", "ReviewedBy", "ShopName", "Status", "UserId" },
            values: new object[,]
            {
                { new Guid("11111111-1111-1111-1111-111111111111"), new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Small-batch coffee roasted every week.", null, new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Northside Roastery", "Approved", new Guid("33333333-3333-3333-3333-333333333333") },
                { new Guid("22222222-2222-2222-2222-222222222222"), new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Hand-thrown ceramics for everyday use.", null, new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Clay & Kiln Studio", "Approved", new Guid("44444444-4444-4444-4444-444444444444") }
            });

        migrationBuilder.AddForeignKey(
            name: "FK_Products_Sellers_SellerId",
            table: "Products",
            column: "SellerId",
            principalTable: "Sellers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Products_Sellers_SellerId",
            table: "Products");

        migrationBuilder.DeleteData(
            table: "Sellers",
            keyColumn: "Id",
            keyValue: new Guid("11111111-1111-1111-1111-111111111111"));

        migrationBuilder.DeleteData(
            table: "Sellers",
            keyColumn: "Id",
            keyValue: new Guid("22222222-2222-2222-2222-222222222222"));

        migrationBuilder.DeleteData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("33333333-3333-3333-3333-333333333333"));

        migrationBuilder.DeleteData(
            table: "Users",
            keyColumn: "Id",
            keyValue: new Guid("44444444-4444-4444-4444-444444444444"));

        migrationBuilder.DropColumn(
            name: "Description",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            table: "Products");
    }
}
