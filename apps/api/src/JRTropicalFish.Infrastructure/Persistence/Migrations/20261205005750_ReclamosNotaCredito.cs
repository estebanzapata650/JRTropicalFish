using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Ajustes de precio por reclamo del cliente en la nota crédito (talla, calidad, color…): maestro de motivos (se suma a
    /// la lista blanca de fn_maestro_tabla) con valores iniciales en español e inglés, y la tabla de reclamos por embarque.
    /// </summary>
    public partial class ReclamosNotaCredito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "motivos_reclamo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    eliminado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_motivos_reclamo", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "embarque_reclamos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    embarque_id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    peces = table.Column<int>(type: "integer", nullable: false),
                    precio_facturado = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    precio_nuevo = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    registrado_por = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_embarque_reclamos", x => x.id);
                    table.CheckConstraint("ck_embarque_reclamos_valores", "peces > 0 AND precio_nuevo >= 0 AND precio_nuevo < precio_facturado");
                    table.ForeignKey(
                        name: "fk_embarque_reclamos_embarques_embarque_id",
                        column: x => x.embarque_id,
                        principalTable: "embarques",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_embarque_reclamos_motivos_reclamo_motivo_id",
                        column: x => x.motivo_id,
                        principalTable: "motivos_reclamo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_embarque_reclamos_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "productos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_embarque_reclamos_embarque_id",
                table: "embarque_reclamos",
                column: "embarque_id");

            migrationBuilder.CreateIndex(
                name: "ix_embarque_reclamos_motivo_id",
                table: "embarque_reclamos",
                column: "motivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_embarque_reclamos_producto_id",
                table: "embarque_reclamos",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "ix_motivos_reclamo_codigo",
                table: "motivos_reclamo",
                column: "codigo",
                unique: true,
                filter: "eliminado_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_motivos_reclamo_nombre",
                table: "motivos_reclamo",
                column: "nombre",
                unique: true,
                filter: "eliminado_en IS NULL");

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_maestro_tabla(p_tabla text)
                RETURNS text
                LANGUAGE plpgsql IMMUTABLE AS $$
                BEGIN
                    IF p_tabla IS NULL OR p_tabla NOT IN ('tipos_identificacion', 'cargos', 'areas', 'tipos_contrato',
                                                          'grupos_producto', 'cuencas',
                                                          'aerolineas', 'agentes_carga', 'aeropuertos', 'causas_mortalidad',
                                                          'conceptos_costo', 'tipos_documento', 'motivos_reclamo') THEN
                        RAISE EXCEPTION 'Maestro no permitido: %', p_tabla;
                    END IF;
                    RETURN p_tabla;
                END;
                $$;

                INSERT INTO motivos_reclamo (id, codigo, nombre, activo, creado_en)
                SELECT gen_random_uuid(), v.codigo, v.nombre, true, now()
                FROM (VALUES
                    ('TALLA', 'Talla diferente / Different size'),
                    ('CALIDAD', 'Calidad o condición / Quality or condition'),
                    ('COLOR', 'Color diferente / Different color'),
                    ('ESPECIE', 'Especie diferente / Different species'),
                    ('OTRO', 'Otro / Other')
                ) AS v(codigo, nombre)
                WHERE NOT EXISTS (SELECT 1 FROM motivos_reclamo m WHERE m.codigo = v.codigo AND m.eliminado_en IS NULL);

                -- Reclamos del embarque con la especie y el motivo (aunque el motivo ya esté inactivo).
                CREATE FUNCTION fn_embarque_reclamos(p_embarque_id uuid)
                RETURNS TABLE (id uuid, producto_id uuid, producto_codigo text, nombre_cientifico text, nombre_comun text,
                               motivo_id uuid, motivo text, peces integer, precio_facturado numeric, precio_nuevo numeric,
                               nota text, registrado_por text, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT r.id, p.id, p.codigo::text, p.nombre_cientifico::text, p.nombre_comun::text, m.id, m.nombre::text,
                           r.peces, r.precio_facturado, r.precio_nuevo, r.nota::text, r.registrado_por::text, r.creado_en
                    FROM embarque_reclamos r
                    JOIN productos p ON p.id = r.producto_id
                    JOIN motivos_reclamo m ON m.id = r.motivo_id
                    WHERE r.embarque_id = p_embarque_id
                    ORDER BY p.codigo, r.creado_en;
                $$;

                CREATE PROCEDURE sp_embarque_reclamo_crear(p_id uuid, p_embarque_id uuid, p_producto_id uuid, p_motivo_id uuid,
                                                           p_peces integer, p_precio_facturado numeric, p_precio_nuevo numeric,
                                                           p_nota text, p_registrado_por text, p_fecha timestamptz)
                LANGUAGE sql AS $$
                    INSERT INTO embarque_reclamos (id, embarque_id, producto_id, motivo_id, peces, precio_facturado, precio_nuevo,
                                                   nota, registrado_por, creado_en)
                    VALUES (p_id, p_embarque_id, p_producto_id, p_motivo_id, p_peces, p_precio_facturado, p_precio_nuevo,
                            p_nota, p_registrado_por, p_fecha);
                $$;

                CREATE PROCEDURE sp_embarque_reclamo_eliminar(p_id uuid, p_embarque_id uuid)
                LANGUAGE sql AS $$
                    DELETE FROM embarque_reclamos WHERE id = p_id AND embarque_id = p_embarque_id;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_embarque_reclamo_eliminar(uuid, uuid);
                DROP PROCEDURE IF EXISTS sp_embarque_reclamo_crear(uuid, uuid, uuid, uuid, integer, numeric, numeric, text, text, timestamptz);
                DROP FUNCTION IF EXISTS fn_embarque_reclamos(uuid);

                CREATE OR REPLACE FUNCTION fn_maestro_tabla(p_tabla text)
                RETURNS text
                LANGUAGE plpgsql IMMUTABLE AS $$
                BEGIN
                    IF p_tabla IS NULL OR p_tabla NOT IN ('tipos_identificacion', 'cargos', 'areas', 'tipos_contrato',
                                                          'grupos_producto', 'cuencas',
                                                          'aerolineas', 'agentes_carga', 'aeropuertos', 'causas_mortalidad',
                                                          'conceptos_costo', 'tipos_documento') THEN
                        RAISE EXCEPTION 'Maestro no permitido: %', p_tabla;
                    END IF;
                    RETURN p_tabla;
                END;
                $$;
                """);

            migrationBuilder.DropTable(
                name: "embarque_reclamos");

            migrationBuilder.DropTable(
                name: "motivos_reclamo");
        }
    }
}
