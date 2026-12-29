"use client";

import Link from "next/link";
import { useState, useTransition, type ReactNode } from "react";
import { ChevronLeft, ChevronRight, ClipboardCheck, Droplets, FileText, ListTodo, PackageOpen, PlaneTakeoff, Plus, Utensils } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { BotonIcono, Campo, CampoAncho, RejillaCampos } from "@/components/campos";
import { PageHeader } from "@/components/PageHeader";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { botonPrimarioClass, botonSecundarioClass, casillaClass, inputClass, textareaClass } from "@/lib/estilos";
import type { SemanaBodega, SemanaDespacho, SemanaDia, SemanaPendiente } from "@/lib/inventario";
import { sumarDias } from "@/lib/sanidad";
import { eliminarPendienteAction, guardarPendienteAction, marcarPendienteAction, programarIcaAction } from "./actions";

type Tono = "despacho" | "llegada" | "pendiente";

/** Los tres colores del tablero de la pared: verde despachos, azul llegadas, rojo pendientes (siempre con texto e icono). */
const TONOS: Record<Tono, { numero: string; chip: string }> = {
  despacho: { numero: "border-exito-texto bg-exito-fondo text-exito-texto", chip: "bg-exito-fondo text-exito-texto" },
  llegada: { numero: "border-info-texto bg-info-fondo text-info-texto", chip: "bg-info-fondo text-info-texto" },
  pendiente: { numero: "border-peligro bg-peligro/15 text-peligro", chip: "bg-peligro/15 text-peligro" },
};

function Numero({ tono, n }: { tono: Tono; n: number }) {
  return (
    <span
      className={`inline-flex size-6 shrink-0 items-center justify-center rounded-full border text-xs font-bold tabular-nums ${TONOS[tono].numero}`}
    >
      {n}
    </span>
  );
}

const fechaLarga = (iso: string) => {
  const t = new Date(`${iso}T12:00:00`).toLocaleDateString("es-CO", { weekday: "long", day: "numeric" });
  return t.charAt(0).toUpperCase() + t.slice(1);
};

const fechaCorta = (iso: string) =>
  new Date(`${iso}T12:00:00`).toLocaleDateString("es-CO", { weekday: "short", day: "numeric", month: "short" }).replace(/\./g, "");

const num = (v: number) => v.toLocaleString("es-CO");

function lunesDe(iso: string) {
  const dia = new Date(`${iso}T12:00:00Z`).getUTCDay();
  return sumarDias(iso, -((dia + 6) % 7));
}

/** Una lista numerada del tablero (despachos, llegadas o pendientes). */
function Lista({ titulo, icono, tono, vacio, children }: { titulo: string; icono: ReactNode; tono: Tono; vacio: string; children: ReactNode[] }) {
  return (
    <section className="flex min-w-0 flex-col gap-3 rounded-xl border border-borde bg-superficie p-4">
      <h2 className={`flex items-center gap-2 text-base font-semibold ${tono === "pendiente" ? "text-peligro" : tono === "despacho" ? "text-exito-texto" : "text-info-texto"}`}>
        <span aria-hidden>{icono}</span>
        {titulo}
      </h2>
      {children.length === 0 ? <p className="text-sm text-texto-suave">{vacio}</p> : <ol className="flex flex-col gap-2">{children}</ol>}
    </section>
  );
}

type Formulario = { id: string | null; titulo: string; fecha: string; responsableId: string; nota: string };

const vacio = (fecha = ""): Formulario => ({ id: null, titulo: "", fecha, responsableId: "", nota: "" });

/**
 * Semana de bodega, como el tablero de la pared: arriba los despachos (verde), las llegadas (azul) y los pendientes (rojo)
 * numerados; abajo lunes a domingo con la rutina y los números de lo que toca cada día. En el celular los días van uno
 * debajo del otro.
 */
