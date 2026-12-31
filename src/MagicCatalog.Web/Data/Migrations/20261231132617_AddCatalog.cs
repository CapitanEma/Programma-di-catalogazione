using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MagicCatalog.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cards",
                columns: table => new
                {
                    OracleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    ItalianName = table.Column<string>(type: "text", nullable: true),
                    JapaneseName = table.Column<string>(type: "text", nullable: true),
                    TypeLine = table.Column<string>(type: "text", nullable: false),
                    SearchNames = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cards", x => x.OracleId);
                });

            migrationBuilder.CreateTable(
                name: "CatalogUpdates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FileDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Outcome = table.Column<string>(type: "text", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: true),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Added = table.Column<int>(type: "integer", nullable: false),
                    Changed = table.Column<int>(type: "integer", nullable: false),
                    Removed = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogUpdates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Printings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OracleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    PrintedName = table.Column<string>(type: "text", nullable: true),
                    SetCode = table.Column<string>(type: "text", nullable: false),
                    SetName = table.Column<string>(type: "text", nullable: false),
                    CollectorNumber = table.Column<string>(type: "text", nullable: false),
                    Language = table.Column<string>(type: "text", nullable: false),
                    ReleasedAt = table.Column<DateOnly>(type: "date", nullable: true),
                    Rarity = table.Column<string>(type: "text", nullable: false),
                    Colors = table.Column<string>(type: "text", nullable: false),
                    TypeLine = table.Column<string>(type: "text", nullable: false),
                    Finishes = table.Column<string[]>(type: "text[]", nullable: false),
                    ImageStatus = table.Column<string>(type: "text", nullable: false),
                    SmallImages = table.Column<string[]>(type: "text[]", nullable: false),
                    NormalImages = table.Column<string[]>(type: "text[]", nullable: false),
                    PriceEur = table.Column<decimal>(type: "numeric", nullable: true),
                    PriceEurFoil = table.Column<decimal>(type: "numeric", nullable: true),
                    PriceEurEtched = table.Column<decimal>(type: "numeric", nullable: true),
                    PricesDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RemovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Printings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Printings_OracleId",
                table: "Printings",
                column: "OracleId");

            migrationBuilder.CreateIndex(
                name: "IX_Printings_SetCode_CollectorNumber",
                table: "Printings",
                columns: new[] { "SetCode", "CollectorNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cards");

            migrationBuilder.DropTable(
                name: "CatalogUpdates");

            migrationBuilder.DropTable(
                name: "Printings");
        }
    }
}
