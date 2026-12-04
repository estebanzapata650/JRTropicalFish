"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { AlertTriangle, ArrowDown, ArrowUp, Check, ChevronDown, CircleDashed, Clock, PackageX, Truck, Warehouse } from "lucide-react";
import { EncabezadoTabla, TablaResponsive } from "@/components/campos";
import type { DisponibilidadCargue, DisponibilidadEspecieCargue, EmbarqueDetalle, EstadoCargue, FilaCargue, TipoBolsa } from "@/lib/exportaciones";
import { ESTADOS_CARGUE } from "@/lib/exportaciones";
import { botonPrimarioClass, botonSecundarioClass, inputClass, selectClass } from "@/lib/estilos";
import { fecha, fechaHora } from "@/lib/formato";
import { useDetalle } from "../../compras/useDetalle";
import { fijarReservaAction } from "../../sanidad/actions";
import { guardarOrdenCargueAction } from "../actions";
import { Aviso, BotonesDocumento, CampoFila } from "./comun";

type Fila = {
  productoId: string;
  productoCodigo: string;
  especie: string;
  cantidad: number;
  cantidadAdicion: number;
  caja: string;
  cajas: string;
  tipoBolsaId: string;
  cantidadBolsa: string;
  nota: string;
};

const aFila = (f: FilaCargue): Fila => ({
  productoId: f.productoId,
  productoCodigo: f.productoCodigo,
  especie: f.especie,
  cantidad: f.cantidad,
  cantidadAdicion: f.cantidadAdicion,
  caja: f.caja ?? "",
  cajas: f.cajas === null ? "" : String(f.cajas),
  tipoBolsaId: f.tipoBolsaId ?? "",
  cantidadBolsa: f.cantidadBolsa ?? "",
  nota: f.nota ?? "",
});

const texto = (v: string) => (v.trim() === "" ? null : v.trim());
const entero = (n: number) => n.toLocaleString("es-CO");

/** Bolsas que salen con un número fijo de peces por bolsa ("25" → total ÷ 25, hacia arriba). Con rango o texto, nada. */
const bolsasEstimadas = (cantidad: number, pecesPorBolsa: string) => {
  const t = pecesPorBolsa.trim();
  if (!/^\d+$/.test(t)) return null;
  const n = Number(t);
  return n > 0 && cantidad > 0 ? Math.ceil(cantidad / n) : null;
};

type Props = {
  d: EmbarqueDetalle;
  /** Puede editar la orden (empacar o gestionar, embarque editable). */
  puede: boolean;
  bolsas: TipoBolsa[];
  /** Tiene inventario:leer: ve acuarios, estado y lo que viene en camino. */
  verInventario: boolean;
  /** Tiene pedidos:despachar: reserva acuarios. */
  puedeReservar: boolean;
};

/**
 * Paso 4: la orden de cargue la arma bodega a mano con el inventario a la vista. Sale del pedido (preinvoice + adiciones);
 * por cada especie se ve su estado (reservada, disponible, en camino, enferma, sin stock), se reservan los acuarios de donde
 * sale y se escribe la caja, cuántas cajas ocupa, el empaque (tipo de bolsa), la cantidad por bolsa y notas, en el orden en
 * que se carga. No cambia precios ni cantidades; se puede ajustar con la preinvoice aprobada hasta facturar.
 */
