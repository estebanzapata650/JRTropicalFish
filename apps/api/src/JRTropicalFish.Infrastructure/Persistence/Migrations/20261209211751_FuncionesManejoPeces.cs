using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Medicación en tres secciones, enfermedades, zonas de manejo y fortalecimiento (Sistema EXPRESS-5 del jefe de bodega).
    ///
    /// <para>
    /// Siembra, todo editable y nada aprobado: las tres zonas (Roja 60 h de ayuno pre-vuelo, Amarilla y Verde 48 h), la zona de
    /// los grupos que nombra EXPRESS-5 y la excepción Roja de <i>Pterophyllum altum</i> y <i>Panaque suttonorum</i>; las ocho
    /// enfermedades de los reportes AQUAVET con la pauta <b>tal como la escribió el veterinario</b> (vale solo para el grupo
    /// muestreado); los kits de color y los productos nuevos de EXPRESS-5 <b>sin dosis</b> (las fija el veterinario), y el
    /// protocolo PRT EXPRESS-5 en borrador.
    /// </para>
    ///
    /// <para>
    /// Recrea (DROP + CREATE, cambian el RETURNS TABLE o la firma) las funciones de medicamentos, protocolos, tratamientos,
    /// aplicaciones y existencias de sanidad. El orden de columnas = los records de <c>Application/Sanidad/SanidadModels.cs</c>.
    /// </para>
    /// </summary>
    public partial class FuncionesManejoPeces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP FUNCTION fn_medicamentos_listar();
                DROP PROCEDURE sp_medicamento_guardar;
                DROP FUNCTION fn_protocolos_listar();
                DROP PROCEDURE sp_protocolo_guardar;
                DROP FUNCTION fn_tratamientos_listar(uuid, boolean, date);
                DROP PROCEDURE sp_tratamiento_crear;
                DROP FUNCTION fn_aplicaciones_listar(uuid, date, date);
                DROP FUNCTION fn_sanidad_existencias();
                """);
            migrationBuilder.Sql(Medicamentos);
            migrationBuilder.Sql(Protocolos);
            migrationBuilder.Sql(Tratamientos);
            migrationBuilder.Sql(Zonas);
            migrationBuilder.Sql(Enfermedades);
            migrationBuilder.Sql(Fortalecimiento);
            migrationBuilder.Sql(Sembrar);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DELETE FROM protocolo_pasos WHERE protocolo_id = '0193f000-0000-7000-8000-000000000002';
                DELETE FROM protocolos WHERE id = '0193f000-0000-7000-8000-000000000002';
                DELETE FROM medicamentos m WHERE m.codigo IN ('AMONIO', 'HUMICO', 'EUGENOL', 'VITCB')
                    AND NOT EXISTS (SELECT 1 FROM tratamiento_aplicaciones x WHERE x.medicamento_id = m.id)
                    AND NOT EXISTS (SELECT 1 FROM protocolo_pasos x WHERE x.medicamento_id = m.id);
                UPDATE medicamentos SET dosis_cantidad = 1 WHERE dosis_cantidad IS NULL;

                DROP FUNCTION IF EXISTS fn_fortalecimiento_registros(date, date);
                DROP PROCEDURE IF EXISTS sp_fortalecimiento_registrar;
                DROP PROCEDURE IF EXISTS sp_plan_fortalecimiento_guardar;
                DROP FUNCTION IF EXISTS fn_planes_fortalecimiento_listar();
                DROP PROCEDURE IF EXISTS sp_enfermedad_guardar;
                DROP FUNCTION IF EXISTS fn_enfermedades_listar();
                DROP PROCEDURE IF EXISTS sp_producto_zona;
                DROP PROCEDURE IF EXISTS sp_grupo_zona;
                DROP FUNCTION IF EXISTS fn_zonas_asignacion();
                DROP PROCEDURE IF EXISTS sp_zona_guardar;
                DROP FUNCTION IF EXISTS fn_zonas_listar();

                DROP FUNCTION fn_medicamentos_listar();
                DROP PROCEDURE sp_medicamento_guardar;
                DROP FUNCTION fn_protocolos_listar();
                DROP PROCEDURE sp_protocolo_guardar;
                DROP FUNCTION fn_tratamientos_listar(uuid, boolean, date);
                DROP PROCEDURE sp_tratamiento_crear;
                DROP FUNCTION fn_aplicaciones_listar(uuid, date, date);
                DROP FUNCTION fn_sanidad_existencias();
                """);
            migrationBuilder.Sql(Originales);
        }

        private const string Medicamentos =
            """
            CREATE FUNCTION fn_medicamentos_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, principio_activo text, presentacion text, unidad text, tipo_dosis text,
                           dosis_cantidad numeric, dosis_maxima numeric, dosis_base numeric, exposicion_minutos integer,
                           requiere_ayuno boolean, dias_retiro integer, indicaciones text, contraindicaciones text, fuente text,
                           activo boolean, tipo_producto text, kit_color text, incompatibles_texto text)
            LANGUAGE sql STABLE AS $$
                SELECT m.id, m.codigo::text, m.nombre::text, m.principio_activo::text, m.presentacion::text, m.unidad::text,
                       m.tipo_dosis::text, m.dosis_cantidad, m.dosis_maxima, m.dosis_base, m.exposicion_minutos, m.requiere_ayuno,
                       m.dias_retiro, m.indicaciones::text, m.contraindicaciones::text, m.fuente::text, m.activo,
                       m.tipo_producto::text, m.kit_color::text,
                       (SELECT string_agg((CASE WHEN i.medicamento_id = m.id THEN i.incompatible_id ELSE i.medicamento_id END)::text, ',')
                                 FROM medicamentos_incompatibles i
                                 WHERE i.medicamento_id = m.id OR i.incompatible_id = m.id)
                FROM medicamentos m
                ORDER BY m.activo DESC, m.nombre;
            $$;

            CREATE PROCEDURE sp_medicamento_guardar(
                p_id uuid, p_es_nuevo boolean, p_codigo text, p_nombre text, p_principio_activo text, p_presentacion text,
                p_unidad text, p_tipo_dosis text, p_dosis_cantidad numeric, p_dosis_maxima numeric, p_dosis_base numeric,
                p_exposicion_minutos integer, p_requiere_ayuno boolean, p_dias_retiro integer, p_indicaciones text,
                p_contraindicaciones text, p_fuente text, p_activo boolean, p_incompatibles uuid[], p_tipo_producto text,
                p_kit_color text, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nuevo THEN
                    INSERT INTO medicamentos (id, codigo, nombre, principio_activo, presentacion, unidad, tipo_dosis, dosis_cantidad,
                                              dosis_maxima, dosis_base, exposicion_minutos, requiere_ayuno, dias_retiro, indicaciones,
                                              contraindicaciones, fuente, activo, tipo_producto, kit_color, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_principio_activo, p_presentacion, p_unidad, p_tipo_dosis, p_dosis_cantidad,
                            p_dosis_maxima, p_dosis_base, p_exposicion_minutos, p_requiere_ayuno, p_dias_retiro, p_indicaciones,
                            p_contraindicaciones, p_fuente, p_activo, p_tipo_producto, p_kit_color, p_fecha);
                ELSE
                    UPDATE medicamentos SET codigo = p_codigo, nombre = p_nombre, principio_activo = p_principio_activo,
                           presentacion = p_presentacion, unidad = p_unidad, tipo_dosis = p_tipo_dosis,
                           dosis_cantidad = p_dosis_cantidad, dosis_maxima = p_dosis_maxima, dosis_base = p_dosis_base,
                           exposicion_minutos = p_exposicion_minutos, requiere_ayuno = p_requiere_ayuno, dias_retiro = p_dias_retiro,
                           indicaciones = p_indicaciones, contraindicaciones = p_contraindicaciones, fuente = p_fuente,
                           activo = p_activo, tipo_producto = p_tipo_producto, kit_color = p_kit_color, actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;

                DELETE FROM medicamentos_incompatibles WHERE medicamento_id = p_id OR incompatible_id = p_id;
                INSERT INTO medicamentos_incompatibles (medicamento_id, incompatible_id)
                SELECT DISTINCT least(p_id, o), greatest(p_id, o)
                FROM unnest(coalesce(p_incompatibles, '{}')) AS o
                WHERE o <> p_id AND EXISTS (SELECT 1 FROM medicamentos WHERE id = o)
                ON CONFLICT DO NOTHING;
            END;
            $$;

            -- Un aditivo de empaque sin dosis (pendiente del veterinario) no se ofrece.
            CREATE OR REPLACE FUNCTION fn_empaque_aditivos()
            RETURNS TABLE (medicamento_id uuid, codigo text, nombre text, unidad text, dosis_cantidad numeric, dosis_base numeric,
                           costo_cop_unidad numeric, fuente text)
            LANGUAGE sql STABLE AS $$
                SELECT m.id, m.codigo::text, m.nombre::text, m.unidad::text, m.dosis_cantidad, m.dosis_base, c.costo_cop_unidad, m.fuente::text
                FROM medicamentos m LEFT JOIN empaque_costos_aditivo c ON c.medicamento_id = m.id
                WHERE m.activo AND m.tipo_dosis = 'por_volumen' AND m.dosis_cantidad IS NOT NULL
                ORDER BY m.nombre;
            $$;
            """;

        private const string Protocolos =
            """
            CREATE FUNCTION fn_protocolos_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, descripcion text, estado text, producto_id uuid, producto_codigo text,
                           grupo_id uuid, grupo_nombre text, centro_acopio_id uuid, centro_nombre text, cuenca_id uuid,
                           cuenca_nombre text, dias_cuarentena integer, ayuno_inicial_horas integer, aprobado_por text,
                           aprobado_en timestamptz, pasos integer, tipo text, zona_id uuid, zona_nombre text, enfermedad_id uuid,
                           enfermedad_nombre text)
            LANGUAGE sql STABLE AS $$
                SELECT pr.id, pr.codigo::text, pr.nombre::text, pr.descripcion::text, pr.estado::text, pr.producto_id, p.codigo::text,
                       pr.grupo_id, g.nombre::text, pr.centro_acopio_id, c.nombre::text, pr.cuenca_id, cu.nombre::text,
                       pr.dias_cuarentena, pr.ayuno_inicial_horas, u.nombre::text, pr.aprobado_en,
                       (SELECT count(*) FROM protocolo_pasos ps WHERE ps.protocolo_id = pr.id)::integer,
                       pr.tipo::text, pr.zona_id, z.nombre::text, pr.enfermedad_id, en.nombre::text
                FROM protocolos pr
                LEFT JOIN productos p ON p.id = pr.producto_id
                LEFT JOIN grupos_producto g ON g.id = pr.grupo_id
                LEFT JOIN centros_acopio c ON c.id = pr.centro_acopio_id
                LEFT JOIN cuencas cu ON cu.id = pr.cuenca_id
                LEFT JOIN usuarios u ON u.id = pr.aprobado_por_id
                LEFT JOIN zonas_manejo z ON z.id = pr.zona_id
                LEFT JOIN enfermedades en ON en.id = pr.enfermedad_id
                ORDER BY CASE pr.estado WHEN 'aprobado' THEN 0 WHEN 'borrador' THEN 1 ELSE 2 END, pr.codigo;
            $$;

            -- Editar un protocolo aprobado lo devuelve a borrador: hay que volver a aprobarlo.
            CREATE PROCEDURE sp_protocolo_guardar(
                p_id uuid, p_es_nuevo boolean, p_codigo text, p_nombre text, p_descripcion text, p_producto_id uuid, p_grupo_id uuid,
                p_centro_acopio_id uuid, p_cuenca_id uuid, p_dias_cuarentena integer, p_ayuno_inicial_horas integer,
                p_pasos jsonb, p_tipo text, p_zona_id uuid, p_enfermedad_id uuid, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nuevo THEN
                    INSERT INTO protocolos (id, codigo, nombre, descripcion, estado, producto_id, grupo_id, centro_acopio_id, cuenca_id,
                                            dias_cuarentena, ayuno_inicial_horas, tipo, zona_id, enfermedad_id, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_descripcion, 'borrador', p_producto_id, p_grupo_id, p_centro_acopio_id,
                            p_cuenca_id, p_dias_cuarentena, p_ayuno_inicial_horas, p_tipo, p_zona_id, p_enfermedad_id, p_fecha);
                ELSE
                    UPDATE protocolos SET nombre = p_nombre, descripcion = p_descripcion,
                           estado = CASE WHEN estado = 'aprobado' THEN 'borrador' ELSE estado END,
                           aprobado_por_id = CASE WHEN estado = 'aprobado' THEN NULL ELSE aprobado_por_id END,
                           aprobado_en = CASE WHEN estado = 'aprobado' THEN NULL ELSE aprobado_en END,
                           producto_id = p_producto_id, grupo_id = p_grupo_id, centro_acopio_id = p_centro_acopio_id,
                           cuenca_id = p_cuenca_id, dias_cuarentena = p_dias_cuarentena,
                           ayuno_inicial_horas = p_ayuno_inicial_horas, tipo = p_tipo, zona_id = p_zona_id,
                           enfermedad_id = p_enfermedad_id, actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;

                DELETE FROM protocolo_pasos WHERE protocolo_id = p_id;
                INSERT INTO protocolo_pasos (id, protocolo_id, dia, orden, accion, medicamento_id, porcentaje_agua, nota)
                SELECT (x->>'id')::uuid, p_id, (x->>'dia')::integer, (x->>'orden')::integer, x->>'accion',
                       (x->>'medicamento')::uuid, (x->>'agua')::integer, x->>'nota'
                FROM jsonb_array_elements(p_pasos) AS x;
            END;
            $$;
            """;

        private const string Tratamientos =
            """
            CREATE FUNCTION fn_tratamientos_listar(p_id uuid, p_solo_vigentes boolean, p_hoy date)
            RETURNS TABLE (id uuid, codigo text, acuario_id uuid, acuario_codigo text, protocolo_id uuid, protocolo_nombre text,
                           motivo text, diagnostico text, litros numeric, fecha_inicio date, fecha_fin date, fecha_liberacion date,
                           estado text, reporte_clave text, nota text, aplicaciones integer, registradas integer,
                           creado_por text, creado_en timestamptz, enfermedad_id uuid, enfermedad_nombre text)
            LANGUAGE sql STABLE AS $$
                SELECT t.id, t.codigo::text, t.acuario_id, a.codigo::text, t.protocolo_id, pr.nombre::text, t.motivo::text,
                       t.diagnostico::text, t.litros, t.fecha_inicio, t.fecha_fin, t.fecha_liberacion, t.estado::text,
                       t.reporte_clave::text, t.nota::text,
                       (SELECT count(*) FROM tratamiento_aplicaciones x WHERE x.tratamiento_id = t.id)::integer,
                       (SELECT count(*) FROM tratamiento_aplicaciones x WHERE x.tratamiento_id = t.id AND x.estado <> 'pendiente')::integer,
                       u.nombre::text, t.creado_en, t.enfermedad_id, en.nombre::text
                FROM tratamientos t
                JOIN acuarios a ON a.id = t.acuario_id
                LEFT JOIN protocolos pr ON pr.id = t.protocolo_id
                LEFT JOIN usuarios u ON u.id = t.creado_por_id
                LEFT JOIN enfermedades en ON en.id = t.enfermedad_id
                WHERE (p_id IS NULL OR t.id = p_id)
                  AND (NOT p_solo_vigentes OR t.estado = 'activo' OR (t.estado = 'terminado' AND t.fecha_liberacion > p_hoy))
                ORDER BY t.estado = 'activo' DESC, t.fecha_inicio DESC, t.codigo DESC;
            $$;

            -- Aplicaciones de un tratamiento, o de los tratamientos activos entre dos fechas (Mi día), con el kit de color.
            CREATE FUNCTION fn_aplicaciones_listar(p_tratamiento_id uuid, p_desde date, p_hasta date)
            RETURNS TABLE (id uuid, tratamiento_id uuid, tratamiento_codigo text, acuario_id uuid, acuario_codigo text, fecha date,
                           dia integer, dias_total integer, orden integer, accion text, medicamento_id uuid, medicamento_nombre text,
                           porcentaje_agua integer, cantidad_calculada numeric, cantidad_aplicada numeric, unidad text,
                           estado text, nota text, usuario_nombre text, registrado_en timestamptz, kit_color text)
            LANGUAGE sql STABLE AS $$
                SELECT x.id, t.id, t.codigo::text, a.id, a.codigo::text, x.fecha, x.dia, (t.fecha_fin - t.fecha_inicio + 1)::integer,
                       x.orden, x.accion::text, x.medicamento_id, m.nombre::text, x.porcentaje_agua, x.cantidad_calculada,
                       x.cantidad_aplicada, x.unidad::text, x.estado::text, x.nota::text, x.usuario_nombre::text, x.registrado_en,
                       m.kit_color::text
                FROM tratamiento_aplicaciones x
                JOIN tratamientos t ON t.id = x.tratamiento_id
                JOIN acuarios a ON a.id = t.acuario_id
                LEFT JOIN medicamentos m ON m.id = x.medicamento_id
                WHERE (p_tratamiento_id IS NOT NULL AND x.tratamiento_id = p_tratamiento_id)
                   OR (p_tratamiento_id IS NULL AND t.estado = 'activo' AND x.fecha BETWEEN p_desde AND p_hasta)
                ORDER BY x.fecha, a.codigo, x.orden;
            $$;

            CREATE PROCEDURE sp_tratamiento_crear(
                p_id uuid, p_codigo text, p_acuario_id uuid, p_protocolo_id uuid, p_motivo text, p_diagnostico text, p_litros numeric,
                p_fecha_inicio date, p_fecha_fin date, p_fecha_liberacion date, p_nota text, p_creado_por_id uuid,
                p_aplicaciones jsonb, p_enfermedad_id uuid, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM 1 FROM acuarios WHERE id = p_acuario_id AND activo FOR UPDATE;
                IF NOT FOUND THEN
                    RAISE EXCEPTION 'El acuario no existe o está inactivo.';
                END IF;

                INSERT INTO tratamientos (id, codigo, acuario_id, protocolo_id, motivo, diagnostico, litros, fecha_inicio, fecha_fin,
                                          fecha_liberacion, estado, nota, creado_por_id, enfermedad_id, creado_en)
                VALUES (p_id, p_codigo, p_acuario_id, p_protocolo_id, p_motivo, p_diagnostico, p_litros, p_fecha_inicio, p_fecha_fin,
                        p_fecha_liberacion, 'activo', p_nota, p_creado_por_id, p_enfermedad_id, p_fecha);

                INSERT INTO tratamiento_aplicaciones (id, tratamiento_id, fecha, dia, orden, accion, medicamento_id, porcentaje_agua,
                                                      cantidad_calculada, unidad, estado, nota)
                SELECT gen_random_uuid(), p_id, (x->>'fecha')::date, (x->>'dia')::integer, (x->>'orden')::integer, x->>'accion',
                       (x->>'medicamento')::uuid, (x->>'agua')::integer, (x->>'cantidad')::numeric, x->>'unidad', 'pendiente',
                       x->>'nota'
                FROM jsonb_array_elements(p_aplicaciones) AS x;
            END;
            $$;

            -- Existencias con stock y la zona efectiva de cada especie: la propia del producto o, si no tiene, la de su grupo.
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
            """;

        private const string Zonas =
            """
            CREATE FUNCTION fn_zonas_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, color text, horas_ayuno_vuelo integer, temperatura_min numeric,
                           temperatura_max numeric, ph_min numeric, ph_max numeric, descripcion text, activo boolean, grupos integer,
                           productos integer)
            LANGUAGE sql STABLE AS $$
                SELECT z.id, z.codigo::text, z.nombre::text, z.color::text, z.horas_ayuno_vuelo, z.temperatura_min, z.temperatura_max,
                       z.ph_min, z.ph_max, z.descripcion::text, z.activo,
                       (SELECT count(*) FROM grupos_producto g WHERE g.zona_id = z.id AND g.eliminado_en IS NULL)::integer,
                       (SELECT count(*) FROM productos p WHERE p.zona_id = z.id AND p.eliminado_en IS NULL)::integer
                FROM zonas_manejo z
                ORDER BY z.activo DESC, CASE z.color WHEN 'roja' THEN 0 WHEN 'amarilla' THEN 1 ELSE 2 END, z.codigo;
            $$;

            CREATE PROCEDURE sp_zona_guardar(p_id uuid, p_es_nueva boolean, p_codigo text, p_nombre text, p_color text,
                                             p_horas integer, p_temperatura_min numeric, p_temperatura_max numeric, p_ph_min numeric,
                                             p_ph_max numeric, p_descripcion text, p_activo boolean, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nueva THEN
                    INSERT INTO zonas_manejo (id, codigo, nombre, color, horas_ayuno_vuelo, temperatura_min, temperatura_max, ph_min,
                                              ph_max, descripcion, activo, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_color, p_horas, p_temperatura_min, p_temperatura_max, p_ph_min, p_ph_max,
                            p_descripcion, p_activo, p_fecha);
                ELSE
                    UPDATE zonas_manejo SET codigo = p_codigo, nombre = p_nombre, color = p_color, horas_ayuno_vuelo = p_horas,
                           temperatura_min = p_temperatura_min, temperatura_max = p_temperatura_max, ph_min = p_ph_min,
                           ph_max = p_ph_max, descripcion = p_descripcion, activo = p_activo, actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;
            END;
            $$;

            -- Grupos activos (con o sin zona) y especies con zona propia (excepción a la de su grupo).
            CREATE FUNCTION fn_zonas_asignacion()
            RETURNS TABLE (tipo text, id uuid, codigo text, nombre text, grupo_nombre text, zona_id uuid, zona_nombre text, zona_color text)
            LANGUAGE sql STABLE AS $$
                SELECT 'grupo', g.id, g.codigo::text, g.nombre::text, NULL::text, g.zona_id, z.nombre::text, z.color::text
                FROM grupos_producto g LEFT JOIN zonas_manejo z ON z.id = g.zona_id
                WHERE g.eliminado_en IS NULL AND g.activo
                UNION ALL
                SELECT 'producto', p.id, p.codigo::text, p.nombre_cientifico::text, g.nombre::text, p.zona_id, z.nombre::text, z.color::text
                FROM productos p JOIN grupos_producto g ON g.id = p.grupo_id JOIN zonas_manejo z ON z.id = p.zona_id
                WHERE p.eliminado_en IS NULL
                ORDER BY 1, 3;
            $$;

            CREATE PROCEDURE sp_grupo_zona(p_grupo_id uuid, p_zona_id uuid, p_fecha timestamptz)
            LANGUAGE sql AS $$
                UPDATE grupos_producto SET zona_id = p_zona_id, actualizado_en = p_fecha WHERE id = p_grupo_id;
            $$;

            CREATE PROCEDURE sp_producto_zona(p_producto_id uuid, p_zona_id uuid, p_fecha timestamptz)
            LANGUAGE sql AS $$
                UPDATE productos SET zona_id = p_zona_id, actualizado_en = p_fecha WHERE id = p_producto_id;
            $$;
            """;

        private const string Enfermedades =
            """
            CREATE FUNCTION fn_enfermedades_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, agente text, tipo text, organos text, signos text, fuente text, nota text,
                           activo boolean, medicamentos_json text)
            LANGUAGE sql STABLE AS $$
                SELECT e.id, e.codigo::text, e.nombre::text, e.agente::text, e.tipo::text, e.organos::text, e.signos::text,
                       e.fuente::text, e.nota::text, e.activo,
                       (SELECT jsonb_agg(jsonb_build_object('medicamentoId', m.id, 'codigo', m.codigo, 'nombre', m.nombre,
                                                            'pauta', em.pauta, 'fuente', em.fuente) ORDER BY m.nombre)::text
                        FROM enfermedad_medicamentos em JOIN medicamentos m ON m.id = em.medicamento_id
                        WHERE em.enfermedad_id = e.id)
                FROM enfermedades e
                ORDER BY e.activo DESC, e.nombre;
            $$;

            CREATE PROCEDURE sp_enfermedad_guardar(p_id uuid, p_es_nueva boolean, p_codigo text, p_nombre text, p_agente text,
                                                   p_tipo text, p_organos text, p_signos text, p_fuente text, p_nota text,
                                                   p_activo boolean, p_medicamentos jsonb, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nueva THEN
                    INSERT INTO enfermedades (id, codigo, nombre, agente, tipo, organos, signos, fuente, nota, activo, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_agente, p_tipo, p_organos, p_signos, p_fuente, p_nota, p_activo, p_fecha);
                ELSE
                    UPDATE enfermedades SET codigo = p_codigo, nombre = p_nombre, agente = p_agente, tipo = p_tipo,
                           organos = p_organos, signos = p_signos, fuente = p_fuente, nota = p_nota, activo = p_activo,
                           actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;

                DELETE FROM enfermedad_medicamentos WHERE enfermedad_id = p_id;
                INSERT INTO enfermedad_medicamentos (enfermedad_id, medicamento_id, pauta, fuente)
                SELECT p_id, (x->>'medicamento')::uuid, x->>'pauta', x->>'fuente'
                FROM jsonb_array_elements(p_medicamentos) AS x;
            END;
            $$;
            """;

        private const string Fortalecimiento =
            """
            CREATE FUNCTION fn_planes_fortalecimiento_listar()
            RETURNS TABLE (id uuid, zona_id uuid, zona_nombre text, grupo_id uuid, grupo_nombre text, producto_id uuid,
                           producto_codigo text, producto_nombre text, medicamento_id uuid, medicamento_nombre text, tipo_producto text,
                           via text, cada_dias integer, nota text, activo boolean)
            LANGUAGE sql STABLE AS $$
                SELECT pf.id, pf.zona_id, z.nombre::text, pf.grupo_id, g.nombre::text, pf.producto_id, p.codigo::text,
                       p.nombre_cientifico::text, pf.medicamento_id, m.nombre::text, m.tipo_producto::text, pf.via::text, pf.cada_dias,
                       pf.nota::text, pf.activo
                FROM planes_fortalecimiento pf
                JOIN medicamentos m ON m.id = pf.medicamento_id
                LEFT JOIN zonas_manejo z ON z.id = pf.zona_id
                LEFT JOIN grupos_producto g ON g.id = pf.grupo_id
                LEFT JOIN productos p ON p.id = pf.producto_id
                ORDER BY pf.activo DESC, coalesce(z.nombre, g.nombre, p.codigo), m.nombre;
            $$;

            CREATE PROCEDURE sp_plan_fortalecimiento_guardar(p_id uuid, p_es_nuevo boolean, p_zona_id uuid, p_grupo_id uuid,
                                                             p_producto_id uuid, p_medicamento_id uuid, p_via text, p_cada_dias integer,
                                                             p_nota text, p_activo boolean, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nuevo THEN
                    INSERT INTO planes_fortalecimiento (id, zona_id, grupo_id, producto_id, medicamento_id, via, cada_dias, nota, activo,
                                                        creado_en)
                    VALUES (p_id, p_zona_id, p_grupo_id, p_producto_id, p_medicamento_id, p_via, p_cada_dias, p_nota, p_activo, p_fecha);
                ELSE
                    UPDATE planes_fortalecimiento SET zona_id = p_zona_id, grupo_id = p_grupo_id, producto_id = p_producto_id,
                           medicamento_id = p_medicamento_id, via = p_via, cada_dias = p_cada_dias, nota = p_nota, activo = p_activo,
                           actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;
            END;
            $$;

            CREATE FUNCTION fn_fortalecimiento_registros(p_desde date, p_hasta date)
            RETURNS TABLE (acuario_id uuid, plan_id uuid, fecha date, usuario_nombre text, registrado_en timestamptz)
            LANGUAGE sql STABLE AS $$
                SELECT r.acuario_id, r.plan_id, r.fecha, r.usuario_nombre::text, r.registrado_en
                FROM registros_fortalecimiento r
                WHERE r.fecha BETWEEN p_desde AND p_hasta;
            $$;

            CREATE PROCEDURE sp_fortalecimiento_registrar(p_acuario_id uuid, p_plan_id uuid, p_dia date, p_usuario_id uuid,
                                                          p_usuario_nombre text, p_fecha timestamptz)
            LANGUAGE sql AS $$
                INSERT INTO registros_fortalecimiento (id, acuario_id, plan_id, fecha, usuario_id, usuario_nombre, registrado_en)
                VALUES (gen_random_uuid(), p_acuario_id, p_plan_id, p_dia, p_usuario_id, p_usuario_nombre, p_fecha)
                ON CONFLICT (acuario_id, plan_id, fecha) DO NOTHING;
            $$;
            """;

        /// <summary>
        /// Siembra idempotente. Las pautas son las de los reportes AQUAVET copiadas tal cual (incluidas sus abreviaturas); los
        /// productos de EXPRESS-5 quedan sin dosis y el protocolo, en borrador: el veterinario los completa y aprueba.
        /// </summary>
        private const string Sembrar =
            """
            INSERT INTO zonas_manejo (id, codigo, nombre, color, horas_ayuno_vuelo, temperatura_min, temperatura_max, ph_min, ph_max,
                                      descripcion, activo, creado_en)
            VALUES
                (gen_random_uuid(), 'ROJA', 'Zona Roja', 'roja', 60, 28, 29, 5.5, 6.2,
                 'Alta sensibilidad (EXPRESS-5): Altum, Panaque suttonorum y rayas. Ayuno pre-vuelo más largo (48-60 h); aguas '
                 || 'negras con ácidos húmicos/almendro (Kit Café).', true, now()),
                (gen_random_uuid(), 'AMARILLA', 'Zona Amarilla', 'amarilla', 48, 27, 28, 6.2, 6.8,
                 'Sensibilidad media (EXPRESS-5): Corydoras, tetras y cíclidos.', true, now()),
                (gen_random_uuid(), 'VERDE', 'Zona Verde', 'verde', 48, 27, 28, 6.2, 6.8,
                 'Resistentes (EXPRESS-5): bagres y plecos comunes.', true, now())
            ON CONFLICT (codigo) DO NOTHING;

            UPDATE grupos_producto g SET zona_id = z.id
            FROM (VALUES ('PT', 'ROJA'), ('CO', 'AMARILLA'), ('TE', 'AMARILLA'), ('CC', 'AMARILLA'), ('AP', 'AMARILLA'),
                         ('CF', 'VERDE'), ('LO', 'VERDE')) AS v(grupo, zona)
            JOIN zonas_manejo z ON z.codigo = v.zona
            WHERE g.codigo = v.grupo AND g.eliminado_en IS NULL AND g.zona_id IS NULL;

            UPDATE productos p SET zona_id = (SELECT id FROM zonas_manejo WHERE codigo = 'ROJA')
            WHERE p.eliminado_en IS NULL AND p.zona_id IS NULL
              AND (p.nombre_cientifico ILIKE 'Pterophyllum altum%' OR p.nombre_cientifico ILIKE '%suttonorum%');

            UPDATE medicamentos m SET kit_color = v.kit
            FROM (VALUES ('PRAZI', 'amarillo'), ('FMC', 'naranja'), ('METRO', 'morado')) AS v(codigo, kit)
            WHERE m.codigo = v.codigo AND m.kit_color IS NULL;

            INSERT INTO medicamentos (id, codigo, nombre, principio_activo, presentacion, unidad, tipo_dosis, dosis_cantidad, dosis_maxima,
                                      dosis_base, exposicion_minutos, requiere_ayuno, dias_retiro, indicaciones, contraindicaciones, fuente,
                                      activo, tipo_producto, kit_color, creado_en)
            SELECT gen_random_uuid(), v.codigo, v.nombre, NULL, NULL, v.unidad, v.tipo, NULL, NULL, 100, NULL, false, 0, v.indicaciones,
                   NULL, 'EXPRESS-5 (jefe de bodega), dosis pendiente del veterinario', true, v.producto, v.kit, now()
            FROM (VALUES
                ('AMONIO', 'Secuestrador de amoníaco', 'ml', 'por_volumen', 'acondicionador', 'azul',
                 'Al abrir la bolsa en la recepción (EXPRESS-5, Kit Azul).'),
                ('HUMICO', 'Ácidos húmicos / almendro', 'ml', 'por_volumen', 'acondicionador', 'cafe',
                 'Zona Roja: aguas negras hasta lograr tono té suave; también en el empaque del Altum (EXPRESS-5, Kit Café).'),
                ('EUGENOL', 'Eugenol (aceite de clavo)', 'gotas', 'por_volumen', 'sedante', 'blanco',
                 'Sedante en el empaque (EXPRESS-5, Kit Blanco, gotero para bolsas de Panaque).'),
                ('VITCB', 'Vitamina C + complejo B', 'ml', 'por_alimento', 'vitamina', NULL,
                 'Remojar el alimento 5 minutos antes de dar (EXPRESS-5, línea C).')
            ) AS v(codigo, nombre, unidad, tipo, producto, kit, indicaciones)
            ON CONFLICT (codigo) DO NOTHING;

            INSERT INTO enfermedades (id, codigo, nombre, agente, tipo, organos, signos, fuente, nota, activo, creado_en)
            VALUES
                (gen_random_uuid(), 'CAMALLANUS', 'Camallanus', 'Camallanus cotti (nematodo)', 'parasito_interno',
                 'Intestino, estómago, ano/recto',
                 'Nematodos adultos en intestino y ano; inflamación del colon, petequias; pérdida de condición corporal y gastroenteritis.',
                 'AQUAVET · Corydoras y P. altum, 15 y 28 ene 2026', NULL, true, now()),
                (gen_random_uuid(), 'CLINOSTOMUM', 'Clinostomum (trematodo enquistado)', 'Clinostomum complanatum (trematodo, larva enquistada)',
                 'parasito_interno', 'Piel, aletas, branquias, sistema digestivo',
                 'Lesiones vesiculares o quistes en el cuerpo y entre los radios de las aletas; huevos y larvas enquistadas.',
                 'AQUAVET · Corydoras y P. altum, ene 2026', 'Los peces son hospedadores intermediarios del ciclo del parásito.', true, now()),
                (gen_random_uuid(), 'HEXAMITA', 'Hexamita / Spironucleus', 'Spironucleus vortens (protozoario)', 'parasito_interno',
                 'Intestino (materia fecal)',
                 'Materia fecal acuosa, color marrón-naranja, con mucus; adelgazamiento, lesiones en aletas y ojos.',
                 'AQUAVET · Heros, 15 y 22 ene 2026', NULL, true, now()),
                (gen_random_uuid(), 'OODINIUM', 'Oodinium (Piscinoodinium)', 'Piscinoodinium pillulare (protozoario, trofonte)',
                 'parasito_externo', 'Branquias',
                 'Branquias pálidas (anemia), dificultad respiratoria, comportamiento anormal y alta mortalidad.',
                 'AQUAVET · Albina 22 ene, Punto oro 28 ene, Otocinclus 22 feb y Cucha/Pia 18 feb 2026', NULL, true, now()),
                (gen_random_uuid(), 'EPISTYLIS', 'Epistylis', 'Epistylis plicatilis (protozoario)', 'parasito_externo', 'Mucosa, piel',
                 'Se instala sobre mucosa previamente afectada; estrés agudo e inmunosupresión.',
                 'AQUAVET · Heros, ene 2026 (archivo «222.01.26»)',
                 'El reporte titula el tratamiento «PARA SPIRONUCLEUS V.», pero el diagnóstico es Epistylis: confirmar con el veterinario.',
                 true, now()),
                (gen_random_uuid(), 'ICHTHYOBODO', 'Ichthyobodo (Costia)', 'Ichthyobodo necator (protozoario)', 'parasito_externo',
                 'Mucosa, piel', 'Lesiones en mucosa y piel que no cicatrizan.',
                 'AQUAVET · Panaque royal, 28 ene 2026', NULL, true, now()),
                (gen_random_uuid(), 'PARSPINA', 'Parspina (trematodo externo)', 'Trematodo externo («parspina» en el reporte)',
                 'parasito_externo', 'Piel, mucosa',
                 'Quistes blanquecinos y exceso de mucus opaco.',
                 'AQUAVET · Cucha/Pia, 18 feb 2026', 'Nombre tal como lo escribió el reporte; confirmar el agente con el veterinario.',
                 true, now()),
                (gen_random_uuid(), 'BACTERIAS', 'Bacterias (cocos y espiroquetas)', 'Bacterias cocos y espiroquetas', 'bacteria',
                 'Mucosa, piel',
                 'Exceso de mucus y pérdida de mucus en zonas aleatorias, tras lesiones de captura, manipulación y transporte.',
                 'AQUAVET · Panaque ojo azul, 18 feb 2026', NULL, true, now())
            ON CONFLICT (codigo) DO NOTHING;

            INSERT INTO enfermedad_medicamentos (enfermedad_id, medicamento_id, pauta, fuente)
            SELECT e.id, m.id, v.pauta, v.fuente
            FROM (VALUES
                ('CAMALLANUS', 'LEV15', 'Levamisol: 100mg/100 lt, baño de inmersión prolongado de 24 a 48 horas y repetir a los 15 dias. Levamisol 15% : 0.6 mL / 100 Lt.', 'AQUAVET · Corydoras, 15 ene 2026'),
                ('CAMALLANUS', 'FENLAK', 'Febendazole: 200mg /100lt baño de inmersión prolongado por 24 horas y repetir a los 15 dias. Fenlak : 2mL/ 100Lt.', 'AQUAVET · Corydoras, 15 ene 2026'),
                ('CAMALLANUS', 'MEBEN', 'Mebendazol: 200mg/ 100 gr de alimento por 7 dias.', 'AQUAVET · Corydoras, 15 ene 2026'),
                ('CLINOSTOMUM', 'PRAZI', 'Prazicuantel: 250mg/100 lt, baño de inmersión prolongado de 24 y repetir a los 15 dias.', 'AQUAVET · Corydoras, 15 ene 2026'),
                ('HEXAMITA', 'METRO', 'Metronidazol : 500mg/80 lt, baño de inmersión prolongado de 72 horas, con cambio de agua y medicación cada 24 horas y repetir a los 15 dias.', 'AQUAVET · Heros, 15 ene 2026'),
                ('OODINIUM', 'CUSO4', 'Sulfato de cobre : 0.1mg/Lt cada 24 horas , por 6 a 12 dias , con cambio de agua diario del 50%.', 'AQUAVET · Albina, 22 ene 2026'),
                ('OODINIUM', 'CUPRA', 'Cupramine : 1 mL / 80 Lt Y REPEIR 48 HORAS DESPUES , DEJAR PASAR OTRAS 48 HORAS Y CAMBIAR EL 80% DEL AGUA. (Cucha/Pia: 10 gotas/40lt , repetir a las 48 horas.)', 'AQUAVET · Albina 22 ene y Cucha/Pia 18 feb 2026'),
                ('OODINIUM', 'ACRIF', 'ACRIFLAVINA : 2.5 a 5 mg/Lt de 30 a 60 minutos. APLICAR EL MEDICAMENTO EN LA NOCHE O TAPAR EL ACUARIO.', 'AQUAVET · Albina, 22 ene 2026'),
                ('EPISTYLIS', 'FMC', 'FMC : 3.8mL/ 80 Lt dia de por medio , por 5 aplicaciones, manteniendo fuerte aireación.', 'AQUAVET · Heros, ene 2026'),
                ('EPISTYLIS', 'KMNO4', 'Permanganato de potasio : 1gr/100Lt por 15 minutos.', 'AQUAVET · Heros, ene 2026'),
                ('EPISTYLIS', 'SAL', 'Sal marina : 4gr/Lt.', 'AQUAVET · Heros, ene 2026'),
                ('ICHTHYOBODO', 'KMNO4', 'PERMANGANATO DE POTASIO : 1GR / 100LT / 1 HORA Y REPETIR A LOS 7 DIAS.', 'AQUAVET · Panaque royal, 28 ene 2026'),
                ('ICHTHYOBODO', 'SAL', 'SAL MARINA : 7 A 10 GR /LT / 20 MINUTOS.', 'AQUAVET · Panaque royal, 28 ene 2026'),
                ('PARSPINA', 'PRAZI', 'Prazicuantel : 500mg/100lt , repetir a los 7 dias.', 'AQUAVET · Cucha/Pia, 18 feb 2026'),
                ('PARSPINA', 'CUPRA', 'Cupramine :10 gotas/40lt , repetir a las 48 horas.', 'AQUAVET · Cucha/Pia, 18 feb 2026'),
                ('BACTERIAS', 'SULFA', 'SULFA: 250mg/100lt /24 horas realizar tratamiento por 3 a 5 dias.', 'AQUAVET · Panaque ojo azul, 18 feb 2026'),
                ('BACTERIAS', 'STRESS', 'Stress guard : 5 ml/ 40lt.', 'AQUAVET · Panaque ojo azul, 18 feb 2026')
            ) AS v(enfermedad, medicamento, pauta, fuente)
            JOIN enfermedades e ON e.codigo = v.enfermedad
            JOIN medicamentos m ON m.codigo = v.medicamento
            ON CONFLICT DO NOTHING;

            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM protocolos WHERE id = '0193f000-0000-7000-8000-000000000002') THEN
                    INSERT INTO protocolos (id, codigo, nombre, descripcion, estado, tipo, dias_cuarentena, ayuno_inicial_horas, creado_en)
                    VALUES ('0193f000-0000-7000-8000-000000000002', fn_siguiente_consecutivo('PRT'), 'EXPRESS-5 (5 días)',
                            'Borrador con el cronograma del Sistema EXPRESS-5 del jefe de bodega para bajar el DOA. Sin dosis: '
                            || 'EXPRESS-5 indica «1 medida» por kit; el veterinario fija las dosis (Medicamentos) y aprueba. Los productos '
                            || 'sin dosis (secuestrador de amoníaco, ácidos húmicos, eugenol) van como observación.',
                            'borrador', 'preventivo', 5, 24, now());

                    INSERT INTO protocolo_pasos (id, protocolo_id, dia, orden, accion, medicamento_id, porcentaje_agua, nota)
                    SELECT gen_random_uuid(), '0193f000-0000-7000-8000-000000000002', v.dia, v.orden, v.accion,
                           (SELECT id FROM medicamentos WHERE codigo = v.medicamento), v.agua, v.nota
                    FROM (VALUES
                        (1, 1, 'observacion', NULL, NULL::integer, 'Recepción: al abrir la bolsa, Kit Azul (secuestrador de amoníaco). Zona Roja: Kit Café (ácidos húmicos).'),
                        (1, 2, 'ayuno', NULL, NULL, 'Sin alimento el día de llegada.'),
                        (1, 3, 'medicar', 'PRAZI', NULL, 'Profilaxis 1: Kit Amarillo (externo) o Kit Naranja (FMC) según la zona.'),
                        (2, 1, 'medicar', 'METRO', NULL, 'Profilaxis 2: Kit Morado (interno). Sifoneo suave de fondo.'),
                        (3, 1, 'observacion', NULL, NULL, 'Recuperación: iniciar la ración según la línea (A carnívoros, B xilófagos, C columna).'),
                        (4, 1, 'cambio_agua', NULL, 30, 'Cambio de agua 30 % (misma temperatura y pH).'),
                        (5, 1, 'medicar', 'PRAZI', NULL, 'Profilaxis 3: segundo pulso Kit Amarillo.'),
                        (5, 2, 'ayuno', NULL, NULL, 'Pre-embarque: ayuno total. La regla firme del sistema es 48 h antes del vuelo (60 h en Zona Roja).')
                    ) AS v(dia, orden, accion, medicamento, agua, nota);
                END IF;
            END;
            $$;
            """;

        /// <summary>Definiciones anteriores (FuncionesSanidad y FuncionesEmpaque) para revertir.</summary>
        private const string Originales =
            """
            CREATE FUNCTION fn_medicamentos_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, principio_activo text, presentacion text, unidad text, tipo_dosis text,
                           dosis_cantidad numeric, dosis_maxima numeric, dosis_base numeric, exposicion_minutos integer,
                           requiere_ayuno boolean, dias_retiro integer, indicaciones text, contraindicaciones text, fuente text,
                           activo boolean, incompatibles_texto text)
            LANGUAGE sql STABLE AS $$
                SELECT m.id, m.codigo::text, m.nombre::text, m.principio_activo::text, m.presentacion::text, m.unidad::text,
                       m.tipo_dosis::text, m.dosis_cantidad, m.dosis_maxima, m.dosis_base, m.exposicion_minutos, m.requiere_ayuno,
                       m.dias_retiro, m.indicaciones::text, m.contraindicaciones::text, m.fuente::text, m.activo,
                       (SELECT string_agg((CASE WHEN i.medicamento_id = m.id THEN i.incompatible_id ELSE i.medicamento_id END)::text, ',')
                                 FROM medicamentos_incompatibles i
                                 WHERE i.medicamento_id = m.id OR i.incompatible_id = m.id)
                FROM medicamentos m
                ORDER BY m.activo DESC, m.nombre;
            $$;

            CREATE PROCEDURE sp_medicamento_guardar(
                p_id uuid, p_es_nuevo boolean, p_codigo text, p_nombre text, p_principio_activo text, p_presentacion text,
                p_unidad text, p_tipo_dosis text, p_dosis_cantidad numeric, p_dosis_maxima numeric, p_dosis_base numeric,
                p_exposicion_minutos integer, p_requiere_ayuno boolean, p_dias_retiro integer, p_indicaciones text,
                p_contraindicaciones text, p_fuente text, p_activo boolean, p_incompatibles uuid[], p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nuevo THEN
                    INSERT INTO medicamentos (id, codigo, nombre, principio_activo, presentacion, unidad, tipo_dosis, dosis_cantidad,
                                              dosis_maxima, dosis_base, exposicion_minutos, requiere_ayuno, dias_retiro, indicaciones,
                                              contraindicaciones, fuente, activo, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_principio_activo, p_presentacion, p_unidad, p_tipo_dosis, p_dosis_cantidad,
                            p_dosis_maxima, p_dosis_base, p_exposicion_minutos, p_requiere_ayuno, p_dias_retiro, p_indicaciones,
                            p_contraindicaciones, p_fuente, p_activo, p_fecha);
                ELSE
                    UPDATE medicamentos SET codigo = p_codigo, nombre = p_nombre, principio_activo = p_principio_activo,
                           presentacion = p_presentacion, unidad = p_unidad, tipo_dosis = p_tipo_dosis,
                           dosis_cantidad = p_dosis_cantidad, dosis_maxima = p_dosis_maxima, dosis_base = p_dosis_base,
                           exposicion_minutos = p_exposicion_minutos, requiere_ayuno = p_requiere_ayuno, dias_retiro = p_dias_retiro,
                           indicaciones = p_indicaciones, contraindicaciones = p_contraindicaciones, fuente = p_fuente,
                           activo = p_activo, actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;

                DELETE FROM medicamentos_incompatibles WHERE medicamento_id = p_id OR incompatible_id = p_id;
                INSERT INTO medicamentos_incompatibles (medicamento_id, incompatible_id)
                SELECT DISTINCT least(p_id, o), greatest(p_id, o)
                FROM unnest(coalesce(p_incompatibles, '{}')) AS o
                WHERE o <> p_id AND EXISTS (SELECT 1 FROM medicamentos WHERE id = o)
                ON CONFLICT DO NOTHING;
            END;
            $$;

            CREATE OR REPLACE FUNCTION fn_empaque_aditivos()
            RETURNS TABLE (medicamento_id uuid, codigo text, nombre text, unidad text, dosis_cantidad numeric, dosis_base numeric,
                           costo_cop_unidad numeric, fuente text)
            LANGUAGE sql STABLE AS $$
                SELECT m.id, m.codigo::text, m.nombre::text, m.unidad::text, m.dosis_cantidad, m.dosis_base, c.costo_cop_unidad, m.fuente::text
                FROM medicamentos m LEFT JOIN empaque_costos_aditivo c ON c.medicamento_id = m.id
                WHERE m.activo AND m.tipo_dosis = 'por_volumen'
                ORDER BY m.nombre;
            $$;

            CREATE FUNCTION fn_protocolos_listar()
            RETURNS TABLE (id uuid, codigo text, nombre text, descripcion text, estado text, producto_id uuid, producto_codigo text,
                           grupo_id uuid, grupo_nombre text, centro_acopio_id uuid, centro_nombre text, cuenca_id uuid,
                           cuenca_nombre text, dias_cuarentena integer, ayuno_inicial_horas integer, aprobado_por text,
                           aprobado_en timestamptz, pasos integer)
            LANGUAGE sql STABLE AS $$
                SELECT pr.id, pr.codigo::text, pr.nombre::text, pr.descripcion::text, pr.estado::text, pr.producto_id, p.codigo::text,
                       pr.grupo_id, g.nombre::text, pr.centro_acopio_id, c.nombre::text, pr.cuenca_id, cu.nombre::text,
                       pr.dias_cuarentena, pr.ayuno_inicial_horas, u.nombre::text, pr.aprobado_en,
                       (SELECT count(*) FROM protocolo_pasos ps WHERE ps.protocolo_id = pr.id)::integer
                FROM protocolos pr
                LEFT JOIN productos p ON p.id = pr.producto_id
                LEFT JOIN grupos_producto g ON g.id = pr.grupo_id
                LEFT JOIN centros_acopio c ON c.id = pr.centro_acopio_id
                LEFT JOIN cuencas cu ON cu.id = pr.cuenca_id
                LEFT JOIN usuarios u ON u.id = pr.aprobado_por_id
                ORDER BY CASE pr.estado WHEN 'aprobado' THEN 0 WHEN 'borrador' THEN 1 ELSE 2 END, pr.codigo;
            $$;

            CREATE PROCEDURE sp_protocolo_guardar(
                p_id uuid, p_es_nuevo boolean, p_codigo text, p_nombre text, p_descripcion text, p_producto_id uuid, p_grupo_id uuid,
                p_centro_acopio_id uuid, p_cuenca_id uuid, p_dias_cuarentena integer, p_ayuno_inicial_horas integer,
                p_pasos jsonb, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                IF p_es_nuevo THEN
                    INSERT INTO protocolos (id, codigo, nombre, descripcion, estado, producto_id, grupo_id, centro_acopio_id, cuenca_id,
                                            dias_cuarentena, ayuno_inicial_horas, creado_en)
                    VALUES (p_id, p_codigo, p_nombre, p_descripcion, 'borrador', p_producto_id, p_grupo_id, p_centro_acopio_id,
                            p_cuenca_id, p_dias_cuarentena, p_ayuno_inicial_horas, p_fecha);
                ELSE
                    UPDATE protocolos SET nombre = p_nombre, descripcion = p_descripcion,
                           estado = CASE WHEN estado = 'aprobado' THEN 'borrador' ELSE estado END,
                           aprobado_por_id = CASE WHEN estado = 'aprobado' THEN NULL ELSE aprobado_por_id END,
                           aprobado_en = CASE WHEN estado = 'aprobado' THEN NULL ELSE aprobado_en END,
                           producto_id = p_producto_id, grupo_id = p_grupo_id, centro_acopio_id = p_centro_acopio_id,
                           cuenca_id = p_cuenca_id, dias_cuarentena = p_dias_cuarentena,
                           ayuno_inicial_horas = p_ayuno_inicial_horas, actualizado_en = p_fecha
                    WHERE id = p_id;
                END IF;

                DELETE FROM protocolo_pasos WHERE protocolo_id = p_id;
                INSERT INTO protocolo_pasos (id, protocolo_id, dia, orden, accion, medicamento_id, porcentaje_agua, nota)
                SELECT (x->>'id')::uuid, p_id, (x->>'dia')::integer, (x->>'orden')::integer, x->>'accion',
                       (x->>'medicamento')::uuid, (x->>'agua')::integer, x->>'nota'
                FROM jsonb_array_elements(p_pasos) AS x;
            END;
            $$;

            CREATE FUNCTION fn_tratamientos_listar(p_id uuid, p_solo_vigentes boolean, p_hoy date)
            RETURNS TABLE (id uuid, codigo text, acuario_id uuid, acuario_codigo text, protocolo_id uuid, protocolo_nombre text,
                           motivo text, diagnostico text, litros numeric, fecha_inicio date, fecha_fin date, fecha_liberacion date,
                           estado text, reporte_clave text, nota text, aplicaciones integer, registradas integer,
                           creado_por text, creado_en timestamptz)
            LANGUAGE sql STABLE AS $$
                SELECT t.id, t.codigo::text, t.acuario_id, a.codigo::text, t.protocolo_id, pr.nombre::text, t.motivo::text,
                       t.diagnostico::text, t.litros, t.fecha_inicio, t.fecha_fin, t.fecha_liberacion, t.estado::text,
                       t.reporte_clave::text, t.nota::text,
                       (SELECT count(*) FROM tratamiento_aplicaciones x WHERE x.tratamiento_id = t.id)::integer,
                       (SELECT count(*) FROM tratamiento_aplicaciones x WHERE x.tratamiento_id = t.id AND x.estado <> 'pendiente')::integer,
                       u.nombre::text, t.creado_en
                FROM tratamientos t
                JOIN acuarios a ON a.id = t.acuario_id
                LEFT JOIN protocolos pr ON pr.id = t.protocolo_id
                LEFT JOIN usuarios u ON u.id = t.creado_por_id
                WHERE (p_id IS NULL OR t.id = p_id)
                  AND (NOT p_solo_vigentes OR t.estado = 'activo' OR (t.estado = 'terminado' AND t.fecha_liberacion > p_hoy))
                ORDER BY t.estado = 'activo' DESC, t.fecha_inicio DESC, t.codigo DESC;
            $$;

            CREATE FUNCTION fn_aplicaciones_listar(p_tratamiento_id uuid, p_desde date, p_hasta date)
            RETURNS TABLE (id uuid, tratamiento_id uuid, tratamiento_codigo text, acuario_id uuid, acuario_codigo text, fecha date,
                           dia integer, dias_total integer, orden integer, accion text, medicamento_id uuid, medicamento_nombre text,
                           porcentaje_agua integer, cantidad_calculada numeric, cantidad_aplicada numeric, unidad text,
                           estado text, nota text, usuario_nombre text, registrado_en timestamptz)
            LANGUAGE sql STABLE AS $$
                SELECT x.id, t.id, t.codigo::text, a.id, a.codigo::text, x.fecha, x.dia, (t.fecha_fin - t.fecha_inicio + 1)::integer,
                       x.orden, x.accion::text, x.medicamento_id, m.nombre::text, x.porcentaje_agua, x.cantidad_calculada,
                       x.cantidad_aplicada, x.unidad::text, x.estado::text, x.nota::text, x.usuario_nombre::text, x.registrado_en
                FROM tratamiento_aplicaciones x
                JOIN tratamientos t ON t.id = x.tratamiento_id
                JOIN acuarios a ON a.id = t.acuario_id
                LEFT JOIN medicamentos m ON m.id = x.medicamento_id
                WHERE (p_tratamiento_id IS NOT NULL AND x.tratamiento_id = p_tratamiento_id)
                   OR (p_tratamiento_id IS NULL AND t.estado = 'activo' AND x.fecha BETWEEN p_desde AND p_hasta)
                ORDER BY x.fecha, a.codigo, x.orden;
            $$;

            CREATE PROCEDURE sp_tratamiento_crear(
                p_id uuid, p_codigo text, p_acuario_id uuid, p_protocolo_id uuid, p_motivo text, p_diagnostico text, p_litros numeric,
                p_fecha_inicio date, p_fecha_fin date, p_fecha_liberacion date, p_nota text, p_creado_por_id uuid,
                p_aplicaciones jsonb, p_fecha timestamptz)
            LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM 1 FROM acuarios WHERE id = p_acuario_id AND activo FOR UPDATE;
                IF NOT FOUND THEN
                    RAISE EXCEPTION 'El acuario no existe o está inactivo.';
                END IF;

                INSERT INTO tratamientos (id, codigo, acuario_id, protocolo_id, motivo, diagnostico, litros, fecha_inicio, fecha_fin,
                                          fecha_liberacion, estado, nota, creado_por_id, creado_en)
                VALUES (p_id, p_codigo, p_acuario_id, p_protocolo_id, p_motivo, p_diagnostico, p_litros, p_fecha_inicio, p_fecha_fin,
                        p_fecha_liberacion, 'activo', p_nota, p_creado_por_id, p_fecha);

                INSERT INTO tratamiento_aplicaciones (id, tratamiento_id, fecha, dia, orden, accion, medicamento_id, porcentaje_agua,
                                                      cantidad_calculada, unidad, estado, nota)
                SELECT gen_random_uuid(), p_id, (x->>'fecha')::date, (x->>'dia')::integer, (x->>'orden')::integer, x->>'accion',
                       (x->>'medicamento')::uuid, (x->>'agua')::integer, (x->>'cantidad')::numeric, x->>'unidad', 'pendiente',
                       x->>'nota'
                FROM jsonb_array_elements(p_aplicaciones) AS x;
            END;
            $$;

            CREATE FUNCTION fn_sanidad_existencias()
            RETURNS TABLE (acuario_id uuid, lote_id uuid, lote_codigo text, producto_id uuid, producto_codigo text, producto_nombre text,
                           grupo_id uuid, centro_acopio_id uuid, cuenca_id uuid, condicion text, cantidad integer, llegada timestamptz,
                           ayuno_llegada_horas integer)
            LANGUAGE sql STABLE AS $$
                SELECT e.acuario_id, l.id, l.codigo::text, p.id, p.codigo::text, p.nombre_cientifico::text, p.grupo_id,
                       l.centro_acopio_id, c.cuenca_id, e.condicion::text, e.cantidad,
                       CASE WHEN l.origen = 'saldo_inicial' THEN l.fecha_ingreso::timestamp AT TIME ZONE 'America/Bogota'
                            ELSE l.creado_en END,
                       coalesce(f.ayuno_llegada_horas, 24)
                FROM existencias e
                JOIN lotes l ON l.id = e.lote_id
                JOIN productos p ON p.id = l.producto_id
                LEFT JOIN centros_acopio c ON c.id = l.centro_acopio_id
                LEFT JOIN fichas_tecnicas f ON f.producto_id = p.id
                WHERE e.cantidad > 0;
            $$;
            """;
    }
}
