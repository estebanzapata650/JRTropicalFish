"use client";

import Link from "next/link";
import { useMemo, useState, type ReactNode } from "react";
import {
  AlertTriangle,
  Ban,
  Check,
  ChevronLeft,
  ChevronRight,
  Clock,
  Droplets,
  FileSpreadsheet,
  FileText,
  NotebookPen,
  PackageOpen,
  PlaneTakeoff,
  ShieldAlert,
  Sprout,
  Syringe,
  Utensils,
} from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { EncabezadoTabla, TablaResponsive } from "@/components/campos";
import { PageHeader } from "@/components/PageHeader";
import { ESTADOS_PEDIDO_PROVEEDOR } from "@/lib/inventario";
import { botonSecundarioClass, inputClass, selectClass } from "@/lib/estilos";
import { InsigniaZona } from "../Insignias";
import { VIAS_FORTALECIMIENTO, diaSemana, fechaCorta, num, sumarDias, textoFactor, unidad, type PlanAcuario, type PlanDia, type PlanLlegada, type PlanSemanal } from "@/lib/sanidad";

type Tono = "exito" | "advertencia" | "peligro" | "info" | "neutro";

const TONOS: Record<Tono, string> = {
  exito: "bg-exito-fondo text-exito-texto",
  advertencia: "bg-advertencia-fondo text-advertencia-texto",
  peligro: "bg-peligro/15 text-peligro",
  info: "bg-info-fondo text-info-texto",
  neutro: "bg-neutro-fondo text-neutro-texto",
};

/** Una línea de la celda: icono + texto (el color nunca va solo). */
function Chip({ tono, icono, children }: { tono: Tono; icono: ReactNode; children: ReactNode }) {
  return (
    <span className={`flex items-start gap-1 rounded-md px-1.5 py-0.5 text-xs leading-snug ${TONOS[tono]}`}>
      <span className="mt-0.5 shrink-0" aria-hidden>
        {icono}
      </span>
      <span className="min-w-0">{children}</span>
    </span>
  );
}

const icono = "size-3.5";

/** «Sábado 12 de dic.» */
function diaLargo(iso: string) {
  const t = new Date(`${iso}T12:00:00`).toLocaleDateString("es-CO", { weekday: "long", day: "numeric", month: "short" }).replace(",", "");
  return t.charAt(0).toUpperCase() + t.slice(1);
}

function lunesDe(iso: string) {
  const dia = new Date(`${iso}T12:00:00Z`).getUTCDay();
  return sumarDias(iso, -((dia + 6) % 7));
}

