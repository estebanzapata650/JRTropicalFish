using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Balance con los abonos reales: la venta guarda su nota crédito y el estado de pago se mide contra total − nota crédito.
    /// El saldo a favor de una venta se lleva a otra del mismo cliente (venta_creditos) como pago.
    /// </summary>
    public partial class BalanceAbonosCreditos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ventas_montos",
                table: "ventas");

            migrationBuilder.AddColumn<decimal>(
                name: "nota_credito",
                table: "ventas",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "venta_creditos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    venta_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    venta_destino_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    registrado_por = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_venta_creditos", x => x.id);
                    table.CheckConstraint("ck_venta_creditos_valores", "monto > 0 AND venta_origen_id <> venta_destino_id");
                    table.ForeignKey(
                        name: "fk_venta_creditos_ventas_venta_destino_id",
                        column: x => x.venta_destino_id,
                        principalTable: "ventas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_venta_creditos_ventas_venta_origen_id",
                        column: x => x.venta_origen_id,
                        principalTable: "ventas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_ventas_montos",
                table: "ventas",
                sql: "total >= 0 AND total_cajas >= 0 AND nota_credito >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_venta_creditos_venta_destino_id",
                table: "venta_creditos",
                column: "venta_destino_id");

            migrationBuilder.CreateIndex(
                name: "ix_venta_creditos_venta_origen_id",
                table: "venta_creditos",
                column: "venta_origen_id");

            migrationBuilder.Sql(
                """
                -- Lo recibido por una venta: abonos + crédito traído de otras ventas del cliente − crédito llevado a otras ventas.
                CREATE FUNCTION fn_venta_recibido(p_venta_id uuid)
                RETURNS numeric
                LANGUAGE sql STABLE AS $$
                    SELECT coalesce((SELECT sum(monto) FROM venta_pagos WHERE venta_id = p_venta_id), 0)
                         + coalesce((SELECT sum(monto) FROM venta_creditos WHERE venta_destino_id = p_venta_id), 0)
                         - coalesce((SELECT sum(monto) FROM venta_creditos WHERE venta_origen_id = p_venta_id), 0);
                $$;

                -- Factura (o preinvoice) de la venta de exportación, para nombrar de dónde viene un crédito.
                CREATE FUNCTION fn_venta_factura(p_venta_id uuid)
                RETURNS text
                LANGUAGE sql STABLE AS $$
                    SELECT e.factura_numero::text FROM embarques e
                    WHERE e.venta_id = p_venta_id AND e.estado <> 'cancelado' AND e.factura_numero IS NOT NULL
                    ORDER BY e.creado_en DESC LIMIT 1;
                $$;

                DROP FUNCTION fn_venta_pago_resumen(uuid);
                CREATE FUNCTION fn_venta_pago_resumen(p_venta_id uuid)
                RETURNS TABLE (venta_id uuid, venta_codigo text, moneda text, cliente_id uuid, total numeric, nota_credito numeric, pagado numeric,
                               credito_recibido numeric, credito_trasladado numeric, estado_pago text, abonos integer)
                LANGUAGE sql STABLE AS $$
                    SELECT v.id, v.codigo::text, v.moneda::text, v.cliente_id, v.total, v.nota_credito,
                           coalesce((SELECT sum(p.monto) FROM venta_pagos p WHERE p.venta_id = v.id), 0),
                           coalesce((SELECT sum(c.monto) FROM venta_creditos c WHERE c.venta_destino_id = v.id), 0),
                           coalesce((SELECT sum(c.monto) FROM venta_creditos c WHERE c.venta_origen_id = v.id), 0),
                           v.estado_pago::text,
                           (SELECT count(*)::integer FROM venta_pagos p WHERE p.venta_id = v.id)
                    FROM ventas v
                    WHERE v.id = p_venta_id;
                $$;

                -- Con abonos o créditos, el estado se calcula contra lo que el cliente debe: total − nota crédito.
                CREATE OR REPLACE PROCEDURE sp_venta_pago_recalcular(p_venta_id uuid)
                LANGUAGE sql AS $$
                    UPDATE ventas v
                       SET estado_pago = CASE WHEN fn_venta_recibido(v.id) >= v.total - v.nota_credito - 0.01 THEN 'pagado'
                                              WHEN fn_venta_recibido(v.id) > 0 THEN 'anticipo'
                                              ELSE 'pendiente' END
                     WHERE v.id = p_venta_id
                       AND (EXISTS (SELECT 1 FROM venta_pagos p WHERE p.venta_id = v.id)
                            OR EXISTS (SELECT 1 FROM venta_creditos c WHERE v.id IN (c.venta_origen_id, c.venta_destino_id)));
                $$;

                CREATE OR REPLACE PROCEDURE sp_venta_pago_eliminar(p_id uuid, p_venta_id uuid)
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM 1 FROM ventas WHERE id = p_venta_id FOR UPDATE;
                    DELETE FROM venta_pagos WHERE id = p_id AND venta_id = p_venta_id;
                    IF NOT EXISTS (SELECT 1 FROM venta_pagos WHERE venta_id = p_venta_id)
                       AND NOT EXISTS (SELECT 1 FROM venta_creditos WHERE p_venta_id IN (venta_origen_id, venta_destino_id)) THEN
                        UPDATE ventas SET estado_pago = 'pendiente' WHERE id = p_venta_id;
                    ELSE
                        CALL sp_venta_pago_recalcular(p_venta_id);
                    END IF;
                END;
                $$;

                -- Ventas sin pagar del todo que bodega ya está preparando o despachó, o cuyo vuelo sale hasta p_hasta. Total = lo que el
                -- cliente debe (total − nota crédito); pagado = lo recibido (abonos y créditos).
                CREATE OR REPLACE FUNCTION fn_ventas_pago_pendiente(p_comercial_id uuid, p_hasta date)
                RETURNS TABLE (venta_id uuid, venta_codigo text, cliente_nombre text, comercial_id uuid, moneda text, total numeric,
                               pagado numeric, estado_pago text, fecha_salida date, pedido_estado text, embarque_id uuid)
                LANGUAGE sql STABLE AS $$
                    SELECT v.id, v.codigo::text, c.nombre_empresa::text, v.comercial_id, v.moneda::text, v.total - v.nota_credito,
                           fn_venta_recibido(v.id),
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

                -- La factura y su nota crédito llegan a la venta (lo que el cliente debe) y a la torre de vuelos; el estado de pago se recalcula.
                CREATE OR REPLACE PROCEDURE sp_embarque_sincronizar_crm(
                    p_id uuid, p_total numeric, p_cajas integer, p_fob numeric, p_flete numeric, p_doa numeric, p_nota_credito text,
                    p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE e embarques%ROWTYPE;
                BEGIN
                    SELECT * INTO e FROM embarques WHERE id = p_id;
                    UPDATE ventas SET total = CASE WHEN moneda = 'USD' THEN p_total ELSE total END,
                           nota_credito = CASE WHEN moneda = 'USD' THEN coalesce(p_doa, 0) ELSE nota_credito END,
                           total_cajas = p_cajas,
                           transportadora_aerolinea = coalesce(e.aerolinea, transportadora_aerolinea),
                           no_guia_awb = coalesce(e.awb, no_guia_awb), actualizado_en = p_fecha
                    WHERE id = e.venta_id;
                    UPDATE tracking_vuelos SET n_factura_invoice = e.factura_numero::text, no_awb = coalesce(e.awb, no_awb),
                           aerolinea = coalesce(e.aerolinea, aerolinea), fecha_despacho_vuelo = coalesce(e.fecha_despacho, fecha_despacho_vuelo),
                           cajas_reales = p_cajas, monto_fob_usd = p_fob, flete_aereo_usd = p_flete, doa_reportado_usd = p_doa,
                           nota_credito_no = p_nota_credito, actualizado_en = p_fecha
                    WHERE venta_id = e.venta_id;
                    CALL sp_venta_pago_recalcular(e.venta_id);
                END;
                $$;

                -- Créditos de una venta: los que recibió de otras ventas del cliente y los que llevó a otras.
                CREATE FUNCTION fn_venta_creditos(p_venta_id uuid)
                RETURNS TABLE (id uuid, fecha date, monto numeric, recibido boolean, otra_venta_id uuid, otra_venta_codigo text,
                               otra_factura text, registrado_por text, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.id, c.fecha, c.monto, c.venta_destino_id = p_venta_id, o.id, o.codigo::text, fn_venta_factura(o.id),
                           c.registrado_por::text, c.creado_en
                    FROM venta_creditos c
                    JOIN ventas o ON o.id = CASE WHEN c.venta_destino_id = p_venta_id THEN c.venta_origen_id ELSE c.venta_destino_id END
                    WHERE p_venta_id IN (c.venta_origen_id, c.venta_destino_id)
                    ORDER BY c.fecha, c.creado_en;
                $$;

                -- Saldo a favor de otras ventas del cliente (recibido de más frente a total − nota crédito), en la misma moneda.
                CREATE FUNCTION fn_venta_creditos_disponibles(p_venta_id uuid)
                RETURNS TABLE (venta_id uuid, venta_codigo text, factura text, moneda text, disponible numeric)
                LANGUAGE sql STABLE AS $$
                    SELECT o.id, o.codigo::text, fn_venta_factura(o.id), o.moneda::text,
                           round(fn_venta_recibido(o.id) - (o.total - o.nota_credito), 2)
                    FROM ventas d
                    JOIN ventas o ON o.cliente_id = d.cliente_id AND o.moneda = d.moneda AND o.id <> d.id
                    WHERE d.id = p_venta_id
                      AND fn_venta_recibido(o.id) - (o.total - o.nota_credito) > 0.005
                    ORDER BY o.codigo;
                $$;

                -- Lleva saldo a favor de una venta a otra del mismo cliente. Bloquea las dos (en orden) y valida contra lo vigente.
                CREATE PROCEDURE sp_venta_credito_aplicar(p_id uuid, p_origen uuid, p_destino uuid, p_fecha date, p_monto numeric,
                                                          p_registrado_por text, p_creado_en timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE o ventas%ROWTYPE; d ventas%ROWTYPE;
                BEGIN
                    PERFORM 1 FROM ventas WHERE id IN (p_origen, p_destino) ORDER BY id FOR UPDATE;
                    SELECT * INTO o FROM ventas WHERE id = p_origen;
                    SELECT * INTO d FROM ventas WHERE id = p_destino;
                    IF o.id IS NULL OR d.id IS NULL OR o.id = d.id OR o.cliente_id <> d.cliente_id OR o.moneda <> d.moneda THEN
                        RAISE EXCEPTION 'El crédito solo se lleva a otra venta del mismo cliente y en la misma moneda.' USING ERRCODE = 'JR005';
                    END IF;
                    IF p_monto > fn_venta_recibido(o.id) - (o.total - o.nota_credito) + 0.005 THEN
                        RAISE EXCEPTION 'El monto supera el saldo a favor de %.', o.codigo USING ERRCODE = 'JR005';
                    END IF;
                    IF p_monto > (d.total - d.nota_credito) - fn_venta_recibido(d.id) + 0.005 THEN
                        RAISE EXCEPTION 'El monto supera el saldo por pagar de %.', d.codigo USING ERRCODE = 'JR005';
                    END IF;
                    INSERT INTO venta_creditos (id, venta_origen_id, venta_destino_id, fecha, monto, registrado_por, creado_en)
                    VALUES (p_id, p_origen, p_destino, p_fecha, p_monto, p_registrado_por, p_creado_en);
                    CALL sp_venta_pago_recalcular(p_origen);
                    CALL sp_venta_pago_recalcular(p_destino);
                END;
                $$;

                CREATE PROCEDURE sp_venta_credito_quitar(p_id uuid, p_venta_id uuid)
                LANGUAGE plpgsql AS $$
                DECLARE c venta_creditos%ROWTYPE;
                BEGIN
                    SELECT * INTO c FROM venta_creditos WHERE id = p_id AND p_venta_id IN (venta_origen_id, venta_destino_id);
                    IF c.id IS NULL THEN
                        RETURN;
                    END IF;
                    PERFORM 1 FROM ventas WHERE id IN (c.venta_origen_id, c.venta_destino_id) ORDER BY id FOR UPDATE;
                    DELETE FROM venta_creditos WHERE id = p_id;
                    CALL sp_venta_pago_recalcular(c.venta_origen_id);
                    CALL sp_venta_pago_recalcular(c.venta_destino_id);
                    UPDATE ventas v SET estado_pago = 'pendiente'
                     WHERE v.id IN (c.venta_origen_id, c.venta_destino_id)
                       AND NOT EXISTS (SELECT 1 FROM venta_pagos p WHERE p.venta_id = v.id)
                       AND NOT EXISTS (SELECT 1 FROM venta_creditos x WHERE v.id IN (x.venta_origen_id, x.venta_destino_id));
                END;
                $$;

                -- Las ventas USD con factura ya emitida toman su nota crédito de la torre de vuelos y recalculan el estado de pago.
                UPDATE ventas v SET nota_credito = coalesce(t.doa_reportado_usd, 0)
                  FROM tracking_vuelos t
                 WHERE t.venta_id = v.id AND v.moneda = 'USD' AND t.nota_credito_no IS NOT NULL AND coalesce(t.doa_reportado_usd, 0) > 0;
                DO $$
                DECLARE r record;
                BEGIN
                    FOR r IN SELECT id FROM ventas WHERE nota_credito > 0 LOOP
                        CALL sp_venta_pago_recalcular(r.id);
                    END LOOP;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_venta_credito_quitar;
                DROP PROCEDURE IF EXISTS sp_venta_credito_aplicar;
                DROP FUNCTION IF EXISTS fn_venta_creditos_disponibles;
                DROP FUNCTION IF EXISTS fn_venta_creditos;
                DROP FUNCTION fn_venta_pago_resumen(uuid);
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

                CREATE OR REPLACE PROCEDURE sp_venta_pago_recalcular(p_venta_id uuid)
                LANGUAGE sql AS $$
                    UPDATE ventas v
                       SET estado_pago = CASE WHEN s.pagado >= v.total - 0.01 THEN 'pagado'
                                              WHEN s.pagado > 0 THEN 'anticipo'
                                              ELSE 'pendiente' END
                      FROM (SELECT coalesce(sum(monto), 0) AS pagado, count(*) AS n FROM venta_pagos WHERE venta_id = p_venta_id) s
                     WHERE v.id = p_venta_id AND s.n > 0;
                $$;

                CREATE OR REPLACE PROCEDURE sp_venta_pago_eliminar(p_id uuid, p_venta_id uuid)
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

                CREATE OR REPLACE FUNCTION fn_ventas_pago_pendiente(p_comercial_id uuid, p_hasta date)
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

                CREATE OR REPLACE PROCEDURE sp_embarque_sincronizar_crm(
                    p_id uuid, p_total numeric, p_cajas integer, p_fob numeric, p_flete numeric, p_doa numeric, p_nota_credito text,
                    p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE e embarques%ROWTYPE;
                BEGIN
                    SELECT * INTO e FROM embarques WHERE id = p_id;
                    UPDATE ventas SET total = CASE WHEN moneda = 'USD' THEN p_total ELSE total END, total_cajas = p_cajas,
                           transportadora_aerolinea = coalesce(e.aerolinea, transportadora_aerolinea),
                           no_guia_awb = coalesce(e.awb, no_guia_awb), actualizado_en = p_fecha
                    WHERE id = e.venta_id;
                    UPDATE tracking_vuelos SET n_factura_invoice = e.factura_numero::text, no_awb = coalesce(e.awb, no_awb),
                           aerolinea = coalesce(e.aerolinea, aerolinea), fecha_despacho_vuelo = coalesce(e.fecha_despacho, fecha_despacho_vuelo),
                           cajas_reales = p_cajas, monto_fob_usd = p_fob, flete_aereo_usd = p_flete, doa_reportado_usd = p_doa,
                           nota_credito_no = p_nota_credito, actualizado_en = p_fecha
                    WHERE venta_id = e.venta_id;
                END;
                $$;
                DROP FUNCTION IF EXISTS fn_venta_factura;
                DROP FUNCTION IF EXISTS fn_venta_recibido;
                """);

            migrationBuilder.DropTable(
                name: "venta_creditos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ventas_montos",
                table: "ventas");

            migrationBuilder.DropColumn(
                name: "nota_credito",
                table: "ventas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ventas_montos",
                table: "ventas",
                sql: "total >= 0 AND total_cajas >= 0");
        }
    }
}