export function PasoOrdenCargue({ d, puede, bolsas, verInventario, puedeReservar }: Props) {
  const [version, setVersion] = useState(0);
  const disponibilidad = useDetalle<DisponibilidadCargue>(
    verInventario ? `/api/exportaciones/embarques/${d.embarque.id}/orden-cargue/disponibilidad` : null,
    version,
  );
  const orden = d.cargue;
  if (!orden || orden.filas.length === 0) {
    return <p className="text-sm text-texto-suave">El pedido no tiene especies. Agrégalas en el paso 1.</p>;
  }

  const porProducto = new Map((disponibilidad.datos?.especies ?? []).map((e) => [e.productoId, e]));
  const inventario: Inventario = {
    visible: verInventario,
    cargando: disponibilidad.cargando,
    error: disponibilidad.error ?? null,
    porProducto,
    reservar: puedeReservar && !!disponibilidad.datos?.puedeReservar,
    recargar: () => setVersion((v) => v + 1),
  };

  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-texto-suave">
        La arma bodega con el pedido y sus adiciones, mirando el inventario: reserva los acuarios de donde sale cada especie y
        anota la caja, cuántas cajas ocupa, el empaque y la cantidad por bolsa. Precios y cantidades no cambian aquí.
        {orden.actualizadoPor ? ` Última modificación: ${orden.actualizadoPor}, ${fechaHora(orden.actualizadoEn)}.` : ""}
      </p>
      {verInventario && disponibilidad.datos?.motivo ? <Aviso texto={disponibilidad.datos.motivo} error /> : null}
      {inventario.error ? <Aviso texto={`No se pudo cargar el inventario: ${inventario.error}`} error /> : null}
      {puede ? (
        <Editor key={`${orden.actualizadoEn ?? "nueva"}`} d={d} bolsas={bolsas} inventario={inventario} />
      ) : (
        <SoloLectura filas={orden.filas} inventario={inventario} />
      )}
      <BotonesDocumento embarqueId={d.embarque.id} tipo="orden_cargue" correoCliente={null} puedeEnviar={false} />
    </div>
  );
}

type Inventario = {
  visible: boolean;
  cargando: boolean;
  error: string | null;
  porProducto: Map<string, DisponibilidadEspecieCargue>;
  reservar: boolean;
  recargar: () => void;
};

