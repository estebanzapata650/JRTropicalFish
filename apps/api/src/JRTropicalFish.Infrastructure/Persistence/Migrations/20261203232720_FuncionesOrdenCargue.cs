using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Orden de cargue armada a mano por bodega: se lee por embarque y se guarda completa (reemplaza las líneas). Las
    /// especies y cantidades vienen del pedido (preinvoice + adiciones); aquí solo va lo de bodega.
    /// </summary>
    public partial class FuncionesOrdenCargue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_embarque_cargue(p_embarque_id uuid)
                RETURNS TABLE (producto_id uuid, orden integer, caja text, cajas numeric, empaque text, cantidad_bolsa text,
                               acuarios text, nota text, actualizado_por text, actualizado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.producto_id, c.orden, c.caja::text, c.cajas, c.empaque::text, c.cantidad_bolsa::text,
                           c.acuarios::text, c.nota::text, c.actualizado_por::text, coalesce(c.actualizado_en, c.creado_en)
                    FROM embarque_cargue c
                    WHERE c.embarque_id = p_embarque_id
                    ORDER BY c.orden;
                $$;

                CREATE PROCEDURE sp_embarque_cargue_guardar(p_embarque_id uuid, p_filas jsonb, p_usuario text, p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM 1 FROM embarques WHERE id = p_embarque_id FOR UPDATE;
                    DELETE FROM embarque_cargue WHERE embarque_id = p_embarque_id;
                    INSERT INTO embarque_cargue (id, embarque_id, producto_id, orden, caja, cajas, empaque, cantidad_bolsa, acuarios,
                                                 nota, actualizado_por, creado_en, actualizado_en)
                    SELECT f.id, p_embarque_id, f.producto_id, f.orden, f.caja, f.cajas, f.empaque, f.cantidad_bolsa, f.acuarios,
                           f.nota, p_usuario, p_fecha, p_fecha
                    FROM jsonb_to_recordset(p_filas) AS f(id uuid, producto_id uuid, orden integer, caja text, cajas numeric,
                                                          empaque text, cantidad_bolsa text, acuarios text, nota text);
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_embarque_cargue_guardar(uuid, jsonb, text, timestamptz);
                DROP FUNCTION IF EXISTS fn_embarque_cargue(uuid);
                """);
        }
    }
}
