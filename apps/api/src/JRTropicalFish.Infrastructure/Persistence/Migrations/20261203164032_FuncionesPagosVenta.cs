using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Abonos del cliente a una venta. Con abonos, el estado de pago se calcula: pagado si lo recibido cubre el total (±0,01),
    /// anticipo si hay algo, pendiente si no. Sin abonos la venta conserva el estado que traía (ventas importadas). También la
    /// lista de ventas sin pagar que ya están en bodega o salen pronto (aviso, no bloquea el despacho).
    /// </summary>
    public partial class FuncionesPagosVenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_venta_pagos(p_venta_id uuid)
                RETURNS TABLE (id uuid, fecha date, monto numeric, trm numeric, referencia text, notas text, registrado_por text,
                               creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT p.id, p.fecha, p.monto, p.trm, p.referencia::text, p.notas::text, p.registrado_por::text, p.creado_en
                    FROM venta_pagos p
                    WHERE p.venta_id = p_venta_id
                    ORDER BY p.fecha, p.creado_en;
                $$;

                CREATE FUNCTION fn_venta_pago_resumen(p_venta_id uuid)
                RETURNS TABLE (venta_id uuid, venta_codigo text, moneda text, total numeric, pagado numeric, estado_pago text, abonos integer)
                LANGUAGE sql STABLE AS $$
                    SELECT v.id, v.codigo::text, v.moneda::text, v.total,
                           coalesce((SELECT sum(p.monto) FROM venta_pagos p WHERE p.venta_id = v.id), 0),
                           v.estado_pago::text,
                           (SELECT count(*)::integer FROM venta_pagos p WHERE p.venta_id = v.id)
                    FROM ventas v
                    WHERE v.id = p_venta_id;
                $$;

                CREATE PROCEDURE sp_venta_pago_recalcular(p_venta_id uuid)
                LANGUAGE sql AS $$
                    UPDATE ventas v
                       SET estado_pago = CASE WHEN s.pagado >= v.total - 0.01 THEN 'pagado'
                                              WHEN s.pagado > 0 THEN 'anticipo'
                                              ELSE 'pendiente' END
                      FROM (SELECT coalesce(sum(monto), 0) AS pagado, count(*) AS n FROM venta_pagos WHERE venta_id = p_venta_id) s
                     WHERE v.id = p_venta_id AND s.n > 0;
                $$;

                CREATE PROCEDURE sp_venta_pago_crear(p_id uuid, p_venta_id uuid, p_fecha date, p_monto numeric, p_trm numeric,
                                                     p_referencia text, p_notas text, p_registrado_por text, p_creado_en timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM 1 FROM ventas WHERE id = p_venta_id FOR UPDATE;
                    INSERT INTO venta_pagos (id, venta_id, fecha, monto, trm, referencia, notas, registrado_por, creado_en)
                    VALUES (p_id, p_venta_id, p_fecha, p_monto, p_trm, p_referencia, p_notas, p_registrado_por, p_creado_en);
                    CALL sp_venta_pago_recalcular(p_venta_id);
                END;
                $$;

                CREATE PROCEDURE sp_venta_pago_eliminar(p_id uuid, p_venta_id uuid)
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM 1 FROM ventas WHERE id = p_venta_id FOR UPDATE;
                    DELETE FROM venta_pagos WHERE id = p_id AND venta_id = p_venta_id;
                    IF NOT EXISTS (SELECT 1 FROM venta_pagos WHERE venta_id = p_venta_id) THEN
                        UPDATE ventas SET estado_pago = 'pendiente' WHERE id = p_venta_id;
                    ELSE
                        CALL sp_venta_pago_recalcular(p_venta_id);
                    END IF;
                END;
                $$;

                -- Ventas sin pagar del todo que bodega ya está preparando o despachó, o cuyo vuelo sale hasta p_hasta. La fecha de
                -- salida es la del embarque (vuelo en hora de Bogotá o fecha de despacho) o la de la torre de vuelos.
                CREATE FUNCTION fn_ventas_pago_pendiente(p_comercial_id uuid, p_hasta date)
                RETURNS TABLE (venta_id uuid, venta_codigo text, cliente_nombre text, comercial_id uuid, moneda text, total numeric,
                               pagado numeric, estado_pago text, fecha_salida date, pedido_estado text, embarque_id uuid)
                LANGUAGE sql STABLE AS $$
                    SELECT v.id, v.codigo::text, c.nombre_empresa::text, v.comercial_id, v.moneda::text, v.total,
                           coalesce((SELECT sum(p.monto) FROM venta_pagos p WHERE p.venta_id = v.id), 0),
                           v.estado_pago::text,
                           coalesce((e.salida_vuelo AT TIME ZONE 'America/Bogota')::date, e.fecha_despacho, t.fecha_despacho_vuelo),
                           pc.estado::text, e.id
                    FROM ventas v
                    JOIN clientes c ON c.id = v.cliente_id
                    LEFT JOIN LATERAL (SELECT * FROM embarques x WHERE x.venta_id = v.id AND x.estado <> 'cancelado'
                                       ORDER BY x.creado_en DESC LIMIT 1) e ON true
                    LEFT JOIN LATERAL (SELECT * FROM pedidos_cliente x WHERE x.venta_id = v.id AND x.estado <> 'cancelado'
                                       ORDER BY x.creado_en DESC LIMIT 1) pc ON true
                    LEFT JOIN tracking_vuelos t ON t.venta_id = v.id
                    WHERE v.estado_pago <> 'pagado'
                      AND (p_comercial_id IS NULL OR v.comercial_id = p_comercial_id)
                      AND (pc.estado IN ('en_preparacion', 'despachado')
                           OR coalesce((e.salida_vuelo AT TIME ZONE 'America/Bogota')::date, e.fecha_despacho, t.fecha_despacho_vuelo) <= p_hasta)
                    ORDER BY 9 NULLS LAST, v.codigo;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FUNCTION IF EXISTS fn_ventas_pago_pendiente;
                DROP PROCEDURE IF EXISTS sp_venta_pago_eliminar;
                DROP PROCEDURE IF EXISTS sp_venta_pago_crear;
                DROP PROCEDURE IF EXISTS sp_venta_pago_recalcular;
                DROP FUNCTION IF EXISTS fn_venta_pago_resumen;
                DROP FUNCTION IF EXISTS fn_venta_pagos;
                """);
        }
    }
}
