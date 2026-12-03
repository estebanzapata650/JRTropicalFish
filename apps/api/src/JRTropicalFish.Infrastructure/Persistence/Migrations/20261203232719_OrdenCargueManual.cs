using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrdenCargueManual : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "embarque_cargue",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    embarque_id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    caja = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    cajas = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    empaque = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    cantidad_bolsa = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    acuarios = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    actualizado_por = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_embarque_cargue", x => x.id);
                    table.CheckConstraint("ck_embarque_cargue_cajas", "cajas IS NULL OR (cajas >= 0 AND cajas <= 100)");
                    table.ForeignKey(
                        name: "fk_embarque_cargue_embarques_embarque_id",
                        column: x => x.embarque_id,
                        principalTable: "embarques",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_embarque_cargue_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "productos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_embarque_cargue_embarque_id_producto_id",
                table: "embarque_cargue",
                columns: new[] { "embarque_id", "producto_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_embarque_cargue_producto_id",
                table: "embarque_cargue",
                column: "producto_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "embarque_cargue");
        }
    }
}
