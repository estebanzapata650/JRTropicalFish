using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VisitaIca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "visita_ica",
                table: "embarques",
                type: "timestamp with time zone",
                nullable: true);

            // La semana de bodega trae la visita del ICA y también los embarques cuya visita cae en la semana aunque salgan después.
            // RETURNS TABLE cambia: DROP + CREATE. El orden de columnas = DespachoBodegaFila.
            migrationBuilder.Sql(
                """
                DROP FUNCTION fn_semana_bodega_despachos(date, date);

                CREATE FUNCTION fn_semana_bodega_despachos(p_desde date, p_hasta date)
                RETURNS TABLE (embarque_id uuid, codigo text, cliente text, ciudad text, pais text, estado text, fecha date,
                               salida_vuelo timestamptz, peces integer, cajas integer, visita_ica timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT e.id, e.codigo::text, c.nombre_empresa::text, nullif(trim(c.ciudad), '')::text, c.pais::text, e.estado::text,
                           coalesce(e.fecha_despacho, (e.salida_vuelo AT TIME ZONE 'America/Bogota')::date),
                           e.salida_vuelo,
                           coalesce((SELECT sum(l.cantidad) FROM embarque_lineas l WHERE l.embarque_id = e.id), 0)::integer,
                           coalesce(
                               nullif((SELECT sum((x ->> 'cantidad')::integer) FROM jsonb_array_elements(e.cajas_reales::jsonb) x), 0),
                               (SELECT sum((x ->> 'cantidad')::integer) FROM jsonb_array_elements(e.cajas_estimadas::jsonb) x), 0)::integer,
                           e.visita_ica
                    FROM embarques e
                    JOIN clientes c ON c.id = e.cliente_id
                    WHERE e.estado <> 'cancelado'
                      AND (coalesce(e.fecha_despacho, (e.salida_vuelo AT TIME ZONE 'America/Bogota')::date) BETWEEN p_desde AND p_hasta
                           OR (e.visita_ica AT TIME ZONE 'America/Bogota')::date BETWEEN p_desde AND p_hasta
                           OR (e.fecha_despacho IS NULL AND e.salida_vuelo IS NULL AND e.estado IN ('confirmado', 'empacado')));
                $$;

                CREATE FUNCTION fn_embarque_visita_ica(p_id uuid)
                RETURNS TABLE (id uuid, codigo text, estado text, visita_ica timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT e.id, e.codigo::text, e.estado::text, e.visita_ica FROM embarques e WHERE e.id = p_id;
                $$;

                CREATE PROCEDURE sp_embarque_visita_ica(p_id uuid, p_visita timestamptz, p_ahora timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    UPDATE embarques SET visita_ica = p_visita, actualizado_en = p_ahora WHERE id = p_id;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_embarque_visita_ica(uuid, timestamptz, timestamptz);
                DROP FUNCTION IF EXISTS fn_embarque_visita_ica(uuid);
                DROP FUNCTION IF EXISTS fn_semana_bodega_despachos(date, date);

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
                """);

            migrationBuilder.DropColumn(
                name: "visita_ica",
                table: "embarques");
        }
    }
}
