using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Adiciones del embarque después de aprobada la preinvoice: se listan, se agregan y se quitan. La preinvoice no cambia;
    /// el servicio las suma al pedido de cliente para que bodega las despache.
    /// </summary>
    public partial class FuncionesAdicionesEmbarque : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_embarque_adiciones(p_embarque_id uuid)
                RETURNS TABLE (id uuid, producto_id uuid, producto_codigo text, nombre_cientifico text, nombre_comun text, talla text,
                               cantidad integer, precio numeric, motivo text, registrada_por text, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT a.id, p.id, p.codigo::text, p.nombre_cientifico::text, p.nombre_comun::text,
                           CASE WHEN p.talla_min_cm IS NULL OR p.talla_max_cm IS NULL THEN p.talla_etiqueta::text
                                WHEN p.talla_min_cm = p.talla_max_cm THEN replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' cm'
                                ELSE replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' – '
                                     || replace(trim_scale(p.talla_max_cm)::text, '.', ',') || ' cm'
                           END,
                           a.cantidad, a.precio, a.motivo::text, a.registrada_por::text, a.creado_en
                    FROM embarque_adiciones a JOIN productos p ON p.id = a.producto_id
                    WHERE a.embarque_id = p_embarque_id
                    ORDER BY a.creado_en;
                $$;

                CREATE PROCEDURE sp_embarque_adicion_crear(p_id uuid, p_embarque_id uuid, p_producto_id uuid, p_cantidad integer,
                                                           p_precio numeric, p_motivo text, p_registrada_por text, p_fecha timestamptz)
                LANGUAGE sql AS $$
                    INSERT INTO embarque_adiciones (id, embarque_id, producto_id, cantidad, precio, motivo, registrada_por, creado_en)
                    VALUES (p_id, p_embarque_id, p_producto_id, p_cantidad, p_precio, p_motivo, p_registrada_por, p_fecha);
                $$;

                CREATE PROCEDURE sp_embarque_adicion_eliminar(p_id uuid, p_embarque_id uuid)
                LANGUAGE sql AS $$
                    DELETE FROM embarque_adiciones WHERE id = p_id AND embarque_id = p_embarque_id;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_embarque_adicion_eliminar;
                DROP PROCEDURE IF EXISTS sp_embarque_adicion_crear;
                DROP FUNCTION IF EXISTS fn_embarque_adiciones;
                """);
        }
    }
}
