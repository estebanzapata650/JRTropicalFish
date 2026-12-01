"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState, useTransition } from "react";
import { Plus, Search } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { Campo, EncabezadoTabla, Etiqueta, TablaResponsive } from "@/components/campos";
import { PageHeader } from "@/components/PageHeader";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { ESTADOS_COTIZACION, tonoCotizacion, type Cotizacion, type Oportunidad } from "@/lib/crm";
import { botonPrimarioClass, botonSecundarioClass, inputClass, selectClass } from "@/lib/estilos";
import { dinero, fecha } from "@/lib/formato";
import { guardarCotizacionAction } from "../actions";

/** Lista de cotizaciones; «Nueva» la crea en una oportunidad y abre el editor. */
export function CotizacionesCliente({
  cotizaciones,
  oportunidades,
  oportunidadFiltro,
  puedeVender,
}: {
  cotizaciones: Cotizacion[];
  oportunidades: { id: string; nombre: string; detalle: string }[];
  oportunidadFiltro: Oportunidad | null;
  puedeVender: boolean;
}) {
  const [busqueda, setBusqueda] = useState("");
  const [estado, setEstado] = useState("todas");
  const [nueva, setNueva] = useState(false);
  const router = useRouter();
  const visibles = useMemo(() => {
    const t = busqueda.trim().toLowerCase();
    return cotizaciones.filter(
      (c) =>
        (estado === "todas" || (estado === "vigentes" ? ["borrador", "enviada"].includes(c.estado) : c.estado === estado)) &&
        (!t || [c.codigo, c.clienteNombre, c.oportunidadCodigo, c.comercialNombre].some((v) => v.toLowerCase().includes(t))),
    );
  }, [cotizaciones, busqueda, estado]);

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo={oportunidadFiltro ? `Cotizaciones de ${oportunidadFiltro.codigo}` : "Cotizaciones"}
        descripcion={
          oportunidadFiltro
            ? `${oportunidadFiltro.clienteNombre} · ${oportunidadFiltro.moneda}`
            : "Lo que se le propone al cliente antes de la venta. Al aprobarla se crean la venta, el pedido y el embarque."
        }
        acciones={
          <div className="flex flex-wrap gap-2">
            {oportunidadFiltro ? (
              <Link href="/crm/cotizaciones" className={botonSecundarioClass}>
                Ver todas
              </Link>
            ) : null}
            {puedeVender ? (
              <button type="button" onClick={() => setNueva(true)} className={`${botonPrimarioClass} gap-2`}>
                <Plus className="size-4" aria-hidden /> Nueva cotización
              </button>
            ) : null}
          </div>
        }
      />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-[1fr_auto]">
        <label className="relative">
          <span className="sr-only">Buscar cotización</span>
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-texto-tenue" aria-hidden />
          <input value={busqueda} onChange={(e) => setBusqueda(e.target.value)} placeholder="Código, cliente, oportunidad o comercial…" className={`${inputClass} pl-9`} />
        </label>
        <select aria-label="Estado" value={estado} onChange={(e) => setEstado(e.target.value)} className={`${selectClass} sm:w-52`}>
          <option value="vigentes">Borrador y enviadas</option>
          <option value="todas">Todas</option>
          {Object.entries(ESTADOS_COTIZACION).map(([v, t]) => (
            <option key={v} value={v}>
              {t}
            </option>
          ))}
        </select>
      </div>

      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr className="text-texto-suave">
            <th className="px-3 py-2 font-medium">Cotización</th>
            <th className="hidden px-3 py-2 font-medium md:table-cell">Fecha · comercial</th>
            <th className="px-3 py-2 text-right font-medium">Total</th>
            <th className="px-3 py-2 font-medium">Estado</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {visibles.map((c) => (
            <tr
              key={c.id}
              onClick={(e) => {
                if (!(e.target as HTMLElement).closest("a")) router.push(`/crm/cotizaciones/${c.id}`);
              }}
              className="cursor-pointer border-b border-borde align-top last:border-0 hover:bg-acento-suave"
            >
              <td className="px-3 py-2">
                <Link href={`/crm/cotizaciones/${c.id}`} className="font-medium whitespace-nowrap text-acento hover:underline">
                  {c.codigo}
                  {c.version > 1 ? ` · v${c.version}` : ""}
                </Link>
                <p className="text-sm text-texto">{c.clienteNombre}</p>
                <p className="text-xs text-texto-suave">
                  {c.oportunidadCodigo} · {c.lineas} {c.lineas === 1 ? "especie" : "especies"}
                  {c.ventaCodigo ? ` · venta ${c.ventaCodigo}` : ""}
                </p>
              </td>
              <td className="hidden px-3 py-2 whitespace-nowrap text-texto md:table-cell">
                {fecha(c.fecha)}
                <p className="text-xs text-texto-suave">{c.comercialNombre}</p>
              </td>
              <td className="px-3 py-2 text-right whitespace-nowrap tabular-nums text-texto">{dinero(c.total, c.moneda)}</td>
              <td className="px-3 py-2">
                <Etiqueta texto={ESTADOS_COTIZACION[c.estado] ?? c.estado} tono={tonoCotizacion(c.estado)} />
              </td>
            </tr>
          ))}
          {visibles.length === 0 ? (
            <tr>
              <td colSpan={4} className="px-3 py-8 text-center text-texto-suave">
                {cotizaciones.length === 0 ? "Aún no hay cotizaciones. Se arman desde Disponibilidad o con «Nueva cotización»." : "Ninguna cotización con ese filtro."}
              </td>
            </tr>
          ) : null}
        </tbody>
      </TablaResponsive>

      <Dialogo titulo="Nueva cotización" abierto={nueva} onCerrar={() => setNueva(false)}>
        {nueva ? <FormNueva oportunidades={oportunidades} inicial={oportunidadFiltro?.id ?? ""} onCancelar={() => setNueva(false)} /> : null}
      </Dialogo>
    </div>
  );
}

function FormNueva({ oportunidades, inicial, onCancelar }: { oportunidades: { id: string; nombre: string; detalle: string }[]; inicial: string; onCancelar: () => void }) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [oportunidad, setOportunidad] = useState(oportunidades.some((o) => o.id === inicial) ? inicial : "");
  const [error, setError] = useState<string | null>(null);
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        iniciar(async () => {
          const r = await guardarCotizacionAction(null, { oportunidadId: oportunidad, listaPreciosId: null, validaHasta: null, notas: null, lineas: [] });
          if (r.error) setError(r.error);
          else router.push(`/crm/cotizaciones/${(r.datos as { id: string }).id}`);
        });
      }}
    >
      <Campo label="Oportunidad" htmlFor="nueva-op" hint="Las especies se agregan en el editor (o desde Disponibilidad).">
        <SelectorBuscable id="nueva-op" opciones={oportunidades} valor={oportunidad} onChange={setOportunidad} placeholder="Código o cliente…" />
      </Campo>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" onClick={onCancelar} className={botonSecundarioClass}>
          Cancelar
        </button>
        <button type="submit" disabled={pendiente || !oportunidad} className={botonPrimarioClass}>
          {pendiente ? "Creando…" : "Crear"}
        </button>
      </div>
    </form>
  );
}