function Editor({ d, bolsas, inventario }: { d: EmbarqueDetalle; bolsas: TipoBolsa[]; inventario: Inventario }) {
  const router = useRouter();
  const [filas, setFilas] = useState<Fila[]>(() => (d.cargue?.filas ?? []).map(aFila));
  const [abierta, setAbierta] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<{ texto: string; error: boolean } | null>(null);
  const [guardando, iniciar] = useTransition();
  const guardadas = new Map((d.cargue?.filas ?? []).map((f) => [f.productoId, f]));
  const cambiar = (i: number, cambio: Partial<Fila>) => setFilas((fs) => fs.map((f, j) => (j === i ? { ...f, ...cambio } : f)));
  const mover = (i: number, delta: number) =>
    setFilas((fs) => {
      const j = i + delta;
      if (j < 0 || j >= fs.length) return fs;
      const copia = [...fs];
      [copia[i], copia[j]] = [copia[j], copia[i]];
      return copia;
    });
  const totalCajas = filas.reduce((s, f) => s + (Number(f.cajas.replace(",", ".")) || 0), 0);

  const guardar = () =>
    iniciar(async () => {
      const r = await guardarOrdenCargueAction(
        d.embarque.id,
        filas.map((f) => ({
          productoId: f.productoId,
          caja: texto(f.caja),
          cajas: f.cajas.trim() === "" ? null : Number(f.cajas.replace(",", ".")),
          tipoBolsaId: f.tipoBolsaId || null,
          cantidadBolsa: texto(f.cantidadBolsa),
          nota: texto(f.nota),
        })),
      );
      setMensaje(r.error ? { texto: r.error, error: true } : { texto: "Orden de cargue guardada.", error: false });
      if (!r.error) router.refresh();
    });

  return (
    <div className="flex flex-col gap-3">
      <ol className="flex flex-col gap-3">
        {filas.map((f, i) => {
          const especie = inventario.porProducto.get(f.productoId);
          const guardada = guardadas.get(f.productoId);
          const panelId = `acuarios-${f.productoId}`;
          return (
            <li
              key={f.productoId}
              className="grid grid-cols-2 gap-2 rounded-md border border-borde p-3 lg:grid-cols-[minmax(12rem,2fr)_5rem_4.5rem_8rem_7rem_1.5fr_auto] lg:items-end"
            >
              <div className="col-span-2 flex min-w-0 flex-col gap-1 lg:col-span-1 lg:self-center">
                <span className="text-sm text-texto">
                  <span className="mr-1 font-mono text-xs text-texto-suave">{f.productoCodigo}</span>
                  {f.especie}
                </span>
                <span className="text-xs text-texto-suave">
                  {entero(f.cantidad)} peces
                  {f.cantidadAdicion > 0 ? <span className="text-advertencia-texto"> · incluye {entero(f.cantidadAdicion)} de adición</span> : null}
                  {(() => {
                    const bolsas = bolsasEstimadas(f.cantidad, f.cantidadBolsa);
                    return bolsas === null ? null : <span className="text-texto"> · ≈ {entero(bolsas)} {bolsas === 1 ? "bolsa" : "bolsas"}</span>;
                  })()}
                </span>
                <ResumenEspecie especie={especie} inventario={inventario} acuarios={guardada?.acuarios ?? null} />
              </div>
              <CampoFila etiqueta="Caja n.º" cabecera={i === 0}>
                <input aria-label={`Caja de ${f.productoCodigo}`} placeholder={i === 0 ? "4 - 7" : undefined} maxLength={30} value={f.caja} onChange={(e) => cambiar(i, { caja: e.target.value })} className={inputClass} />
              </CampoFila>
              <CampoFila etiqueta="Cajas" cabecera={i === 0}>
                <input
                  aria-label={`Cajas que ocupa ${f.productoCodigo}`}
                  type="number"
                  inputMode="decimal"
                  min={0}
                  max={100}
                  step="0.01"
                  placeholder={i === 0 ? "1" : undefined}
                  value={f.cajas}
                  onChange={(e) => cambiar(i, { cajas: e.target.value })}
                  className={inputClass}
                />
              </CampoFila>
              <CampoFila etiqueta="Empaque" cabecera={i === 0}>
                <select aria-label={`Empaque de ${f.productoCodigo}`} value={f.tipoBolsaId} onChange={(e) => cambiar(i, { tipoBolsaId: e.target.value })} className={selectClass}>
                  <option value="">—</option>
                  {bolsas
                    .filter((b) => b.activo || b.id === f.tipoBolsaId)
                    .map((b) => (
                      <option key={b.id} value={b.id}>
                        {b.nombre}
                      </option>
                    ))}
                </select>
              </CampoFila>
              <CampoFila etiqueta="Peces por bolsa" cabecera={i === 0}>
                <input aria-label={`Peces por bolsa de ${f.productoCodigo}`} placeholder={i === 0 ? "500 - 600" : undefined} maxLength={50} value={f.cantidadBolsa} onChange={(e) => cambiar(i, { cantidadBolsa: e.target.value })} className={inputClass} />
              </CampoFila>
              <CampoFila etiqueta="Notas" cabecera={i === 0} className="col-span-2 lg:col-span-1">
                <input aria-label={`Notas de ${f.productoCodigo}`} maxLength={300} value={f.nota} onChange={(e) => cambiar(i, { nota: e.target.value })} className={inputClass} />
              </CampoFila>
              <div className="col-span-2 flex items-center justify-between gap-1 lg:col-span-1 lg:justify-end">
                {inventario.visible ? (
                  <button
                    type="button"
                    onClick={() => setAbierta((a) => (a === f.productoId ? null : f.productoId))}
                    aria-expanded={abierta === f.productoId}
                    aria-controls={panelId}
                    aria-label={`Acuarios de ${f.productoCodigo}`}
                    className="inline-flex h-10 items-center gap-1 rounded-md border border-borde px-3 text-sm text-texto hover:bg-acento-suave"
                  >
                    <Warehouse className="size-4" aria-hidden />
                    Acuarios
                    <ChevronDown className={`size-4 transition-transform ${abierta === f.productoId ? "rotate-180" : ""}`} aria-hidden />
                  </button>
                ) : (
                  <span />
                )}
                <span className="flex gap-1">
                  <button
                    type="button"
                    onClick={() => mover(i, -1)}
                    disabled={i === 0}
                    aria-label={`Subir ${f.productoCodigo}`}
                    className="inline-flex size-10 items-center justify-center rounded-md text-texto-suave hover:bg-acento-suave disabled:opacity-30"
                  >
                    <ArrowUp className="size-4" aria-hidden />
                  </button>
                  <button
                    type="button"
                    onClick={() => mover(i, 1)}
                    disabled={i === filas.length - 1}
                    aria-label={`Bajar ${f.productoCodigo}`}
                    className="inline-flex size-10 items-center justify-center rounded-md text-texto-suave hover:bg-acento-suave disabled:opacity-30"
                  >
                    <ArrowDown className="size-4" aria-hidden />
                  </button>
                </span>
              </div>
              {abierta === f.productoId ? (
                <div id={panelId} className="col-span-full">
                  <PanelAcuarios key={`${especie?.reservado ?? "-"}-${especie?.libre ?? "-"}`} codigo={f.productoCodigo} especie={especie} inventario={inventario} />
                </div>
              ) : null}
            </li>
          );
        })}
      </ol>
      <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-sm text-texto-suave">
          {filas.length} especies · {totalCajas.toLocaleString("es-CO", { maximumFractionDigits: 2 })} cajas
        </p>
        <button type="button" disabled={guardando} onClick={guardar} className={`${botonPrimarioClass} w-full sm:w-auto`}>
          {guardando ? "Guardando…" : "Guardar orden de cargue"}
        </button>
      </div>
      {mensaje ? <Aviso texto={mensaje.texto} error={mensaje.error} /> : null}
    </div>
  );
}

