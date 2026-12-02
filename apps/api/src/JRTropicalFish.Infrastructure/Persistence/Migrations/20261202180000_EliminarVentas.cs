using JRTropicalFish.Infrastructure.Persistence.Sembrado;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Eliminar una venta con lo que nació de ella (pedido de cliente, embarque, tracking). Lo despachado vuelve al lote y acuario
    /// de origen; la cotización aprobada vuelve a «enviada» y la oportunidad a Pre-invoice. Con factura emitida no se elimina
    /// (<c>JR005</c>). Siembra el permiso <c>ventas:eliminar</c>.
    /// </summary>
    public partial class EliminarVentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            SembradoPermisos.Aplicar(migrationBuilder);
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_venta_eliminacion(p_venta_id uuid)
                RETURNS TABLE (venta_codigo text, oportunidad_codigo text, cotizaciones text, pedidos text, embarques text,
                               factura_numero integer, peces_despachados integer, documentos integer)
                LANGUAGE sql STABLE AS $$
                    SELECT v.codigo::text,
                           (SELECT o.codigo::text FROM oportunidades o WHERE o.id = v.oportunidad_id),
                           (SELECT string_agg(c.codigo || ' v' || c.version, ', ' ORDER BY c.version) FROM cotizaciones c WHERE c.venta_id = v.id),
                           (SELECT string_agg(p.codigo, ', ' ORDER BY p.codigo) FROM pedidos_cliente p WHERE p.venta_id = v.id),
                           (SELECT string_agg(e.codigo, ', ' ORDER BY e.codigo) FROM embarques e WHERE e.venta_id = v.id),
                           (SELECT max(e.factura_numero) FROM embarques e WHERE e.venta_id = v.id),
                           (SELECT coalesce(sum(m.cantidad), 0)::integer
                              FROM movimientos_inventario m
                              JOIN pedidos_cliente_lineas l ON l.id = m.pedido_cliente_linea_id
                              JOIN pedidos_cliente p ON p.id = l.pedido_id
                             WHERE p.venta_id = v.id AND m.tipo = 'despacho'),
                           (SELECT count(*)::integer FROM embarque_documentos d JOIN embarques e ON e.id = d.embarque_id WHERE e.venta_id = v.id)
                    FROM ventas v
                    WHERE v.id = p_venta_id;
                $$;

                CREATE FUNCTION fn_venta_eliminacion_archivos(p_venta_id uuid)
                RETURNS TABLE (archivo_clave text)
                LANGUAGE sql STABLE AS $$
                    SELECT d.archivo_clave::text FROM embarque_documentos d JOIN embarques e ON e.id = d.embarque_id
                    WHERE e.venta_id = p_venta_id;
                $$;

                CREATE PROCEDURE sp_venta_eliminar(p_venta_id uuid, p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE
                    v_oportunidad uuid;
                BEGIN
                    SELECT oportunidad_id INTO v_oportunidad FROM ventas WHERE id = p_venta_id FOR UPDATE;
                    IF NOT FOUND THEN
                        RAISE EXCEPTION 'La venta ya no existe.' USING ERRCODE = 'JR001';
                    END IF;
                    IF EXISTS (SELECT 1 FROM embarques WHERE venta_id = p_venta_id AND factura_numero IS NOT NULL) THEN
                        RAISE EXCEPTION 'La venta tiene factura emitida: no se puede eliminar.' USING ERRCODE = 'JR005';
                    END IF;

                    -- Lo despachado vuelve al lote, acuario y condición de donde salió.
                    PERFORM 1 FROM existencias x
                     WHERE (x.lote_id, x.acuario_id, x.condicion) IN (
                           SELECT m.lote_id, m.acuario_origen_id, m.condicion_origen
                             FROM movimientos_inventario m
                             JOIN pedidos_cliente_lineas l ON l.id = m.pedido_cliente_linea_id
                             JOIN pedidos_cliente p ON p.id = l.pedido_id
                            WHERE p.venta_id = p_venta_id AND m.tipo = 'despacho')
                     FOR UPDATE;
                    INSERT INTO existencias (id, lote_id, acuario_id, condicion, cantidad, actualizado_en)
                    SELECT gen_random_uuid(), m.lote_id, m.acuario_origen_id, m.condicion_origen, sum(m.cantidad), p_fecha
                      FROM movimientos_inventario m
                      JOIN pedidos_cliente_lineas l ON l.id = m.pedido_cliente_linea_id
                      JOIN pedidos_cliente p ON p.id = l.pedido_id
                     WHERE p.venta_id = p_venta_id AND m.tipo = 'despacho' AND m.condicion_origen IS NOT NULL
                     GROUP BY m.lote_id, m.acuario_origen_id, m.condicion_origen
                    ON CONFLICT (lote_id, acuario_id, condicion) DO UPDATE
                       SET cantidad = existencias.cantidad + EXCLUDED.cantidad, actualizado_en = EXCLUDED.actualizado_en;
                    DELETE FROM movimientos_inventario m
                     USING pedidos_cliente_lineas l, pedidos_cliente p
                     WHERE l.id = m.pedido_cliente_linea_id AND p.id = l.pedido_id AND p.venta_id = p_venta_id;

                    -- Embarque (sus tablas hijas van en cascada), pedido (líneas y reservas en cascada) y tracking.
                    DELETE FROM embarque_permiso_aunap_lineas WHERE embarque_id IN (SELECT id FROM embarques WHERE venta_id = p_venta_id);
                    DELETE FROM embarques WHERE venta_id = p_venta_id
                        OR pedido_cliente_id IN (SELECT id FROM pedidos_cliente WHERE venta_id = p_venta_id);
                    DELETE FROM pedidos_cliente WHERE venta_id = p_venta_id;
                    DELETE FROM tracking_vuelos WHERE venta_id = p_venta_id;

                    -- La cotización aprobada vuelve a la oportunidad como enviada (o borrador si nunca se envió).
                    UPDATE cotizaciones
                       SET estado = CASE WHEN enviada_en IS NULL THEN 'borrador' ELSE 'enviada' END,
                           respondida_en = NULL, venta_id = NULL, actualizado_en = p_fecha
                     WHERE venta_id = p_venta_id;

                    DELETE FROM ventas WHERE id = p_venta_id;

                    IF v_oportunidad IS NOT NULL THEN
                        UPDATE oportunidades
                           SET etapa = 'pre_invoice', fecha_pago_confirmado = NULL, etapa_cambiada_en = p_fecha, actualizado_en = p_fecha
                         WHERE id = v_oportunidad AND etapa = 'ganada'
                           AND NOT EXISTS (SELECT 1 FROM ventas WHERE oportunidad_id = v_oportunidad);
                    END IF;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_venta_eliminar;
                DROP FUNCTION IF EXISTS fn_venta_eliminacion_archivos;
                DROP FUNCTION IF EXISTS fn_venta_eliminacion;
                """);
        }
    }
}
