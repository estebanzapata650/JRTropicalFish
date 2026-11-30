using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Cotizaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cotizaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    oportunidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    valida_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    lista_precios_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notas = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    enviada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    respondida_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    venta_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cotizaciones", x => x.id);
                    table.CheckConstraint("ck_cotizaciones_estado", "estado IN ('borrador', 'enviada', 'aprobada', 'rechazada', 'reemplazada')");
                    table.CheckConstraint("ck_cotizaciones_moneda", "moneda IN ('USD', 'COP')");
                    table.CheckConstraint("ck_cotizaciones_version", "version >= 1");
                    table.ForeignKey(
                        name: "fk_cotizaciones_listas_precios_lista_precios_id",
                        column: x => x.lista_precios_id,
                        principalTable: "listas_precios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cotizaciones_oportunidades_oportunidad_id",
                        column: x => x.oportunidad_id,
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cotizaciones_ventas_venta_id",
                        column: x => x.venta_id,
                        principalTable: "ventas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cotizaciones_lineas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cotizacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    precio = table.Column<decimal>(type: "numeric(14,4)", precision: 14, scale: 4, nullable: false),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cotizaciones_lineas", x => x.id);
                    table.CheckConstraint("ck_cotizaciones_lineas_valores", "cantidad > 0 AND precio >= 0");
                    table.ForeignKey(
                        name: "fk_cotizaciones_lineas_cotizaciones_cotizacion_id",
                        column: x => x.cotizacion_id,
                        principalTable: "cotizaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cotizaciones_lineas_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "productos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_codigo",
                table: "cotizaciones",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_lista_precios_id",
                table: "cotizaciones",
                column: "lista_precios_id");

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_oportunidad_id_version",
                table: "cotizaciones",
                columns: new[] { "oportunidad_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_venta_id",
                table: "cotizaciones",
                column: "venta_id");

            migrationBuilder.CreateIndex(
                name: "ux_cotizaciones_aprobada",
                table: "cotizaciones",
                column: "oportunidad_id",
                unique: true,
                filter: "estado = 'aprobada'");

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_lineas_cotizacion_id_producto_id",
                table: "cotizaciones_lineas",
                columns: new[] { "cotizacion_id", "producto_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cotizaciones_lineas_producto_id",
                table: "cotizaciones_lineas",
                column: "producto_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cotizaciones_lineas");

            migrationBuilder.DropTable(
                name: "cotizaciones");
        }
    }
}