export function SemanaBodegaCliente({ semana, puedeEditar }: { semana: SemanaBodega; puedeEditar: boolean }) {
  const [formulario, setFormulario] = useState<Formulario | null>(null);
  const [ica, setIca] = useState<{ despacho: SemanaDespacho; valor: string } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pendiente, iniciar] = useTransition();

  const lunesActual = lunesDe(semana.hoy);
  const primera = semana.lunes <= sumarDias(lunesActual, -56);
  const ultima = semana.lunes >= sumarDias(lunesActual, 56);
  const domingo = sumarDias(semana.lunes, 6);
  const navegacion = "inline-flex size-10 items-center justify-center rounded-lg border border-borde text-texto hover:bg-superficie-alterna";

  const abrir = (f: Formulario) => {
    setError(null);
    setFormulario(f);
  };

  const editar = (p: SemanaPendiente) =>
    abrir({ id: p.id, titulo: p.titulo, fecha: p.fecha ?? "", responsableId: p.responsableId ?? "", nota: p.nota ?? "" });

  const guardar = () => {
    if (!formulario) return;
    const f = formulario;
    iniciar(async () => {
      const r = await guardarPendienteAction(f.id, {
        titulo: f.titulo,
        fecha: f.fecha || null,
        responsableId: f.responsableId || null,
        nota: f.nota || null,
      });
      if (r.error) setError(r.error);
      else setFormulario(null);
    });
  };

  const marcar = (p: SemanaPendiente) =>
    iniciar(async () => {
      const r = await marcarPendienteAction(p.id, !p.hecha);
      if (r.error) setError(r.error);
    });

  const eliminar = (p: SemanaPendiente) => {
    if (!window.confirm(`¿Eliminar el pendiente «${p.titulo}»?`)) return;
    iniciar(async () => {
      const r = await eliminarPendienteAction(p.id);
      if (r.error) setError(r.error);
    });
  };

  const abrirIca = (d: SemanaDespacho) => {
    setError(null);
    setIca({ despacho: d, valor: d.visitaIcaFecha && d.visitaIcaHora ? `${d.visitaIcaFecha}T${d.visitaIcaHora}` : "" });
  };

  /** Guarda la visita (hora local del navegador, en Bogotá) o la quita con `null`. */
  const guardarIca = (valor: string | null) => {
    if (!ica) return;
    const id = ica.despacho.embarqueId;
    iniciar(async () => {
      const r = await programarIcaAction(id, valor ? new Date(valor).toISOString() : null);
      if (r.error) setError(r.error);
      else setIca(null);
    });
  };

  const despacho = (n: number) => semana.despachos[n - 1];
  const llegada = (n: number) => semana.llegadas[n - 1];
  const pendienteN = (n: number) => semana.pendientes[n - 1];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Semana de bodega"
        descripcion="Despachos, llegadas y pendientes de la semana, con la rutina de cada día. Los despachos y las llegadas salen de los embarques y de los pedidos a proveedor."
        acciones={
          <div className="flex flex-wrap gap-2">
            <a href={`/archivos/inventario/semana?semana=${semana.lunes}`} target="_blank" rel="noopener" className={botonSecundarioClass}>
              <FileText className="size-4" aria-hidden /> PDF
            </a>
            {puedeEditar && (
              <button type="button" onClick={() => abrir(vacio())} className={botonPrimarioClass}>
                <Plus className="size-4" aria-hidden /> Nuevo pendiente
              </button>
            )}
          </div>
        }
      />

      <div className="flex items-center gap-2">
        {primera ? (
          <span className={`${navegacion} opacity-40`} aria-hidden>
            <ChevronLeft className="size-5" />
          </span>
        ) : (
          <Link href={`?semana=${sumarDias(semana.lunes, -7)}`} className={navegacion} aria-label="Semana anterior">
            <ChevronLeft className="size-5" aria-hidden />
          </Link>
        )}
        <div className="min-w-0 text-center">
          <p className="text-sm font-semibold text-texto">
            Semana del {fechaCorta(semana.lunes)} al {fechaCorta(domingo)}
          </p>
          {semana.lunes !== lunesActual && (
            <Link href="?" className="text-xs text-acento underline">
              Volver a esta semana
            </Link>
          )}
        </div>
        {ultima ? (
          <span className={`${navegacion} opacity-40`} aria-hidden>
            <ChevronRight className="size-5" />
          </span>
        ) : (
          <Link href={`?semana=${sumarDias(semana.lunes, 7)}`} className={navegacion} aria-label="Semana siguiente">
            <ChevronRight className="size-5" aria-hidden />
          </Link>
        )}
      </div>

      {error && !formulario && (
        <p role="alert" className="rounded-lg bg-peligro/15 px-3 py-2 text-sm text-peligro">
          {error}
        </p>
      )}

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        <Lista titulo="Despachos" icono={<PlaneTakeoff className="size-5" />} tono="despacho" vacio="No hay despachos esta semana.">
          {semana.despachos.map((d) => (
            <li key={d.embarqueId} className="flex items-start gap-2">
              <Numero tono="despacho" n={d.numero} />
              <div className="min-w-0 flex-1 text-sm">
                <Link href={`/exportaciones/${d.embarqueId}`} className="hover:underline">
                  <span className="block font-semibold text-texto">{d.destino}</span>
                  <span className="block text-xs text-texto-suave">
                    {d.fecha ? fechaCorta(d.fecha) : "Sin fecha"}
                    {d.hora ? ` · vuelo ${d.hora}` : ""} · {d.codigo} · {d.cliente}
                    {d.cajas > 0 ? ` · ${num(d.cajas)} ${d.cajas === 1 ? "caja" : "cajas"}` : ""} · {num(d.peces)} peces
                  </span>
                </Link>
                {d.visitaIcaFecha && (
                  <span className="mt-0.5 flex items-center gap-1 text-xs font-semibold text-exito-texto">
                    <ClipboardCheck className="size-3.5" aria-hidden />
                    Visita ICA: {fechaCorta(d.visitaIcaFecha)}, {d.visitaIcaHora}
                  </span>
                )}
              </div>
              {puedeEditar && d.estado !== "cerrado" && (
                <BotonIcono
                  accion="otra"
                  icono={ClipboardCheck}
                  etiqueta={`${d.visitaIcaFecha ? "Cambiar" : "Programar"} la visita del ICA de ${d.codigo}`}
                  onClick={() => abrirIca(d)}
                  disabled={pendiente}
                />
              )}
            </li>
          ))}
        </Lista>

        <Lista titulo="Llegadas" icono={<PackageOpen className="size-5" />} tono="llegada" vacio="No hay pedidos a proveedor en camino.">
          {semana.llegadas.map((l) => (
            <li key={l.pedidoId} className="flex items-start gap-2">
              <Numero tono="llegada" n={l.numero} />
              <Link href={`/compras/pedidos?id=${l.pedidoId}`} className="min-w-0 text-sm hover:underline">
                <span className="block font-semibold text-texto">{l.procedencia}</span>
                <span className="block text-xs text-texto-suave">
                  <span className={l.atrasada ? "font-semibold text-peligro" : ""}>
                    {l.fecha ? fechaCorta(l.fecha) : "Sin fecha"}
                    {l.atrasada ? " · atrasada" : ""}
                  </span>{" "}
                  · {l.pedidoCodigo} · {l.proveedor} · {num(l.peces)} peces
                </span>
              </Link>
            </li>
          ))}
        </Lista>

        <Lista titulo="Pendientes" icono={<ListTodo className="size-5" />} tono="pendiente" vacio="No hay pendientes.">
          {semana.pendientes.map((p) => (
            <li key={p.id} className="flex items-start gap-2">
              <Numero tono="pendiente" n={p.numero} />
              <div className="min-w-0 flex-1 text-sm">
                <span className={`block font-semibold ${p.hecha ? "text-texto-suave line-through" : "text-texto"}`}>{p.titulo}</span>
                <span className="block text-xs text-texto-suave">
                  <span className={p.atrasada ? "font-semibold text-peligro" : ""}>
                    {p.fecha ? fechaCorta(p.fecha) : "Por programar"}
                    {p.atrasada ? " · atrasado" : ""}
                  </span>
                  {p.responsableNombre ? ` · ${p.responsableNombre}` : ""}
                  {p.hecha ? ` · hecho${p.hechaPor ? ` por ${p.hechaPor}` : ""}` : ""}
                </span>
                {p.nota && <span className="block text-xs text-texto-suave">{p.nota}</span>}
              </div>
              {puedeEditar && (
                <div className="flex shrink-0 items-center">
                  <label className="flex size-9 items-center justify-center" title={p.hecha ? "Marcar como pendiente" : "Marcar como hecho"}>
                    <input
                      type="checkbox"
                      className={casillaClass}
                      checked={p.hecha}
                      disabled={pendiente}
                      onChange={() => marcar(p)}
                      aria-label={`${p.hecha ? "Desmarcar" : "Marcar como hecho"}: ${p.titulo}`}
                    />
                  </label>
                  <BotonIcono accion="editar" etiqueta={`Editar ${p.titulo}`} onClick={() => editar(p)} disabled={pendiente} />
                  <BotonIcono accion="eliminar" etiqueta={`Eliminar ${p.titulo}`} onClick={() => eliminar(p)} disabled={pendiente} />
                </div>
              )}
            </li>
          ))}
        </Lista>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4 xl:grid-cols-7">
        {semana.dias.map((d) => (
          <Dia
            key={d.fecha}
            dia={d}
            hoy={d.fecha === semana.hoy}
            despacho={despacho}
            llegada={llegada}
            pendiente={pendienteN}
            onAgregar={puedeEditar ? () => abrir(vacio(d.fecha)) : undefined}
          />
        ))}
      </div>

      <p className="text-xs text-texto-suave">
        Alimentar lunes, miércoles y viernes; sifonear martes, jueves y sábado (los carnívoros comen todos los días, según su dieta). El
        pre-empaque de cada despacho va el día anterior a su salida.
      </p>

      <Dialogo titulo={ica ? `Visita del ICA · ${ica.despacho.codigo}` : "Visita del ICA"} abierto={ica !== null} onCerrar={() => setIca(null)} ancho="max-w-md">
        {ica && (
          <form
            className="flex flex-col gap-6"
            onSubmit={(e) => {
              e.preventDefault();
              guardarIca(ica.valor);
            }}
          >
            <p className="text-sm text-texto-suave">
              Despacho {ica.despacho.numero} · {ica.despacho.destino} · {ica.despacho.cliente}
              {ica.despacho.fecha ? ` · sale el ${fechaCorta(ica.despacho.fecha)}` : ""}
            </p>
            <Campo label="Fecha y hora de la visita" htmlFor="ica-visita">
              <input
                id="ica-visita"
                type="datetime-local"
                className={inputClass}
                value={ica.valor}
                required
                onChange={(e) => setIca({ ...ica, valor: e.target.value })}
              />
            </Campo>
            {error && (
              <p role="alert" className="rounded-lg bg-peligro/15 px-3 py-2 text-sm text-peligro">
                {error}
              </p>
            )}
            <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
              {ica.despacho.visitaIca && (
                <button type="button" className={botonSecundarioClass} disabled={pendiente} onClick={() => guardarIca(null)}>
                  Quitar la visita
                </button>
              )}
              <button type="button" className={botonSecundarioClass} onClick={() => setIca(null)}>
                Cancelar
              </button>
              <button type="submit" className={botonPrimarioClass} disabled={pendiente}>
                {pendiente ? "Guardando…" : "Guardar"}
              </button>
            </div>
          </form>
        )}
      </Dialogo>

      <Dialogo titulo={formulario?.id ? "Editar pendiente" : "Nuevo pendiente"} abierto={formulario !== null} onCerrar={() => setFormulario(null)}>
        {formulario && (
          <form
            className="flex flex-col gap-6"
            onSubmit={(e) => {
              e.preventDefault();
              guardar();
            }}
          >
            <RejillaCampos>
              <CampoAncho>
                <Campo label="Pendiente" htmlFor="pendiente-titulo">
                  <input
                    id="pendiente-titulo"
                    className={inputClass}
                    value={formulario.titulo}
                    maxLength={200}
                    required
                    placeholder="Lavar acuarios, arreglar zona A-D…"
                    onChange={(e) => setFormulario({ ...formulario, titulo: e.target.value })}
                  />
                </Campo>
              </CampoAncho>
              <Campo label="Día" htmlFor="pendiente-fecha" hint="Vacío = por programar.">
                <input
                  id="pendiente-fecha"
                  type="date"
                  className={inputClass}
                  value={formulario.fecha}
                  onChange={(e) => setFormulario({ ...formulario, fecha: e.target.value })}
                />
              </Campo>
              <Campo label="Responsable" htmlFor="pendiente-responsable">
                <SelectorBuscable
                  id="pendiente-responsable"
                  opciones={semana.responsables}
                  valor={formulario.responsableId}
                  onChange={(id) => setFormulario({ ...formulario, responsableId: id })}
                  vacio="Sin responsable"
                />
              </Campo>
              <CampoAncho>
                <Campo label="Nota" htmlFor="pendiente-nota">
                  <textarea
                    id="pendiente-nota"
                    className={textareaClass}
                    rows={3}
                    maxLength={500}
                    value={formulario.nota}
                    onChange={(e) => setFormulario({ ...formulario, nota: e.target.value })}
                  />
                </Campo>
              </CampoAncho>
            </RejillaCampos>
            {error && (
              <p role="alert" className="rounded-lg bg-peligro/15 px-3 py-2 text-sm text-peligro">
                {error}
              </p>
            )}
            <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
              <button type="button" className={botonSecundarioClass} onClick={() => setFormulario(null)}>
                Cancelar
              </button>
              <button type="submit" className={botonPrimarioClass} disabled={pendiente}>
                {pendiente ? "Guardando…" : "Guardar"}
              </button>
            </div>
          </form>
        )}
      </Dialogo>
    </div>
  );
}

