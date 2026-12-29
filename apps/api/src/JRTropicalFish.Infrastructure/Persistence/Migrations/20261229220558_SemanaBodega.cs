using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SemanaBodega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tareas_bodega",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: true),
                    responsable_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nota = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    hecha_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    hecha_por = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    eliminado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tareas_bodega", x => x.id);
                    table.ForeignKey(
                        name: "fk_tareas_bodega_usuarios_responsable_id",
                        column: x => x.responsable_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tareas_bodega_fecha",
                table: "tareas_bodega",
                column: "fecha",
                filter: "eliminado_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tareas_bodega_responsable_id",
                table: "tareas_bodega",
                column: "responsable_id");

            // Semana de bodega. El orden de columnas de cada RETURNS TABLE = el record en Application/Inventario/SemanaBodega.cs.
            migrationBuilder.Sql(
                """
                -- Embarques que salen entre dos fechas (fecha de despacho o, sin ella, el día del vuelo en Bogotá) y los confirmados o
                -- empacados que aún no tienen fecha. Cajas: las reales y, mientras no haya, las estimadas.
                CREATE FUNCTION fn_semana_bodega_despachos(p_desde date, p_hasta date)
                RETURNS TABLE (embarque_id uuid, codigo text, cliente text, ciudad text, pais text, estado text, fecha date,
                               salida_vuelo timestamptz, peces integer, cajas integer)
                LANGUAGE sql STABLE AS $$
                    SELECT e.id, e.codigo::text, c.nombre_empresa::text, nullif(trim(c.ciudad), '')::text, c.pais::text, e.estado::text,
                           coalesce(e.fecha_despacho, (e.salida_vuelo AT TIME ZONE 'America/Bogota')::date),
                           e.salida_vuelo,
                           coalesce((SELECT sum(l.cantidad) FROM embarque_lineas l WHERE l.embarque_id = e.id), 0)::integer,
                           coalesce(
                               nullif((SELECT sum((x ->> 'cantidad')::integer) FROM jsonb_array_elements(e.cajas_reales::jsonb) x), 0),
                               (SELECT sum((x ->> 'cantidad')::integer) FROM jsonb_array_elements(e.cajas_estimadas::jsonb) x), 0)::integer
                    FROM embarques e
                    JOIN clientes c ON c.id = e.cliente_id
                    WHERE e.estado <> 'cancelado'
                      AND (coalesce(e.fecha_despacho, (e.salida_vuelo AT TIME ZONE 'America/Bogota')::date) BETWEEN p_desde AND p_hasta
                           OR (e.fecha_despacho IS NULL AND e.salida_vuelo IS NULL AND e.estado IN ('confirmado', 'empacado')));
                $$;

                -- Pendientes de bodega: los que no están hechos (de cualquier fecha) y los hechos o programados entre las dos fechas.
                CREATE FUNCTION fn_tareas_bodega_listar(p_desde date, p_hasta date)
                RETURNS TABLE (id uuid, titulo text, fecha date, responsable_id uuid, responsable_nombre text, nota text,
                               hecha_en timestamptz, hecha_por text, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT t.id, t.titulo::text, t.fecha, t.responsable_id, u.nombre::text, t.nota::text, t.hecha_en, t.hecha_por::text, t.creado_en
                    FROM tareas_bodega t
                    LEFT JOIN usuarios u ON u.id = t.responsable_id
                    WHERE t.eliminado_en IS NULL
                      AND (t.hecha_en IS NULL
                           OR t.fecha BETWEEN p_desde AND p_hasta
                           OR (t.hecha_en AT TIME ZONE 'America/Bogota')::date BETWEEN p_desde AND p_hasta)
                    ORDER BY t.fecha NULLS LAST, t.creado_en;
                $$;

                CREATE FUNCTION fn_tarea_bodega_por_id(p_id uuid)
                RETURNS TABLE (id uuid, titulo text, fecha date, responsable_id uuid, responsable_nombre text, nota text,
                               hecha_en timestamptz, hecha_por text, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT t.id, t.titulo::text, t.fecha, t.responsable_id, u.nombre::text, t.nota::text, t.hecha_en, t.hecha_por::text, t.creado_en
                    FROM tareas_bodega t
                    LEFT JOIN usuarios u ON u.id = t.responsable_id
                    WHERE t.id = p_id AND t.eliminado_en IS NULL;
                $$;

                -- Usuarios activos que se pueden poner de responsables.
                CREATE FUNCTION fn_tareas_bodega_responsables()
                RETURNS TABLE (id uuid, nombre text)
                LANGUAGE sql STABLE AS $$
                    SELECT u.id, u.nombre::text FROM usuarios u WHERE u.activo ORDER BY u.nombre;
                $$;

                CREATE PROCEDURE sp_tarea_bodega_guardar(p_id uuid, p_es_nuevo boolean, p_titulo text, p_fecha date, p_responsable_id uuid,
                                                         p_nota text, p_ahora timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF p_es_nuevo THEN
                        INSERT INTO tareas_bodega (id, titulo, fecha, responsable_id, nota, creado_en)
                        VALUES (p_id, p_titulo, p_fecha, p_responsable_id, p_nota, p_ahora);
                    ELSE
                        UPDATE tareas_bodega
                        SET titulo = p_titulo, fecha = p_fecha, responsable_id = p_responsable_id, nota = p_nota, actualizado_en = p_ahora
                        WHERE id = p_id AND eliminado_en IS NULL;
                    END IF;
                END;
                $$;

                -- Marca o desmarca como hecha (quién y cuándo).
                CREATE PROCEDURE sp_tarea_bodega_marcar(p_id uuid, p_hecha boolean, p_usuario_nombre text, p_ahora timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE tareas_bodega
                    SET hecha_en = CASE WHEN p_hecha THEN p_ahora END,
                        hecha_por = CASE WHEN p_hecha THEN p_usuario_nombre END,
                        actualizado_en = p_ahora
                    WHERE id = p_id AND eliminado_en IS NULL;
                END;
                $$;

                CREATE PROCEDURE sp_tarea_bodega_eliminar(p_id uuid, p_ahora timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE tareas_bodega SET eliminado_en = p_ahora WHERE id = p_id AND eliminado_en IS NULL;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_tarea_bodega_eliminar(uuid, timestamptz);
                DROP PROCEDURE IF EXISTS sp_tarea_bodega_marcar(uuid, boolean, text, timestamptz);
                DROP PROCEDURE IF EXISTS sp_tarea_bodega_guardar(uuid, boolean, text, date, uuid, text, timestamptz);
                DROP FUNCTION IF EXISTS fn_tareas_bodega_responsables();
                DROP FUNCTION IF EXISTS fn_tarea_bodega_por_id(uuid);
                DROP FUNCTION IF EXISTS fn_tareas_bodega_listar(date, date);
                DROP FUNCTION IF EXISTS fn_semana_bodega_despachos(date, date);
                """);

            migrationBuilder.DropTable(
                name: "tareas_bodega");
        }
    }
}
