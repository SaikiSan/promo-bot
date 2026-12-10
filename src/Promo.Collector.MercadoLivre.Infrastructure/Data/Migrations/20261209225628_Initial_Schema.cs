using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Promo.Collectors.Core.Domain.Promotions;

#nullable disable

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial_Schema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ml");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:ml.discount_type", "buy_more_save_more,cash_payment,cashback,coupon,deal_of_the_day,first_purchase,flash_sale,pix,price_reduced,seasonal_event");

            migrationBuilder.CreateTable(
                name: "products",
                schema: "ml",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    external_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    image_url = table.Column<string>(type: "text", nullable: true),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_products", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "price_history",
                schema: "ml",
                columns: table => new
                {
                    product_id = table.Column<long>(type: "bigint", nullable: false),
                    collected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    pix_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    original_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_history", x => new { x.product_id, x.collected_at });
                    table.ForeignKey(
                        name: "fk_price_history_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "ml",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "promotions",
                schema: "ml",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_id = table.Column<long>(type: "bigint", nullable: false),
                    original_value = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    final_value = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    pix_value = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    discount_pct = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, computedColumnSql: "ROUND(100 * (1 - final_value / original_value), 2)", stored: true),
                    discount_types = table.Column<List<DiscountType>>(type: "ml.discount_type[]", nullable: false),
                    coupon_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    event_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    interest_free_installments = table.Column<short>(type: "smallint", nullable: true),
                    affiliate_link = table.Column<string>(type: "text", nullable: true),
                    message = table.Column<string>(type: "text", nullable: false),
                    score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'awaiting_link'"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promotions", x => x.id);
                    table.CheckConstraint("ck_promotions_original_value_positive", "original_value > 0");
                    table.ForeignKey(
                        name: "fk_promotions_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "ml",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_price_history_product_id_collected_at_desc",
                schema: "ml",
                table: "price_history",
                columns: new[] { "product_id", "collected_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_products_external_id",
                schema: "ml",
                table: "products",
                column: "external_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_promotions_product_id_created_at_desc",
                schema: "ml",
                table: "promotions",
                columns: new[] { "product_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_promotions_status",
                schema: "ml",
                table: "promotions",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "price_history",
                schema: "ml");

            migrationBuilder.DropTable(
                name: "promotions",
                schema: "ml");

            migrationBuilder.DropTable(
                name: "products",
                schema: "ml");
        }
    }
}