/** Un día del tablero: la rutina y los números de lo que toca, cada uno con su color, icono y texto. */
function Dia({
  dia,
  hoy,
  despacho,
  llegada,
  pendiente,
  onAgregar,
}: {
  dia: SemanaDia;
  hoy: boolean;
  despacho: (n: number) => SemanaDespacho;
  llegada: (n: number) => { procedencia: string };
  pendiente: (n: number) => SemanaPendiente;
  onAgregar?: () => void;
}) {
  const nada = !dia.rutina && dia.ica.length + dia.despachos.length + dia.preEmpaque.length + dia.llegadas.length + dia.pendientes.length === 0;
  return (
    <section
      aria-label={fechaLarga(dia.fecha)}
      className={`flex min-w-0 flex-col gap-2 rounded-xl xl:min-h-40 border bg-superficie p-3 ${hoy ? "border-acento ring-1 ring-acento" : "border-borde"}`}
    >
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-sm font-semibold text-texto">
          {fechaLarga(dia.fecha)}
          {hoy && <span className="ml-1 text-xs font-normal text-acento">· hoy</span>}
        </h3>
        {onAgregar && (
          <BotonIcono accion="otra" icono={Plus} etiqueta={`Agregar pendiente el ${fechaLarga(dia.fecha)}`} onClick={onAgregar} />
        )}
      </div>

      {dia.rutina && (
        <p className="flex items-center gap-1.5 text-sm font-semibold text-texto">
          {dia.rutina === "Alimentar" ? <Utensils className="size-4" aria-hidden /> : <Droplets className="size-4" aria-hidden />}
          {dia.rutina}
        </p>
      )}

      <ul className="flex flex-col gap-1.5">
        {dia.ica.map((n) => (
          <Chip key={`i${n}`} tono="despacho" n={n}>
            Visita ICA {despacho(n).visitaIcaHora} · {despacho(n).destino}
          </Chip>
        ))}
        {dia.despachos.map((n) => (
          <Chip key={`d${n}`} tono="despacho" n={n}>
            Despacho · {despacho(n).destino}
          </Chip>
        ))}
        {dia.preEmpaque.map((n) => (
          <Chip key={`p${n}`} tono="despacho" n={n}>
            Pre-empaque · {despacho(n).destino}
          </Chip>
        ))}
        {dia.llegadas.map((n) => (
          <Chip key={`l${n}`} tono="llegada" n={n}>
            Llega · {llegada(n).procedencia}
          </Chip>
        ))}
        {dia.pendientes.map((n) => {
          const p = pendiente(n);
          return (
            <Chip key={`t${n}`} tono="pendiente" n={n}>
              <span className={p.hecha ? "line-through" : ""}>{p.titulo}</span>
              {p.hecha ? " · hecho" : ""}
            </Chip>
          );
        })}
      </ul>

      {nada && <p className="text-xs text-texto-suave">Sin tareas</p>}
    </section>
  );
}

function Chip({ tono, n, children }: { tono: Tono; n: number; children: ReactNode }) {
  return (
    <li className={`flex items-start gap-1.5 rounded-md px-1.5 py-1 text-xs leading-snug ${TONOS[tono].chip}`}>
      <Numero tono={tono} n={n} />
      <span className="mt-1 min-w-0 break-words">{children}</span>
    </li>
  );
}