/** Lo que toca un acuario un día: vuelo, alimentación o ayuno, tratamiento, tareas y retiro. */
function CeldaDia({ dia }: { dia: PlanDia }) {
  const tomas = dia.raciones.length === 0 ? 0 : Math.max(...dia.raciones.map((r) => r.vecesDia));
  return (
    <div className="flex flex-col gap-1">
      {dia.vuelos.map((v) => (
        <Chip key={v.pedidoId} tono="peligro" icono={<PlaneTakeoff className={icono} />}>
          Vuelo {v.codigo} · {v.sinHora ? "sin hora" : v.hora} · salen {num(v.peces, 0)}
        </Chip>
      ))}

      {dia.alimentacion === "ayuno" && (
        <Chip tono="peligro" icono={<Ban className={icono} />}>
          <span className="font-medium">No alimentar</span>
          <span className="block">{[...new Set(dia.ayunos.map((a) => a.detalle))].join(" · ")}</span>
        </Chip>
      )}

      {dia.alimentacion === "parcial" &&
        dia.ayunos.map((a, i) => (
          <Chip key={i} tono="advertencia" icono={<Clock className={icono} />}>
            {a.desde ? `Ayuno desde ${a.desde}` : `Ayuno hasta ${a.hasta}`}
            <span className="block">{a.detalle}</span>
          </Chip>
        ))}

      {(dia.alimentacion === "alimentar" || dia.alimentacion === "parcial") &&
        (dia.raciones.length > 0 ? (
          <Chip tono="exito" icono={<Utensils className={icono} />}>
            <span className="font-medium">
              {dia.alimentacion === "parcial" ? "Alimentar fuera del ayuno" : `Alimentar ${tomas}× al día`}
            </span>
            {dia.raciones.map((r, i) => (
              <span key={i} className="block">
                {r.alimento} {num(r.cantidadToma)} {unidad(r.unidad)}
              </span>
            ))}
          </Chip>
        ) : (
          <Chip tono="advertencia" icono={<AlertTriangle className={icono} />}>
            Alimentar · sin dieta
          </Chip>
        ))}

      {dia.alimentacion === "medicado" && (
        <Chip tono="info" icono={<Utensils className={icono} />}>
          Alimento medicado
        </Chip>
      )}

      {dia.tratamiento && (
        <Chip tono="info" icono={<ShieldAlert className={icono} />}>
          {dia.tratamiento.codigo} · día {dia.tratamiento.dia}/{dia.tratamiento.diasTotal}
        </Chip>
      )}

      {dia.tareas.map((t, i) => (
        <Chip
          key={i}
          tono={t.estado === "aplicada" ? "neutro" : "info"}
          icono={
            t.estado === "aplicada" ? (
              <Check className={icono} />
            ) : t.accion === "medicar" ? (
              <Syringe className={icono} />
            ) : t.accion === "cambio_agua" ? (
              <Droplets className={icono} />
            ) : (
              <NotebookPen className={icono} />
            )
          }
        >
          {t.texto}
          {t.estado === "aplicada" ? " · hecho" : t.estado === "omitida" ? " · no se hizo" : ""}
        </Chip>
      ))}

      {dia.fortalecimiento.map((f) => (
        <Chip key={f.planId} tono={f.hecho ? "neutro" : "exito"} icono={f.hecho ? <Check className={icono} /> : <Sprout className={icono} />}>
          {f.medicamento} ({(VIAS_FORTALECIMIENTO[f.via] ?? f.via).toLowerCase()})
          {f.hecho ? " · hecho" : ""}
        </Chip>
      ))}

      {dia.retiroHasta && (
        <Chip tono="neutro" icono={<ShieldAlert className={icono} />}>
          Retiro hasta {fechaCorta(dia.retiroHasta)} · no reservar
        </Chip>
      )}

      {dia.alimentacion === "sin_peces" && dia.tareas.length === 0 && dia.vuelos.length === 0 && (
        <span className="text-xs text-texto-suave">Sin peces</span>
      )}
    </div>
  );
}

/** «Llega Leticia · 1.200 peces»: abre el pedido con sus especies. */
function BotonLlegada({ l, onAbrir }: { l: PlanLlegada; onAbrir: (l: PlanLlegada) => void }) {
  return (
    <button
      type="button"
      onClick={() => onAbrir(l)}
      aria-label={`Ver lo que llega de ${l.procedencia}, pedido ${l.pedidoCodigo}`}
      className="flex w-full items-start gap-1 rounded-md border border-info-texto/40 bg-info-fondo px-1.5 py-1 text-left text-xs leading-snug text-info-texto hover:border-info-texto"
    >
      <PackageOpen className="mt-0.5 size-3.5 shrink-0" aria-hidden />
      <span className="min-w-0">
        <span className="block font-semibold">Llega {l.procedencia}</span>
        <span className="block">
          {num(l.peces, 0)} peces · {l.lineas.length} {l.lineas.length === 1 ? "especie" : "especies"}
        </span>
      </span>
    </button>
  );
}

