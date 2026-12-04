using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Orden de cargue con el inventario a la vista: el empaque pasa a ser un tipo de bolsa (lista de Configuración) y los
    /// acuarios dejan de escribirse a mano (salen de las reservas de despacho). Funciones para ver, por especie del pedido,
    /// sus acuarios (sano libre, enfermo, en tratamiento, por ubicar, reservado) y lo que viene de proveedores. La tabla
    /// no tiene filas en uso: se borran las columnas de texto y se recrean en la misma migración las funciones que las usan.
    /// </summary>
    public partial class CargueTipoBolsa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP PROCEDURE IF EXISTS sp_embarque_cargue_guardar(uuid, jsonb, text, timestamptz);
                DROP FUNCTION IF EXISTS fn_embarque_cargue(uuid);
                """);

            migrationBuilder.DropColumn(
                name: "acuarios",
                table: "embarque_cargue");

            migrationBuilder.DropColumn(
                name: "empaque",
                table: "embarque_cargue");

            migrationBuilder.AddColumn<Guid>(
                name: "tipo_bolsa_id",
                table: "embarque_cargue",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_embarque_cargue_tipo_bolsa_id",
                table: "embarque_cargue",
                column: "tipo_bolsa_id");

            migrationBuilder.AddForeignKey(
                name: "fk_embarque_cargue_tipos_bolsa_tipo_bolsa_id",
                table: "embarque_cargue",
                column: "tipo_bolsa_id",
                principalTable: "tipos_bolsa",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                """
                CREATE FUNCTION fn_embarque_cargue(p_embarque_id uuid)
                RETURNS TABLE (producto_id uuid, orden integer, caja text, cajas numeric, tipo_bolsa_id uuid, tipo_bolsa text,
                               cantidad_bolsa text, nota text, actualizado_por text, actualizado_en timestamptz)
                LANGUAGE sql STABLE AS $$
                    SELECT c.producto_id, c.orden, c.caja::text, c.cajas, c.tipo_bolsa_id, b.nombre::text, c.cantidad_bolsa::text,
                           c.nota::text, c.actualizado_por::text, coalesce(c.actualizado_en, c.creado_en)
                    FROM embarque_cargue c
                    LEFT JOIN tipos_bolsa b ON b.id = c.tipo_bolsa_id
                    WHERE c.embarque_id = p_embarque_id
                    ORDER BY c.orden;
                $$;

                CREATE PROCEDURE sp_embarque_cargue_guardar(p_embarque_id uuid, p_filas jsonb, p_usuario text, p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM 1 FROM embarques WHERE id = p_embarque_id FOR UPDATE;
                    DELETE FROM embarque_cargue WHERE embarque_id = p_embarque_id;
                    INSERT INTO embarque_cargue (id, embarque_id, producto_id, orden, caja, cajas, tipo_bolsa_id, cantidad_bolsa,
                                                 nota, actualizado_por, creado_en, actualizado_en)
                    SELECT f.id, p_embarque_id, f.producto_id, f.orden, f.caja, f.cajas, f.tipo_bolsa_id, f.cantidad_bolsa,
                           f.nota, p_usuario, p_fecha, p_fecha
                    FROM jsonb_to_recordset(p_filas) AS f(id uuid, producto_id uuid, orden integer, caja text, cajas numeric,
                                                          tipo_bolsa_id uuid, cantidad_bolsa text, nota text);
                END;
                $$;

                -- Bolsa del estándar de empaque de cada especie del embarque (preinvoice + adiciones): punto de partida.
                CREATE FUNCTION fn_cargue_bolsas_estandar(p_embarque_id uuid)
                RETURNS TABLE (producto_id uuid, tipo_bolsa_id uuid, tipo_bolsa text)
                LANGUAGE sql STABLE AS $$
                    SELECT es.producto_id, b.id, b.nombre::text
                    FROM estandares_empaque es
                    JOIN tipos_bolsa b ON b.id = es.tipo_bolsa_id
                    WHERE es.producto_id IN (SELECT l.producto_id FROM embarque_lineas l WHERE l.embarque_id = p_embarque_id
                                             UNION
                                             SELECT a.producto_id FROM embarque_adiciones a WHERE a.embarque_id = p_embarque_id);
                $$;

                -- Existencias de las especies de un pedido de cliente por lote, acuario y condición, con lo reservado para la
                -- línea del pedido, lo reservado a otros pedidos y la fecha de liberación del acuario (no nula = en tratamiento
                -- o retiro). Sano primero, por ubicar al final; los lotes más antiguos primero (salen antes).
                CREATE FUNCTION fn_cargue_disponibilidad(p_pedido_id uuid, p_hoy date)
                RETURNS TABLE (producto_id uuid, linea_id uuid, lote_id uuid, lote_codigo text, acuario_id uuid, acuario_codigo text,
                               condicion text, cantidad integer, dias_en_bodega integer, reservado_este integer,
                               reservado_otros integer, liberacion date)
                LANGUAGE sql STABLE AS $$
                    WITH lineas AS (
                        SELECT DISTINCT ON (l.producto_id) l.id, l.producto_id
                        FROM pedidos_cliente_lineas l
                        WHERE l.pedido_id = p_pedido_id
                        ORDER BY l.producto_id, l.id)
                    SELECT li.producto_id, li.id, lo.id, lo.codigo::text, e.acuario_id, a.codigo::text, e.condicion::text, e.cantidad,
                           (p_hoy - lo.fecha_ingreso)::integer,
                           CASE WHEN e.condicion = 'sano' AND e.acuario_id IS NOT NULL THEN
                               coalesce((SELECT sum(r.cantidad) FROM reservas_despacho r
                                         WHERE r.pedido_cliente_linea_id = li.id AND r.lote_id = lo.id AND r.acuario_id = e.acuario_id), 0)
                           ELSE 0 END::integer,
                           CASE WHEN e.condicion = 'sano' AND e.acuario_id IS NOT NULL THEN fn_reservado(lo.id, e.acuario_id, li.id) ELSE 0 END,
                           CASE WHEN e.acuario_id IS NULL THEN NULL ELSE fn_acuario_liberacion(e.acuario_id, p_hoy) END
                    FROM lineas li
                    JOIN lotes lo ON lo.producto_id = li.producto_id
                    JOIN existencias e ON e.lote_id = lo.id
                    LEFT JOIN acuarios a ON a.id = e.acuario_id
                    WHERE e.cantidad > 0
                    ORDER BY li.producto_id, (e.condicion = 'sano') DESC, (e.acuario_id IS NULL), lo.fecha_ingreso, a.codigo;
                $$;

                -- Lo pendiente de llegar (pedidos a proveedor enviados, en tránsito o recibidos en parte) de las especies de
                -- un pedido de cliente.
                CREATE FUNCTION fn_cargue_en_camino(p_pedido_id uuid)
                RETURNS TABLE (producto_id uuid, pedido_codigo text, proveedor_nombre text, fecha_estimada_llegada date, estado text,
                               pendiente integer)
                LANGUAGE sql STABLE AS $$
                    WITH lineas AS (
                        SELECT pl.pedido_id, pl.producto_id, pl.cantidad,
                               coalesce((SELECT sum(rl.recibida) FROM recepciones_lineas rl WHERE rl.pedido_linea_id = pl.id), 0)::integer AS recibida
                        FROM pedidos_proveedor_lineas pl
                        WHERE pl.producto_id IN (SELECT l.producto_id FROM pedidos_cliente_lineas l WHERE l.pedido_id = p_pedido_id))
                    SELECT li.producto_id, pp.codigo::text, pv.nombre::text, pp.fecha_estimada_llegada, pp.estado::text,
                           (li.cantidad - li.recibida)::integer
                    FROM lineas li
                    JOIN pedidos_proveedor pp ON pp.id = li.pedido_id
                    JOIN proveedores pv ON pv.id = pp.proveedor_id
                    WHERE pp.estado IN ('enviado', 'en_transito', 'recibido_parcial') AND li.cantidad > li.recibida
                    ORDER BY coalesce(pp.fecha_estimada_llegada, pp.fecha), pp.codigo;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FUNCTION IF EXISTS fn_cargue_en_camino(uuid);
                DROP FUNCTION IF EXISTS fn_cargue_disponibilidad(uuid, date);
                DROP FUNCTION IF EXISTS fn_cargue_bolsas_estandar(uuid);
                DROP PROCEDURE IF EXISTS sp_embarque_cargue_guardar(uuid, jsonb, text, timestamptz);
                DROP FUNCTION IF EXISTS fn_embarque_cargue(uuid);
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_embarque_cargue_tipos_bolsa_tipo_bolsa_id",
                table: "embarque_cargue");

            migrationBuilder.DropIndex(
                name: "ix_embarque_cargue_tipo_bolsa_id",
                table: "embarque_cargue");

            migrationBuilder.DropColumn(
                name: "tipo_bolsa_id",
                table: "embarque_cargue");

            migrationBuilder.AddColumn<string>(
                name: "acuarios",
                table: "embarque_cargue",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "empaque",
                table: "embarque_cargue",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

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
    }
}
