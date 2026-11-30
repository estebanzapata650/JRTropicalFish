using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Cotizaciones de las oportunidades (con versiones; la aprobada crea la venta) y el listado de disponibilidad que se le
    /// envía al cliente: lo libre en bodega más lo que ofrecen los proveedores.
    /// </summary>
    public partial class FuncionesCotizaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_cotizaciones_listar(p_comercial_id uuid, p_oportunidad_id uuid)
                RETURNS TABLE (id uuid, codigo text, oportunidad_id uuid, oportunidad_codigo text, cliente_id uuid, cliente_nombre text,
                               cliente_email text, comercial_id uuid, comercial_nombre text, tipo_venta text, etapa text, version integer,
                               fecha date, valida_hasta date, moneda text, lista_precios_id uuid, lista_nombre text, estado text,
                               notas text, enviada_en timestamptz, respondida_en timestamptz, venta_id uuid, venta_codigo text,
                               lineas integer, peces integer, total numeric, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.id, c.codigo::text, o.id, o.codigo::text, cl.id, cl.nombre_empresa::text, cl.email::text, o.comercial_id,
                           u.nombre::text, o.tipo_venta::text, o.etapa::text, c.version, c.fecha, c.valida_hasta, c.moneda::text,
                           c.lista_precios_id, lp.nombre::text, c.estado::text, c.notas::text, c.enviada_en, c.respondida_en,
                           c.venta_id, v.codigo::text,
                           (SELECT count(*) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id)::integer,
                           coalesce((SELECT sum(l.cantidad) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0)::integer,
                           coalesce((SELECT sum(round(l.cantidad * l.precio, 2)) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0),
                           c.creado_en
                    FROM cotizaciones c
                    JOIN oportunidades o ON o.id = c.oportunidad_id
                    JOIN clientes cl ON cl.id = o.cliente_id
                    JOIN usuarios u ON u.id = o.comercial_id
                    LEFT JOIN listas_precios lp ON lp.id = c.lista_precios_id
                    LEFT JOIN ventas v ON v.id = c.venta_id
                    WHERE (p_comercial_id IS NULL OR o.comercial_id = p_comercial_id)
                      AND (p_oportunidad_id IS NULL OR c.oportunidad_id = p_oportunidad_id)
                    ORDER BY c.creado_en DESC;
                $$;

                CREATE FUNCTION fn_cotizacion_por_id(p_id uuid)
                RETURNS TABLE (id uuid, codigo text, oportunidad_id uuid, oportunidad_codigo text, cliente_id uuid, cliente_nombre text,
                               cliente_email text, comercial_id uuid, comercial_nombre text, tipo_venta text, etapa text, version integer,
                               fecha date, valida_hasta date, moneda text, lista_precios_id uuid, lista_nombre text, estado text,
                               notas text, enviada_en timestamptz, respondida_en timestamptz, venta_id uuid, venta_codigo text,
                               lineas integer, peces integer, total numeric, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.id, c.codigo::text, o.id, o.codigo::text, cl.id, cl.nombre_empresa::text, cl.email::text, o.comercial_id,
                           u.nombre::text, o.tipo_venta::text, o.etapa::text, c.version, c.fecha, c.valida_hasta, c.moneda::text,
                           c.lista_precios_id, lp.nombre::text, c.estado::text, c.notas::text, c.enviada_en, c.respondida_en,
                           c.venta_id, v.codigo::text,
                           (SELECT count(*) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id)::integer,
                           coalesce((SELECT sum(l.cantidad) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0)::integer,
                           coalesce((SELECT sum(round(l.cantidad * l.precio, 2)) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0),
                           c.creado_en
                    FROM cotizaciones c
                    JOIN oportunidades o ON o.id = c.oportunidad_id
                    JOIN clientes cl ON cl.id = o.cliente_id
                    JOIN usuarios u ON u.id = o.comercial_id
                    LEFT JOIN listas_precios lp ON lp.id = c.lista_precios_id
                    LEFT JOIN ventas v ON v.id = c.venta_id
                    WHERE c.id = p_id;
                $$;

                -- La cotización aprobada de una venta (para llenar los precios del pedido o del embarque).
                CREATE FUNCTION fn_cotizacion_por_venta(p_venta_id uuid)
                RETURNS TABLE (id uuid, codigo text, oportunidad_id uuid, oportunidad_codigo text, cliente_id uuid, cliente_nombre text,
                               cliente_email text, comercial_id uuid, comercial_nombre text, tipo_venta text, etapa text, version integer,
                               fecha date, valida_hasta date, moneda text, lista_precios_id uuid, lista_nombre text, estado text,
                               notas text, enviada_en timestamptz, respondida_en timestamptz, venta_id uuid, venta_codigo text,
                               lineas integer, peces integer, total numeric, creado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.id, c.codigo::text, o.id, o.codigo::text, cl.id, cl.nombre_empresa::text, cl.email::text, o.comercial_id,
                           u.nombre::text, o.tipo_venta::text, o.etapa::text, c.version, c.fecha, c.valida_hasta, c.moneda::text,
                           c.lista_precios_id, lp.nombre::text, c.estado::text, c.notas::text, c.enviada_en, c.respondida_en,
                           c.venta_id, v.codigo::text,
                           (SELECT count(*) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id)::integer,
                           coalesce((SELECT sum(l.cantidad) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0)::integer,
                           coalesce((SELECT sum(round(l.cantidad * l.precio, 2)) FROM cotizaciones_lineas l WHERE l.cotizacion_id = c.id), 0),
                           c.creado_en
                    FROM cotizaciones c
                    JOIN oportunidades o ON o.id = c.oportunidad_id
                    JOIN clientes cl ON cl.id = o.cliente_id
                    JOIN usuarios u ON u.id = o.comercial_id
                    LEFT JOIN listas_precios lp ON lp.id = c.lista_precios_id
                    LEFT JOIN ventas v ON v.id = c.venta_id
                    WHERE c.venta_id = p_venta_id AND c.estado = 'aprobada';
                $$;

                CREATE FUNCTION fn_cotizacion_lineas(p_cotizacion_id uuid)
                RETURNS TABLE (id uuid, orden integer, producto_id uuid, producto_codigo text, nombre_cientifico text, nombre_comun text,
                               nombre_espanol text, talla text, cantidad integer, precio numeric, nota text)
                LANGUAGE sql STABLE AS $$
                    SELECT l.id, l.orden, p.id, p.codigo::text, p.nombre_cientifico::text, p.nombre_comun::text, p.nombre_espanol::text,
                           CASE WHEN p.talla_min_cm IS NULL OR p.talla_max_cm IS NULL THEN p.talla_etiqueta::text
                                WHEN p.talla_min_cm = p.talla_max_cm THEN replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' cm'
                                ELSE replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' – '
                                     || replace(trim_scale(p.talla_max_cm)::text, '.', ',') || ' cm'
                           END,
                           l.cantidad, l.precio, l.nota::text
                    FROM cotizaciones_lineas l JOIN productos p ON p.id = l.producto_id
                    WHERE l.cotizacion_id = p_cotizacion_id
                    ORDER BY l.orden;
                $$;

                CREATE FUNCTION fn_cotizacion_siguiente_version(p_oportunidad_id uuid)
                RETURNS integer
                LANGUAGE sql STABLE AS $$
                    SELECT coalesce(max(version), 0) + 1 FROM cotizaciones WHERE oportunidad_id = p_oportunidad_id;
                $$;

                CREATE PROCEDURE sp_cotizacion_guardar(p_id uuid, p_es_nuevo boolean, p_codigo text, p_oportunidad_id uuid, p_version integer,
                                                       p_fecha date, p_valida_hasta date, p_moneda text, p_lista uuid, p_notas text,
                                                       p_lineas jsonb, p_fecha_registro timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF p_es_nuevo THEN
                        INSERT INTO cotizaciones (id, codigo, oportunidad_id, version, fecha, valida_hasta, moneda, lista_precios_id, estado,
                                                  notas, creado_en)
                        VALUES (p_id, p_codigo, p_oportunidad_id, p_version, p_fecha, p_valida_hasta, p_moneda, p_lista, 'borrador',
                                p_notas, p_fecha_registro);
                    ELSE
                        UPDATE cotizaciones SET fecha = p_fecha, valida_hasta = p_valida_hasta, moneda = p_moneda, lista_precios_id = p_lista,
                                                notas = p_notas, actualizado_en = p_fecha_registro
                        WHERE id = p_id AND estado = 'borrador';
                        IF NOT FOUND THEN
                            RAISE EXCEPTION 'La cotización ya no está en borrador.' USING ERRCODE = 'JR001';
                        END IF;
                    END IF;
                    DELETE FROM cotizaciones_lineas WHERE cotizacion_id = p_id;
                    INSERT INTO cotizaciones_lineas (id, cotizacion_id, orden, producto_id, cantidad, precio, nota)
                    SELECT (x->>'id')::uuid, p_id, (x->>'orden')::integer, (x->>'producto')::uuid, (x->>'cantidad')::integer,
                           (x->>'precio')::numeric, x->>'nota'
                    FROM jsonb_array_elements(p_lineas) AS x;
                END;
                $$;

                -- Cambio de estado "comparar y escribir" (JR001 si otro lo cambió). Al enviar una versión, las enviadas anteriores
                -- de la misma oportunidad quedan reemplazadas.
                CREATE PROCEDURE sp_cotizacion_estado(p_id uuid, p_esperado text, p_nuevo text, p_venta_id uuid, p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE
                    v_oportunidad uuid;
                BEGIN
                    UPDATE cotizaciones SET estado = p_nuevo, venta_id = coalesce(p_venta_id, venta_id),
                                            enviada_en = CASE WHEN p_nuevo = 'enviada' THEN p_fecha ELSE enviada_en END,
                                            respondida_en = CASE WHEN p_nuevo IN ('aprobada', 'rechazada') THEN p_fecha ELSE respondida_en END,
                                            actualizado_en = p_fecha
                    WHERE id = p_id AND estado = p_esperado
                    RETURNING oportunidad_id INTO v_oportunidad;
                    IF NOT FOUND THEN
                        RAISE EXCEPTION 'La cotización cambió mientras tanto.' USING ERRCODE = 'JR001';
                    END IF;
                    IF p_nuevo = 'enviada' THEN
                        UPDATE cotizaciones SET estado = 'reemplazada', actualizado_en = p_fecha
                        WHERE oportunidad_id = v_oportunidad AND id <> p_id AND estado = 'enviada';
                    END IF;
                END;
                $$;

                CREATE PROCEDURE sp_cotizacion_eliminar(p_id uuid)
                LANGUAGE plpgsql AS $$
                BEGIN
                    DELETE FROM cotizaciones WHERE id = p_id AND estado = 'borrador';
                    IF NOT FOUND THEN
                        RAISE EXCEPTION 'Solo se elimina una cotización en borrador.' USING ERRCODE = 'JR001';
                    END IF;
                END;
                $$;

                -- Listado de disponibilidad: por producto activo, lo sano en bodega (ubicado o en aclimatación) menos lo comprometido
                -- en pedidos confirmados o en preparación, y lo que ofrecen los proveedores en ofertas abiertas (por confirmar).
                -- Precio de la lista pedida. Solo productos con algo libre u ofrecido.
                CREATE FUNCTION fn_disponibilidad(p_lista uuid)
                RETURNS TABLE (producto_id uuid, producto_codigo text, grupo_nombre text, nombre_cientifico text, nombre_comun text,
                               nombre_espanol text, talla text, bolsa_min integer, bolsa_max integer, en_bodega integer, comprometido integer,
                               proveedores integer, precio numeric)
                LANGUAGE sql STABLE AS $$
                    WITH bodega AS (
                        SELECT lo.producto_id, sum(e.cantidad)::integer AS sano
                        FROM existencias e JOIN lotes lo ON lo.id = e.lote_id
                        WHERE e.condicion = 'sano' AND e.cantidad > 0
                        GROUP BY lo.producto_id
                    ), comprometido AS (
                        SELECT l.producto_id,
                               sum(greatest(l.cantidad - coalesce((SELECT sum(m.cantidad) FROM movimientos_inventario m
                                                                   WHERE m.pedido_cliente_linea_id = l.id AND m.tipo = 'despacho'), 0), 0))::integer AS pendiente
                        FROM pedidos_cliente_lineas l JOIN pedidos_cliente pc ON pc.id = l.pedido_id
                        WHERE pc.estado IN ('confirmado', 'en_preparacion')
                        GROUP BY l.producto_id
                    ), ofertas AS (
                        SELECT ol.producto_id, sum(ol.cantidad)::integer AS cantidad
                        FROM ofertas_proveedor_lineas ol JOIN ofertas_proveedor o ON o.id = ol.oferta_id
                        WHERE o.estado = 'abierta'
                        GROUP BY ol.producto_id
                    )
                    SELECT p.id, p.codigo::text, g.nombre::text, p.nombre_cientifico::text, p.nombre_comun::text, p.nombre_espanol::text,
                           CASE WHEN p.talla_min_cm IS NULL OR p.talla_max_cm IS NULL THEN p.talla_etiqueta::text
                                WHEN p.talla_min_cm = p.talla_max_cm THEN replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' cm'
                                ELSE replace(trim_scale(p.talla_min_cm)::text, '.', ',') || ' – '
                                     || replace(trim_scale(p.talla_max_cm)::text, '.', ',') || ' cm'
                           END,
                           p.bolsa_min, p.bolsa_max, coalesce(b.sano, 0), coalesce(c.pendiente, 0), coalesce(o.cantidad, 0),
                           (SELECT pp.precio FROM precios_producto pp WHERE pp.producto_id = p.id AND pp.lista_precios_id = p_lista)
                    FROM productos p
                    JOIN grupos_producto g ON g.id = p.grupo_id
                    LEFT JOIN bodega b ON b.producto_id = p.id
                    LEFT JOIN comprometido c ON c.producto_id = p.id
                    LEFT JOIN ofertas o ON o.producto_id = p.id
                    WHERE p.eliminado_en IS NULL AND p.activo
                      AND (coalesce(b.sano, 0) > coalesce(c.pendiente, 0) OR coalesce(o.cantidad, 0) > 0)
                    ORDER BY p.codigo;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var objeto in new[]
                     {
                         "FUNCTION fn_disponibilidad", "PROCEDURE sp_cotizacion_eliminar", "PROCEDURE sp_cotizacion_estado", "PROCEDURE sp_cotizacion_guardar", "FUNCTION fn_cotizacion_siguiente_version", "FUNCTION fn_cotizacion_lineas", "FUNCTION fn_cotizacion_por_venta", "FUNCTION fn_cotizacion_por_id", "FUNCTION fn_cotizaciones_listar",
                     })
            {
                var (tipo, nombre) = (objeto.Split(' ')[0], objeto.Split(' ')[1]);
                migrationBuilder.Sql($"DROP {tipo} IF EXISTS {nombre};");
            }
        }
    }
}
