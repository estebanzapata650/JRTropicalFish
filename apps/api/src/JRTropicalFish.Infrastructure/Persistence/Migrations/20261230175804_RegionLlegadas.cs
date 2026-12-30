using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Mi día agrupa las llegadas por región: <c>fn_sanidad_existencias</c> devuelve también el nombre del centro de
    /// acopio del lote y el de su cuenca.
    /// </summary>
    public partial class RegionLlegadas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION fn_sanidad_existencias();");
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_sanidad_existencias()
                RETURNS TABLE (acuario_id uuid, lote_id uuid, lote_codigo text, producto_id uuid, producto_codigo text, producto_nombre text,
                               grupo_id uuid, centro_acopio_id uuid, cuenca_id uuid, condicion text, cantidad integer, llegada timestamptz,
                               ayuno_llegada_horas integer, zona_id uuid, zona_color text, zona_horas_ayuno integer,
                               centro_nombre text, cuenca_nombre text)
                LANGUAGE sql STABLE AS $$
                    SELECT e.acuario_id, l.id, l.codigo::text, p.id, p.codigo::text, p.nombre_cientifico::text, p.grupo_id,
                           l.centro_acopio_id, c.cuenca_id, e.condicion::text, e.cantidad,
                           CASE WHEN l.origen = 'saldo_inicial' THEN l.fecha_ingreso::timestamp AT TIME ZONE 'America/Bogota'
                                ELSE l.creado_en END,
                           coalesce(f.ayuno_llegada_horas, 24), z.id, z.color::text, z.horas_ayuno_vuelo,
                           c.nombre::text, cu.nombre::text
                    FROM existencias e
                    JOIN lotes l ON l.id = e.lote_id
                    JOIN productos p ON p.id = l.producto_id
                    JOIN grupos_producto g ON g.id = p.grupo_id
                    LEFT JOIN zonas_manejo z ON z.id = coalesce(p.zona_id, g.zona_id) AND z.activo
                    LEFT JOIN centros_acopio c ON c.id = l.centro_acopio_id
                    LEFT JOIN cuencas cu ON cu.id = c.cuenca_id
                    LEFT JOIN fichas_tecnicas f ON f.producto_id = p.id
                    WHERE e.cantidad > 0;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION fn_sanidad_existencias();");
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_sanidad_existencias()
                RETURNS TABLE (acuario_id uuid, lote_id uuid, lote_codigo text, producto_id uuid, producto_codigo text, producto_nombre text,
                               grupo_id uuid, centro_acopio_id uuid, cuenca_id uuid, condicion text, cantidad integer, llegada timestamptz,
                               ayuno_llegada_horas integer, zona_id uuid, zona_color text, zona_horas_ayuno integer)
                LANGUAGE sql STABLE AS $$
                    SELECT e.acuario_id, l.id, l.codigo::text, p.id, p.codigo::text, p.nombre_cientifico::text, p.grupo_id,
                           l.centro_acopio_id, c.cuenca_id, e.condicion::text, e.cantidad,
                           CASE WHEN l.origen = 'saldo_inicial' THEN l.fecha_ingreso::timestamp AT TIME ZONE 'America/Bogota'
                                ELSE l.creado_en END,
                           coalesce(f.ayuno_llegada_horas, 24), z.id, z.color::text, z.horas_ayuno_vuelo
                    FROM existencias e
                    JOIN lotes l ON l.id = e.lote_id
                    JOIN productos p ON p.id = l.producto_id
                    JOIN grupos_producto g ON g.id = p.grupo_id
                    LEFT JOIN zonas_manejo z ON z.id = coalesce(p.zona_id, g.zona_id) AND z.activo
                    LEFT JOIN centros_acopio c ON c.id = l.centro_acopio_id
                    LEFT JOIN fichas_tecnicas f ON f.producto_id = p.id
                    WHERE e.cantidad > 0;
                $$;
                """);
        }
    }
}