/** Detalle de un pedido en camino: las especies con su procedencia y los peces que faltan por llegar. */
function DetalleLlegada({ l, hoy }: { l: PlanLlegada; hoy: string }) {
  const atrasada = l.fecha !== null && l.fecha < hoy;
  return (
    <div className="flex flex-col gap-4">
      <dl className="grid grid-cols-1 gap-x-4 gap-y-2 text-sm sm:grid-cols-2">
        <div>
          <dt className="text-texto-suave">Llegada estimada</dt>
          <dd className={`font-semibold ${atrasada ? "text-peligro" : "text-texto"}`}>
            {l.fecha ? fechaCorta(l.fecha) : "Sin fecha"}
            {atrasada ? " · atrasada" : ""}
          </dd>
        </div>
        <div>
          <dt className="text-texto-suave">Procedencia</dt>
          <dd className="font-semibold text-texto">{l.procedencia}</dd>
        </div>
        <div>
          <dt className="text-texto-suave">Proveedor</dt>
          <dd className="text-texto">{l.proveedor}</dd>
        </div>
        <div>
          <dt className="text-texto-suave">Pedido</dt>
          <dd className="text-texto">
            {l.pedidoCodigo} · {ESTADOS_PEDIDO_PROVEEDOR[l.estado] ?? l.estado}
          </dd>
        </div>
      </dl>
      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr>
            <th className="px-3 py-2 font-medium">Especie</th>
            <th className="hidden px-3 py-2 font-medium md:table-cell">Procedencia</th>
            <th className="px-3 py-2 text-right font-medium">Peces</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {l.lineas.map((x) => (
            <tr key={x.productoCodigo} className="border-b border-borde last:border-b-0">
              <td className="px-3 py-2">
                <span className="block text-texto">{x.nombreCientifico}</span>
                <span className="block text-xs text-texto-suave">
                  {x.productoCodigo}
                  <span className="md:hidden">{x.centro ? ` · ${x.centro}` : ""}</span>
                </span>
              </td>
              <td className="hidden px-3 py-2 text-texto md:table-cell">{x.centro ?? "—"}</td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">{num(x.peces, 0)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr className="border-t border-borde">
            <th scope="row" className="px-3 py-2 text-left font-semibold text-texto md:hidden">Total</th>
            <th scope="row" colSpan={2} className="hidden px-3 py-2 text-left font-semibold text-texto md:table-cell">Total</th>
            <td className="px-3 py-2 text-right font-semibold tabular-nums text-texto">{num(l.peces, 0)}</td>
          </tr>
        </tfoot>
      </TablaResponsive>
      <p className="text-xs text-texto-suave">
        Preparar los tanques antes de la llegada. Al recibir se crean los lotes y, al ubicarlos, Mi día sugiere la profilaxis.
      </p>
      <Link href={`/compras/pedidos?id=${l.pedidoId}`} className={`${botonSecundarioClass} self-start`}>
        Ver el pedido
      </Link>
    </div>
  );
}

function tieneAlgoEspecial(a: PlanAcuario) {
  return a.dias.some((d) => d.alimentacion !== "alimentar" || d.tareas.length > 0 || d.vuelos.length > 0 || d.fortalecimiento.length > 0 || d.tratamiento || d.retiroHasta);
}

/**
 * Planificador semanal: acuarios × lunes a domingo. En escritorio es una tabla con la columna del acuario fija; en el
 * celular se elige el día y se ve una tarjeta por acuario.
 */
export function PlanificadorCliente({ plan }: { plan: PlanSemanal }) {
  const dias = useMemo(() => Array.from({ length: 7 }, (_, i) => sumarDias(plan.lunes, i)), [plan.lunes]);
  const lunesActual = lunesDe(plan.hoy);
  const primera = plan.lunes <= lunesActual;
  const ultima = plan.lunes >= sumarDias(lunesActual, 28);

  const [diaMovil, setDiaMovil] = useState(dias.includes(plan.hoy) ? plan.hoy : plan.lunes);
  const [responsable, setResponsable] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [soloEspeciales, setSoloEspeciales] = useState(false);
  const [llegada, setLlegada] = useState<PlanLlegada | null>(null);
  const llegadasDe = (fecha: string) => plan.porLlegar.filter((l) => l.fecha === fecha);
  const hayLlegadasSemana = dias.some((d) => llegadasDe(d).length > 0);
  const domingoSiguiente = sumarDias(plan.lunes, 13);
  /** Cuándo llega, en palabras: atrasado, sin fecha, esta semana o la siguiente. */
  const cuando = (l: PlanLlegada) =>
    l.fecha === null
      ? { texto: "Sin fecha", tono: "text-texto" }
      : l.fecha < plan.lunes
        ? { texto: `${fechaCorta(l.fecha)} · atrasado`, tono: "text-peligro" }
        : { texto: `${diaLargo(l.fecha)}${l.fecha > dias[6] ? " · semana siguiente" : ""}`, tono: "text-texto" };

  const responsables = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const a of plan.acuarios) if (a.responsableId) mapa.set(a.responsableId, a.responsableNombre ?? "—");
    return [...mapa].sort((x, y) => x[1].localeCompare(y[1], "es"));
  }, [plan.acuarios]);

  const acuarios = plan.acuarios.filter(
    (a) =>
      (!responsable || a.responsableId === responsable) &&
      (!busqueda || a.codigo.toLowerCase().includes(busqueda.trim().toLowerCase())) &&
      (!soloEspeciales || tieneAlgoEspecial(a)),
  );

  const consulta = new URLSearchParams({ semana: plan.lunes, ...(responsable ? { responsableId: responsable } : {}) }).toString();
  const rango = `${fechaCorta(plan.lunes)} al ${fechaCorta(sumarDias(plan.lunes, 6))}`;
  const navegacion = "inline-flex size-10 items-center justify-center rounded-lg border border-borde text-texto hover:bg-superficie-alterna";

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Planificador semanal"
        descripcion={`Alimentación, ayunos (llegada, tratamiento y ${plan.horasAyuno} h antes de cada vuelo), medicación y cambios de agua por acuario.`}
        acciones={
          <div className="flex flex-wrap gap-2">
            <a href={`/archivos/sanidad/planificador/pdf?${consulta}`} target="_blank" rel="noopener" className={botonSecundarioClass}>
              <FileText className="size-4" aria-hidden /> PDF
            </a>
            <a href={`/archivos/sanidad/planificador/excel?${consulta}`} className={botonSecundarioClass}>
              <FileSpreadsheet className="size-4" aria-hidden /> Excel
            </a>
          </div>
        }
      />

      <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
        <div className="flex items-center gap-2">
          {primera ? (
            <span className={`${navegacion} opacity-40`} aria-hidden>
              <ChevronLeft className="size-5" />
            </span>
          ) : (
            <Link href={`?semana=${sumarDias(plan.lunes, -7)}`} className={navegacion} aria-label="Semana anterior">
              <ChevronLeft className="size-5" aria-hidden />
            </Link>
          )}
          <div className="min-w-0 text-center">
            <p className="text-sm font-semibold text-texto">Semana del {rango}</p>
            {!primera && (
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
            <Link href={`?semana=${sumarDias(plan.lunes, 7)}`} className={navegacion} aria-label="Semana siguiente">
              <ChevronRight className="size-5" aria-hidden />
            </Link>
          )}
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <label className="flex flex-col gap-1.5 text-sm text-texto">
            Responsable
            <select className={selectClass} value={responsable} onChange={(e) => setResponsable(e.target.value)}>
              <option value="">Todos</option>
              {responsables.map(([id, nombre]) => (
                <option key={id} value={id}>
                  {nombre}
                </option>
              ))}
            </select>
          </label>
          <label className="flex flex-col gap-1.5 text-sm text-texto">
            Acuario
            <input className={inputClass} value={busqueda} onChange={(e) => setBusqueda(e.target.value)} placeholder="A-12" />
          </label>
          <label className="flex items-center gap-2 text-sm text-texto sm:self-end sm:pb-2.5">
            <input type="checkbox" className="size-5 rounded accent-[var(--acento)]" checked={soloEspeciales} onChange={(e) => setSoloEspeciales(e.target.checked)} />
            Solo con ayuno, medicación o vuelo
          </label>
        </div>
      </div>

      {plan.avisos.length > 0 && (
        <div className="flex flex-col gap-1 rounded-lg border border-borde bg-advertencia-fondo p-3 text-sm text-advertencia-texto">
          {plan.avisos.map((a) => (
            <p key={a} className="flex items-start gap-2">
              <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden /> {a}
            </p>
          ))}
        </div>
      )}

      {/* Celular: un día a la vez. */}
      <div className="flex flex-col gap-4 md:hidden">
        <div className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1" role="tablist" aria-label="Día de la semana">
          {dias.map((d) => (
            <button
              key={d}
              type="button"
              role="tab"
              aria-selected={d === diaMovil}
              onClick={() => setDiaMovil(d)}
              className={`min-h-11 shrink-0 rounded-lg border px-3 text-sm capitalize ${
                d === diaMovil ? "border-acento bg-acento text-acento-texto" : "border-borde text-texto"
              }`}
            >
              {diaSemana(d)}
              {d === plan.hoy && <span className="sr-only"> (hoy)</span>}
            </button>
          ))}
        </div>
        {llegadasDe(diaMovil).length > 0 && (
          <section aria-label="Llegadas del día" className="flex flex-col gap-2">
            {llegadasDe(diaMovil).map((l) => (
              <BotonLlegada key={l.pedidoId} l={l} onAbrir={setLlegada} />
            ))}
          </section>
        )}
        {acuarios.length === 0 && <p className="text-sm text-texto-suave">No hay acuarios con peces o tareas para mostrar.</p>}
        {acuarios.map((a) => {
          const dia = a.dias.find((x) => x.fecha === diaMovil)!;
          return (
            <article key={a.acuarioId} className="flex flex-col gap-2 rounded-lg border border-borde bg-superficie p-3">
              <header className="flex items-baseline justify-between gap-2">
                <h2 className="flex items-center gap-1.5 font-semibold text-texto">
                  {a.codigo} <InsigniaZona color={a.zona} corta />
                  <span className="text-xs font-normal text-texto-suave">{textoFactor(a.factor)}</span>
                </h2>
                <span className="text-xs text-texto-suave">
                  {num(dia.peces, 0)} {dia.peces === 1 ? "pez" : "peces"}{a.responsableNombre ? ` · ${a.responsableNombre}` : ""}
                </span>
              </header>
              <CeldaDia dia={dia} />
            </article>
          );
        })}
      </div>

      {/* Escritorio: la semana completa. */}
      <div className="hidden overflow-x-auto rounded-lg border border-borde md:block">
        <table className="w-full min-w-[960px] border-collapse text-sm">
          <thead className="border-b border-borde bg-superficie-alterna">
            <tr>
              <th scope="col" className="sticky left-0 z-10 w-32 bg-superficie-alterna px-3 py-2 text-left font-semibold text-texto">
                Acuario
              </th>
              {dias.map((d) => (
                <th
                  key={d}
                  scope="col"
                  className={`px-2 py-2 text-left font-semibold capitalize ${d === plan.hoy ? "bg-acento-suave text-acento" : "text-texto"}`}
                >
                  {diaSemana(d)}
                  {d === plan.hoy && <span className="ml-1 text-xs font-normal">(hoy)</span>}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {hayLlegadasSemana && (
              <tr className="border-b border-borde align-top">
                <th scope="row" className="sticky left-0 z-10 bg-superficie px-3 py-2 text-left font-normal">
                  <span className="flex items-center gap-1.5 font-semibold text-texto">
                    <PackageOpen className="size-4" aria-hidden /> Llegadas
                  </span>
                  <span className="block text-xs text-texto-suave">Pedidos a proveedor</span>
                </th>
                {dias.map((d) => (
                  <td key={d} className={`px-2 py-2 ${d === plan.hoy ? "bg-acento-suave/40" : ""}`}>
                    <div className="flex flex-col gap-1">
                      {llegadasDe(d).map((l) => (
                        <BotonLlegada key={l.pedidoId} l={l} onAbrir={setLlegada} />
                      ))}
                    </div>
                  </td>
                ))}
              </tr>
            )}
            {acuarios.length === 0 && (
              <tr>
                <td colSpan={8} className="px-3 py-6 text-center text-texto-suave">
                  No hay acuarios con peces o tareas para mostrar.
                </td>
              </tr>
            )}
            {acuarios.map((a) => (
              <tr key={a.acuarioId} className="border-b border-borde align-top last:border-b-0">
                <th scope="row" className="sticky left-0 z-10 bg-superficie px-3 py-2 text-left font-normal">
                  <span className="flex items-center gap-1.5 font-semibold text-texto">
                    {a.codigo} <InsigniaZona color={a.zona} corta />
                  </span>
                  <span className="block text-xs text-texto-suave">{num(a.peces, 0)} {a.peces === 1 ? "pez" : "peces"}</span>
                  {a.responsableNombre && <span className="block text-xs text-texto-suave">{a.responsableNombre}</span>}
                  <span className="block text-xs text-texto-suave">
                    {a.litros !== null ? `${num(a.litros, 0)} L · ` : ""}
                    {textoFactor(a.factor)}
                    {a.horasAyuno > 48 ? ` · ayuno ${a.horasAyuno} h` : ""}
                  </span>
                </th>
                {a.dias.map((d) => (
                  <td key={d.fecha} className={`w-[12%] px-2 py-2 ${d.fecha === plan.hoy ? "bg-acento-suave/40" : ""}`}>
                    <CeldaDia dia={d} />
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {plan.porLlegar.length > 0 && (
        <section className="flex flex-col gap-3">
          <h2 className="flex items-center gap-2 text-base font-semibold text-texto">
            <PackageOpen className="size-5" aria-hidden /> Llegadas de las dos semanas
            <span className="text-sm font-normal text-texto-suave">
              ({fechaCorta(plan.lunes)} al {fechaCorta(domingoSiguiente)})
            </span>
          </h2>
          <ul className="flex flex-col gap-2">
            {plan.porLlegar.map((l) => {
              const c = cuando(l);
              return (
                <li key={l.pedidoId}>
                  <button
                    type="button"
                    onClick={() => setLlegada(l)}
                    aria-label={`Ver lo que llega de ${l.procedencia}, pedido ${l.pedidoCodigo}`}
                    className="flex w-full flex-col gap-0.5 rounded-lg border border-borde bg-superficie p-3 text-left text-sm hover:bg-superficie-alterna sm:flex-row sm:items-center sm:gap-3"
                  >
                    <span className={`font-semibold sm:w-60 sm:shrink-0 ${c.tono}`}>{c.texto}</span>
                    <span className="font-semibold text-texto">Llega {l.procedencia}</span>
                    <span className="text-texto-suave">
                      {num(l.peces, 0)} peces · {l.lineas.length} {l.lineas.length === 1 ? "especie" : "especies"} · {l.pedidoCodigo} ·{" "}
                      {l.proveedor}
                    </span>
                  </button>
                </li>
              );
            })}
          </ul>
        </section>
      )}

      <Dialogo
        titulo={llegada ? `Llega ${llegada.procedencia}` : "Llegada"}
        abierto={llegada !== null}
        onCerrar={() => setLlegada(null)}
        ancho="max-w-2xl"
      >
        {llegada ? <DetalleLlegada l={llegada} hoy={plan.hoy} /> : null}
      </Dialogo>
    </div>
  );
}