const ESTILO_ESTADO: Record<EstadoCargue, { clase: string; Icono: typeof Check }> = {
  reservado: { clase: "bg-exito-fondo text-exito-texto", Icono: Check },
  parcial: { clase: "bg-advertencia-fondo text-advertencia-texto", Icono: CircleDashed },
  disponible: { clase: "bg-info-fondo text-info-texto", Icono: Warehouse },
  en_camino: { clase: "bg-advertencia-fondo text-advertencia-texto", Icono: Truck },
  por_ubicar: { clase: "bg-neutro-fondo text-neutro-texto", Icono: Clock },
  no_disponible: { clase: "bg-peligro/15 text-peligro", Icono: AlertTriangle },
  sin_stock: { clase: "bg-peligro/15 text-peligro", Icono: PackageX },
};

function Insignia({ estado }: { estado: EstadoCargue }) {
  const { clase, Icono } = ESTILO_ESTADO[estado];
  return (
    <span className={`inline-flex w-fit items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium ${clase}`}>
      <Icono className="size-3.5" aria-hidden />
      {ESTADOS_CARGUE[estado]}
    </span>
  );
}

/** Estado de la especie, cuánto hay reservado y de qué acuarios (las reservas del pedido). */
function ResumenEspecie({ especie, inventario, acuarios }: { especie: DisponibilidadEspecieCargue | undefined; inventario: Inventario; acuarios: string | null }) {
  if (!inventario.visible) return acuarios ? <span className="text-xs text-texto-suave">Acuarios: {acuarios}</span> : null;
  if (!especie) return inventario.cargando ? <span className="text-xs text-texto-tenue">Revisando inventario…</span> : null;
  return (
    <span className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-texto-suave">
      <Insignia estado={especie.estado} />
      <span>
        Reservado {entero(especie.reservado)} de {entero(especie.cantidad)}
        {especie.libre > 0 ? ` · ${entero(especie.libre)} libres` : ""}
        {especie.enCamino > 0 ? ` · ${entero(especie.enCamino)} en camino` : ""}
      </span>
      {acuarios ? <span className="basis-full text-texto">{acuarios}</span> : null}
    </span>
  );
}

/**
 * Acuarios de una especie: lo sano libre se reserva aquí (reservas de despacho: validan stock, tratamiento y cantidad del
 * pedido); lo enfermo, en tratamiento o por ubicar se ve sin poder reservarse; abajo, lo que viene de proveedores.
 */
