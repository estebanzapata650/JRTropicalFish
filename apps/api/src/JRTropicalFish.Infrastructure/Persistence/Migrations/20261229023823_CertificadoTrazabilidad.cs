using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CertificadoTrazabilidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Funciones del certificado de trazabilidad (solo lectura). El orden de columnas de cada RETURNS TABLE = el record en
            // Application/Inventario/TrazabilidadModels.cs.
            migrationBuilder.Sql(
                """
                -- Lotes despachados en un pedido de cliente. Los tiempos se miden del kardex SOLO hasta el último despacho del lote en
                -- este pedido (lo que pasó después no le tocó a estos peces). Misma lógica que fn_lotes_tiempos.
                CREATE FUNCTION fn_trazabilidad_pedido_lotes(p_pedido_id uuid)
                RETURNS TABLE (lote_id uuid, lote_codigo text, producto_id uuid, producto_codigo text, nombre_cientifico text, nombre_comun text,
                               talla text, centro_nombre text, cuenca_nombre text, procedencia text, fecha_ingreso date, despachado_en timestamptz,
                               cantidad integer, dias_aclimatacion numeric, dias_cuarentena numeric)
                LANGUAGE sql STABLE AS $$
                    WITH despachados AS (
                        SELECT m.lote_id, max(m.fecha) AS hasta, sum(m.cantidad)::integer AS cantidad
                        FROM movimientos_inventario m
                        JOIN pedidos_cliente_lineas pcl ON pcl.id = m.pedido_cliente_linea_id
                        WHERE m.tipo = 'despacho' AND pcl.pedido_id = p_pedido_id
                        GROUP BY m.lote_id),
                    ev AS (
                        SELECT m.lote_id, m.id,
                               CASE WHEN m.tipo = 'saldo_inicial' AND m.acuario_destino_id IS NULL
                                    THEN least(m.fecha, l.fecha_ingreso::timestamp AT TIME ZONE 'America/Bogota') ELSE m.fecha END AS t,
                               (CASE WHEN m.condicion_destino IS NOT NULL AND m.acuario_destino_id IS NULL THEN m.cantidad ELSE 0 END)
                                 - (CASE WHEN m.condicion_origen IS NOT NULL AND m.acuario_origen_id IS NULL THEN m.cantidad ELSE 0 END) AS d_acl,
                               (CASE WHEN m.condicion_destino = 'enfermo' THEN m.cantidad ELSE 0 END)
                                 - (CASE WHEN m.condicion_origen = 'enfermo' THEN m.cantidad ELSE 0 END) AS d_enf
                        FROM movimientos_inventario m
                        JOIN despachados d ON d.lote_id = m.lote_id
                        JOIN lotes l ON l.id = m.lote_id
                        WHERE m.fecha <= d.hasta),
                    serie AS (
                        SELECT lote_id, id, t, sum(d_acl) OVER w AS acl, sum(d_enf) OVER w AS enf, lead(t) OVER w AS t_sig
                        FROM ev
                        WINDOW w AS (PARTITION BY lote_id ORDER BY t, id ROWS UNBOUNDED PRECEDING)),
                    tiempos AS (
                        SELECT s.lote_id,
                               sum(extract(epoch FROM coalesce(s.t_sig, d.hasta) - s.t)) FILTER (WHERE s.acl > 0) / 86400 AS dias_acl,
                               sum(extract(epoch FROM coalesce(s.t_sig, d.hasta) - s.t)) FILTER (WHERE s.enf > 0) / 86400 AS dias_enf
                        FROM serie s JOIN despachados d ON d.lote_id = s.lote_id
                        GROUP BY s.lote_id)
                    SELECT l.id, l.codigo::text, p.id, p.codigo::text, p.nombre_cientifico::text, p.nombre_comun::text, p.talla_etiqueta::text,
                           ca.nombre::text, cu.nombre::text, ft.procedencia::text, l.fecha_ingreso, d.hasta, d.cantidad,
                           round(greatest(coalesce(t.dias_acl, 0), 0)::numeric, 1), round(greatest(coalesce(t.dias_enf, 0), 0)::numeric, 1)
                    FROM despachados d
                    JOIN lotes l ON l.id = d.lote_id
                    JOIN productos p ON p.id = l.producto_id
                    LEFT JOIN centros_acopio ca ON ca.id = l.centro_acopio_id
                    LEFT JOIN cuencas cu ON cu.id = ca.cuenca_id
                    LEFT JOIN fichas_tecnicas ft ON ft.producto_id = p.id
                    LEFT JOIN tiempos t ON t.lote_id = l.id
                    ORDER BY p.codigo, l.codigo;
                $$;

                -- Sanidad y alimentación de los lotes despachados en un pedido. Para cada lote se arman sus estancias por acuario (tramos en
                -- que tuvo saldo > 0 en ese acuario, hasta su último despacho en el pedido) y se toma lo registrado en ese acuario durante la
                -- estancia: medicamentos aplicados, fortalecimiento y rondas de alimentación. Se agrega la dieta de la especie (la del
                -- producto reemplaza la del grupo).
                CREATE FUNCTION fn_trazabilidad_pedido_sanidad(p_pedido_id uuid)
                RETURNS TABLE (lote_id uuid, clase text, fecha date, momento timestamptz, categoria text, nombre text, detalle text,
                               veces integer, cantidad numeric)
                LANGUAGE sql STABLE AS $$
                    WITH despachados AS (
                        SELECT m.lote_id, max(m.fecha) AS hasta
                        FROM movimientos_inventario m
                        JOIN pedidos_cliente_lineas pcl ON pcl.id = m.pedido_cliente_linea_id
                        WHERE m.tipo = 'despacho' AND pcl.pedido_id = p_pedido_id
                        GROUP BY m.lote_id),
                    ev AS (
                        SELECT m.lote_id, x.acuario_id, m.fecha AS t, m.id, x.delta
                        FROM movimientos_inventario m
                        JOIN despachados d ON d.lote_id = m.lote_id
                        CROSS JOIN LATERAL (VALUES (m.acuario_destino_id, m.cantidad), (m.acuario_origen_id, -m.cantidad)) AS x(acuario_id, delta)
                        WHERE x.acuario_id IS NOT NULL AND m.fecha <= d.hasta),
                    serie AS (
                        SELECT lote_id, acuario_id, t, sum(delta) OVER w AS saldo, lead(t) OVER w AS t_sig
                        FROM ev
                        WINDOW w AS (PARTITION BY lote_id, acuario_id ORDER BY t, id ROWS UNBOUNDED PRECEDING)),
                    estancias AS (
                        SELECT s.lote_id, s.acuario_id, s.t AS desde, coalesce(s.t_sig, d.hasta) AS hasta,
                               (s.t AT TIME ZONE 'America/Bogota')::date AS dia_desde,
                               (coalesce(s.t_sig, d.hasta) AT TIME ZONE 'America/Bogota')::date AS dia_hasta
                        FROM serie s JOIN despachados d ON d.lote_id = s.lote_id
                        WHERE s.saldo > 0),
                    medicacion AS (
                        SELECT DISTINCT ON (e.lote_id, ta.id) e.lote_id, ta.fecha, coalesce(pr.tipo, CASE WHEN t.motivo = 'profilaxis_llegada' THEN 'preventivo' ELSE 'tratamiento' END) AS tipo, md.nombre, md.principio_activo
                        FROM estancias e
                        JOIN tratamientos t ON t.acuario_id = e.acuario_id
                        JOIN tratamiento_aplicaciones ta ON ta.tratamiento_id = t.id
                        JOIN medicamentos md ON md.id = ta.medicamento_id
                        LEFT JOIN protocolos pr ON pr.id = t.protocolo_id
                        WHERE ta.estado = 'aplicada' AND ta.fecha BETWEEN e.dia_desde AND e.dia_hasta),
                    fortalecimiento AS (
                        SELECT DISTINCT ON (e.lote_id, rf.id) e.lote_id, rf.fecha, md.nombre, md.principio_activo
                        FROM estancias e
                        JOIN registros_fortalecimiento rf ON rf.acuario_id = e.acuario_id
                        JOIN planes_fortalecimiento pf ON pf.id = rf.plan_id
                        JOIN medicamentos md ON md.id = pf.medicamento_id
                        WHERE rf.fecha BETWEEN e.dia_desde AND e.dia_hasta),
                    alimentacion AS (
                        SELECT DISTINCT ON (e.lote_id, ra.id) e.lote_id, ra.fecha AS momento, al.tipo, al.nombre, ra.cantidad
                        FROM estancias e
                        JOIN registros_alimentacion ra ON ra.acuario_id = e.acuario_id
                        LEFT JOIN alimentos al ON al.id = ra.alimento_id
                        WHERE ra.fecha >= e.desde AND ra.fecha <= e.hasta),
                    especies AS (
                        SELECT d.lote_id, p.id AS producto_id, p.grupo_id,
                               EXISTS (SELECT 1 FROM dietas x WHERE x.producto_id = p.id) AS dieta_propia
                        FROM despachados d JOIN lotes l ON l.id = d.lote_id JOIN productos p ON p.id = l.producto_id),
                    dieta AS (
                        SELECT es.lote_id, al.tipo, al.nombre, di.veces_dia, di.cantidad_por100, di.nota
                        FROM especies es
                        JOIN dietas di ON (es.dieta_propia AND di.producto_id = es.producto_id)
                                       OR (NOT es.dieta_propia AND di.producto_id IS NULL AND di.grupo_id = es.grupo_id)
                        JOIN alimentos al ON al.id = di.alimento_id)
                    SELECT lote_id, 'medicacion', fecha, NULL::timestamptz, tipo::text, nombre::text, principio_activo::text, NULL::integer, NULL::numeric FROM medicacion
                    UNION ALL
                    SELECT lote_id, 'fortalecimiento', fecha, NULL, 'fortalecimiento', nombre::text, principio_activo::text, NULL, NULL FROM fortalecimiento
                    UNION ALL
                    SELECT lote_id, 'alimentacion', (momento AT TIME ZONE 'America/Bogota')::date, momento, tipo::text, coalesce(nombre, '')::text, NULL, NULL, cantidad FROM alimentacion
                    UNION ALL
                    SELECT lote_id, 'dieta', NULL, NULL, tipo::text, nombre::text, nota::text, veces_dia, cantidad_por100 FROM dieta
                    ORDER BY 1, 2, 3, 4;
                $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_embarque_envios_tipo",
                table: "embarque_envios");

            migrationBuilder.DropCheckConstraint(
                name: "ck_embarque_documentos_tipo",
                table: "embarque_documentos");

            migrationBuilder.AddCheckConstraint(
                name: "ck_embarque_envios_tipo",
                table: "embarque_envios",
                sql: "tipo_documento IN ('preinvoice', 'flete', 'orden_cargue', 'empaque', 'factura', 'nota_credito', 'balance', 'solicitud_aunap', 'packing_aduana', 'factura_aduana', 'trazabilidad')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_embarque_documentos_tipo",
                table: "embarque_documentos",
                sql: "tipo IN ('preinvoice', 'flete', 'orden_cargue', 'empaque', 'factura', 'nota_credito', 'balance', 'solicitud_aunap', 'packing_aduana', 'factura_aduana', 'trazabilidad')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_trazabilidad_pedido_sanidad(uuid); DROP FUNCTION IF EXISTS fn_trazabilidad_pedido_lotes(uuid);");

            migrationBuilder.DropCheckConstraint(
                name: "ck_embarque_envios_tipo",
                table: "embarque_envios");

            migrationBuilder.DropCheckConstraint(
                name: "ck_embarque_documentos_tipo",
                table: "embarque_documentos");

            migrationBuilder.AddCheckConstraint(
                name: "ck_embarque_envios_tipo",
                table: "embarque_envios",
                sql: "tipo_documento IN ('preinvoice', 'flete', 'orden_cargue', 'empaque', 'factura', 'nota_credito', 'balance', 'solicitud_aunap', 'packing_aduana', 'factura_aduana')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_embarque_documentos_tipo",
                table: "embarque_documentos",
                sql: "tipo IN ('preinvoice', 'flete', 'orden_cargue', 'empaque', 'factura', 'nota_credito', 'balance', 'solicitud_aunap', 'packing_aduana', 'factura_aduana')");
        }
    }
}
