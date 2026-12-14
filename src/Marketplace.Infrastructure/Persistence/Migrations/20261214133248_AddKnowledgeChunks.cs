using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214133248_AddKnowledgeChunks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "KnowledgeChunks",
            columns: table => new
            {
                Key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                SourceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                SourceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ContentHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Dimensions = table.Column<int>(type: "int", nullable: false),
                Vector = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnowledgeChunks", x => x.Key);
            });

        migrationBuilder.CreateIndex(
            name: "IX_KnowledgeChunks_Model_UpdatedAt",
            table: "KnowledgeChunks",
            columns: new[] { "Model", "UpdatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "KnowledgeChunks");
    }
}