function PanelAcuarios({ codigo, especie, inventario }: { codigo: string; especie: DisponibilidadEspecieCargue | undefined; inventario: Inventario }) {
  const router = useRouter();
  const clave = (a: { loteId: string; acuarioId: string | null; condicion: string }) => `${a.loteId}|${a.acuarioId ?? ""}|${a.condicion}`;
  const [valores, setValores] = useState<Record<string, string>>(() =>
    Object.fromEntries((especie?.acuarios ?? []).map((a) => [clave(a), a.reservadoEste > 0 ? String(a.reservadoEste) : ""])),
  );
  const [mensaje, setMensaje] = useState<{ texto: string; error: boolean } | null>(null);
  const [guardando, iniciar] = useTransition();

  if (!especie) {
    return <p className="rounded-md bg-superficie-alterna p-3 text-sm text-texto-suave">{inventario.cargando ? "Revisando inventario…" : "Sin información de inventario."}</p>;
  }

  const cambios = especie.acuarios.filter((a) => a.acuarioId && (Number(valores[clave(a)] || 0) || 0) !== a.reservadoEste);
  const reservar = () =>
    iniciar(async () => {
      for (const a of cambios) {
        const r = await fijarReservaAction(a.lineaId, a.loteId, a.acuarioId!, Number(valores[clave(a)] || 0) || 0);
        if (r.error) {
          setMensaje({ texto: `${a.acuarioCodigo}: ${r.error}`, error: true });
          inventario.recargar();
          router.refresh();
          return;
        }
      }
      setMensaje({ texto: "Reservas guardadas.", error: false });
      inventario.recargar();
      router.refresh();
    });

  const motivo = (a: DisponibilidadEspecieCargue["acuarios"][number]) =>
    a.acuarioId === null ? "Por ubicar" : a.condicion !== "sano" ? "Enfermo" : a.liberacion ? `En tratamiento hasta ${fecha(a.liberacion)}` : null;

  return (
    <div className="flex flex-col gap-3 rounded-md bg-superficie-alterna p-3">
      {especie.acuarios.length === 0 ? (
        <p className="text-sm text-texto-suave">No hay {codigo} en bodega.</p>
      ) : (
        <ul className="flex flex-col gap-2 md:gap-0">
          <li aria-hidden className="hidden grid-cols-[6rem_7rem_5rem_6rem_1fr_8rem] gap-3 px-2 pb-1 text-xs font-medium text-texto-suave md:grid">
            <span>Acuario</span>
            <span>Lote</span>
            <span className="text-right">Días</span>
            <span className="text-right">Libre</span>
            <span>Estado</span>
            <span>Reservar aquí</span>
          </li>
          {especie.acuarios.map((a) => {
            const bloqueo = motivo(a);
            return (
              <li
                key={clave(a)}
                className="grid grid-cols-2 items-center gap-2 rounded-md border border-borde bg-superficie p-2 md:grid-cols-[6rem_7rem_5rem_6rem_1fr_8rem] md:gap-3 md:rounded-none md:border-0 md:border-b md:bg-transparent md:last:border-0"
              >
                <span className="font-medium text-texto">{a.acuarioCodigo ?? "—"}</span>
                <span className="text-right font-mono text-xs text-texto-suave md:text-left">{a.loteCodigo}</span>
                <span className="text-xs text-texto-suave md:text-right md:text-sm">
                  <span className="md:hidden">Días: </span>
                  {a.diasEnBodega}
                </span>
                <span className="text-right text-sm tabular-nums text-texto">
                  <span className="text-xs text-texto-suave md:hidden">{bloqueo ? "Hay: " : "Libre: "}</span>
                  {entero(bloqueo ? a.cantidad : a.reservable)}
                  {a.reservadoOtros > 0 ? <span className="block text-xs text-texto-suave">{entero(a.reservadoOtros)} reservados a otros</span> : null}
                </span>
                <span className="col-span-2 text-xs md:col-span-1">
                  {bloqueo ? <span className={a.acuarioId === null ? "text-texto-suave" : "text-peligro"}>{bloqueo}</span> : <span className="text-exito-texto">Sano</span>}
                </span>
                <span className="col-span-2 md:col-span-1">
                  {bloqueo ? (
                    <span className="text-xs text-texto-tenue">No se reserva</span>
                  ) : (
                    <input
                      aria-label={`Reservar ${codigo} en ${a.acuarioCodigo}`}
                      type="number"
                      inputMode="numeric"
                      min={0}
                      max={a.reservable}
                      step={1}
                      disabled={!inventario.reservar || guardando}
                      value={valores[clave(a)] ?? ""}
                      placeholder="0"
                      onChange={(e) => setValores((v) => ({ ...v, [clave(a)]: e.target.value }))}
                      className={`${inputClass} h-10`}
                    />
                  )}
                </span>
              </li>
            );
          })}
        </ul>
      )}
      {especie.pedidos.length > 0 ? (
        <div className="flex flex-col gap-1">
          <p className="flex items-center gap-1 text-xs font-medium text-texto">
            <Truck className="size-3.5" aria-hidden /> En camino
          </p>
          <ul className="flex flex-col gap-1 text-sm text-texto-suave">
            {especie.pedidos.map((p) => (
              <li key={`${p.pedidoCodigo}-${p.estado}`}>
                <span className="font-mono text-xs">{p.pedidoCodigo}</span> · {p.proveedorNombre} · {entero(p.pendiente)} peces
                {p.fechaEstimadaLlegada ? ` · llega ${fecha(p.fechaEstimadaLlegada)}` : " · sin fecha estimada"}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      {inventario.reservar && especie.acuarios.some((a) => a.reservable > 0 || a.reservadoEste > 0) ? (
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-xs text-texto-suave">La reserva aparta los peces para este pedido: cuenta para el ayuno antes del vuelo y para el despacho.</p>
          <button type="button" disabled={guardando || cambios.length === 0} onClick={reservar} className={`${botonSecundarioClass} w-full sm:w-auto`}>
            {guardando ? "Reservando…" : "Guardar reservas"}
          </button>
        </div>
      ) : null}
      {mensaje ? <Aviso texto={mensaje.texto} error={mensaje.error} /> : null}
    </div>
  );
}

function SoloLectura({ filas, inventario }: { filas: FilaCargue[]; inventario: Inventario }) {
  return (
    <TablaResponsive compactaEnMovil>
      <EncabezadoTabla>
        <tr>
          <th className="px-3 py-2 font-medium">Caja</th>
          <th className="px-3 py-2 font-medium">Especie</th>
          <th className="px-3 py-2 text-right font-medium">Cantidad</th>
          <th className="hidden px-3 py-2 font-medium sm:table-cell">Empaque</th>
          <th className="hidden px-3 py-2 font-medium md:table-cell">Peces por bolsa</th>
          <th className="hidden px-3 py-2 font-medium md:table-cell">Acuarios</th>
          <th className="hidden px-3 py-2 font-medium lg:table-cell">Notas</th>
        </tr>
      </EncabezadoTabla>
      <tbody>
        {filas.map((f) => {
          const especie = inventario.porProducto.get(f.productoId);
          return (
            <tr key={f.productoId} className="border-b border-borde last:border-0">
              <td className="whitespace-nowrap px-3 py-2 font-medium text-texto">{f.caja ?? "—"}</td>
              <td className="px-3 py-2 text-texto">
                <span className="mr-1 font-mono text-xs text-texto-suave">{f.productoCodigo}</span>
                {f.especie}
                {especie ? (
                  <span className="mt-1 block">
                    <Insignia estado={especie.estado} />
                  </span>
                ) : null}
                <span className="block text-xs text-texto-suave sm:hidden">{[f.tipoBolsa, f.acuarios].filter(Boolean).join(" · ")}</span>
              </td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">
                {entero(f.cantidad)}
                {f.cantidadAdicion > 0 ? <span className="block text-xs text-advertencia-texto">+{entero(f.cantidadAdicion)} adición</span> : null}
              </td>
              <td className="hidden px-3 py-2 sm:table-cell">{f.tipoBolsa ?? "—"}</td>
              <td className="hidden px-3 py-2 md:table-cell">
                {f.cantidadBolsa ?? "—"}
                {bolsasEstimadas(f.cantidad, f.cantidadBolsa ?? "") !== null ? (
                  <span className="block text-xs text-texto-suave">≈ {entero(bolsasEstimadas(f.cantidad, f.cantidadBolsa ?? "")!)} bolsas</span>
                ) : null}
              </td>
              <td className="hidden px-3 py-2 md:table-cell">{f.acuarios ?? "—"}</td>
              <td className="hidden px-3 py-2 text-texto-suave lg:table-cell">{f.nota ?? ""}</td>
            </tr>
          );
        })}
      </tbody>
    </TablaResponsive>
  );
}
