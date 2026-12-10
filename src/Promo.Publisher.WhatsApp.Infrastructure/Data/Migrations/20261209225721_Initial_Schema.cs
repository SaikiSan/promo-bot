using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Promo.Publisher.WhatsApp.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial_Schema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "publisher");

            migrationBuilder.CreateTable(
                name: "candidates",
                schema: "publisher",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    store = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    promotion_id = table.Column<long>(type: "bigint", nullable: false),
                    product_external_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    message = table.Column<string>(type: "text", nullable: false),
                    image_url = table.Column<string>(type: "text", nullable: true),
                    affiliate_link = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_candidates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "deliveries",
                schema: "publisher",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    candidate_id = table.Column<long>(type: "bigint", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'whatsapp'"),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    message_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deliveries", x => x.id);
                    table.ForeignKey(
                        name: "fk_deliveries_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "publisher",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_candidates_expires_at",
                schema: "publisher",
                table: "candidates",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_candidates_store_product_external_id",
                schema: "publisher",
                table: "candidates",
                columns: new[] { "store", "product_external_id" });

            migrationBuilder.CreateIndex(
                name: "ux_candidates_store_promotion_id",
                schema: "publisher",
                table: "candidates",
                columns: new[] { "store", "promotion_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_deliveries_candidate_id_sent_at",
                schema: "publisher",
                table: "deliveries",
                columns: new[] { "candidate_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "ix_deliveries_sent_at",
                schema: "publisher",
                table: "deliveries",
                column: "sent_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deliveries",
                schema: "publisher");

            migrationBuilder.DropTable(
                name: "candidates",
                schema: "publisher");
        }
    }
}
