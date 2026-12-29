"use client";

import { useState, useTransition } from "react";
import { Check, Download, Eye, FileSpreadsheet, Lock, MessageCircle, Send } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { Campo } from "@/components/campos";
import { enlaceWhatsapp, numeroWhatsapp } from "@/lib/crm";
import { ESTADOS_PEDIDO_CLIENTE } from "@/lib/inventario";
import { nombreDocumento, usd, type EmbarqueDetalle, type LineaCargo } from "@/lib/exportaciones";
import { botonPrimarioClass, botonSecundarioClass, inputClass, textareaClass } from "@/lib/estilos";
import { enviarDocumentoAction } from "../actions";

/** Cuerpo completo de PUT /embarques/{id} a partir del detalle (la API reemplaza todo). */
export function cuerpoBase(d: EmbarqueDetalle) {
  const e = d.embarque;
  return {
    listaPreciosId: e.listaPreciosId,
    descuentoPeces: e.descuentoPeces,
    aerolinea: e.aerolinea,
    ruta: e.ruta,
    awb: e.awb,
    destino: e.destino,
    salidaVuelo: e.salidaVuelo,
    llegadaVuelo: e.llegadaVuelo,
    fechaDespacho: e.fechaDespacho,
    formatoFactura: e.formatoFactura,
    awbValor: e.awbValor,
    anticipoRecibido: e.anticipoRecibido,
    tarifas: d.tarifas,
    cargos: d.cargos,
    cajasEstimadas: d.cajasEstimadas,
    cajasReales: d.cajasReales,
    notas: e.notas,
  };
}

/** Número desde un input ("1,5" o "1.5"); vacío = null. */
export const numero = (t: string) => (t.trim() === "" ? null : Number(t.replace(",", ".")));

/** ISO UTC → valor de <input type="datetime-local"> en la hora del navegador, y de vuelta. */
export const aLocal = (iso: string | null) => {
  if (!iso) return "";
  const d = new Date(iso);
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
};
export const aIso = (local: string) => (local ? new Date(local).toISOString() : null);

/** Nombre en inglés de cada documento, para el mensaje de WhatsApp (los embarques son al exterior). */
const NOMBRE_INGLES: Record<string, string> = {
  preinvoice: "preinvoice",
  flete: "freight quote",
  empaque: "packing list",
  factura: "invoice",
  nota_credito: "credit note",
  balance: "balance",
};

/**
 * Ver (nueva pestaña), descargar y enviar un documento del embarque: por correo con el PDF adjunto, o por WhatsApp (se
 * descarga el PDF y se abre el chat del cliente con el mensaje escrito; el PDF se arrastra al chat). Los dos dejan registro.
 */
export function BotonesDocumento({
  embarqueId,
  tipo,
  correoCliente,
  whatsappCliente = null,
  puedeEnviar,
  excel = true,
  onEnviado,
}: {
  embarqueId: string;
  tipo: string;
  correoCliente: string | null;
  whatsappCliente?: string | null;
  puedeEnviar: boolean;
  /** Botón «Excel» con el mismo documento (formato de la proforma). La proforma de la VUCE tiene su propio Excel. */
  excel?: boolean;
  onEnviado?: (texto: string) => void;
}) {
  const [abierto, setAbierto] = useState(false);
  const [canal, setCanal] = useState<"correo" | "whatsapp">("correo");
  const [para, setPara] = useState(correoCliente ?? "");
  const [telefono, setTelefono] = useState(whatsappCliente ?? "");
  const [mensaje, setMensaje] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [enviando, iniciar] = useTransition();
  const ruta = `/archivos/exportaciones/${embarqueId}/${tipo}`;
  const nombre = nombreDocumento(tipo);

  return (
    <div className="flex flex-wrap gap-2">
      <a href={ruta} target="_blank" rel="noopener" className={`${botonSecundarioClass} gap-2`}>
        <Eye className="size-4" aria-hidden /> Ver {nombre.toLowerCase()}
      </a>
      <a href={`${ruta}?descargar=1`} className={`${botonSecundarioClass} gap-2`} aria-label={`Descargar ${nombre} en PDF`}>
        <Download className="size-4" aria-hidden /> PDF
      </a>
      {excel ? (
        <a href={`${ruta}?formato=excel`} className={`${botonSecundarioClass} gap-2`} aria-label={`Descargar ${nombre} en Excel`}>
          <FileSpreadsheet className="size-4" aria-hidden /> Excel
        </a>
      ) : null}
      {puedeEnviar ? (
        <button type="button" onClick={() => setAbierto(true)} className={`${botonSecundarioClass} gap-2`} aria-label={`Enviar ${nombre} al cliente`}>
          <Send className="size-4" aria-hidden /> Enviar
        </button>
      ) : null}
      <Dialogo titulo={`Enviar ${nombre.toLowerCase()}`} abierto={abierto} onCerrar={() => setAbierto(false)}>
        <form
          onSubmit={(ev) => {
            ev.preventDefault();
            if (canal === "whatsapp") {
              const enlace = enlaceWhatsapp(telefono);
              if (!enlace) {
                setError("Escribe el número de WhatsApp con el indicativo del país (por ejemplo 66 81 234 5678).");
                return;
              }
              // Dentro del clic (si no, el navegador bloquea la ventana): descargar el PDF y abrir el chat con el texto.
              const texto = `Hello, please find attached our ${NOMBRE_INGLES[tipo] ?? nombre}.${mensaje.trim() ? `\n\n${mensaje.trim()}` : ""}`;
              const a = document.createElement("a");
              a.href = `${ruta}?descargar=1`;
              a.download = "";
              a.click();
              window.open(`${enlace}?text=${encodeURIComponent(texto)}`, "_blank", "noopener");
            }
            iniciar(async () => {
              const r = await enviarDocumentoAction(embarqueId, tipo, canal === "whatsapp" ? `+${numeroWhatsapp(telefono)}` : para, mensaje, canal);
              if (r.error || !r.datos) {
                setError(r.error ?? "No se pudo enviar.");
                return;
              }
              setError(null);
              setAbierto(false);
              onEnviado?.(
                canal === "whatsapp"
                  ? `${nombre}: se descargó el PDF y se abrió WhatsApp con ${r.datos.para}. Arrastra el PDF al chat y envía. Quedó registrado.`
                  : r.datos.llegoAlDestinatario
                    ? `${nombre} enviada a ${r.datos.para}.`
                    : `${nombre} registrada para ${r.datos.para} (proveedor ${r.datos.proveedor}: no sale a internet en este ambiente).`,
              );
            });
          }}
          className="flex flex-col gap-4"
        >
          <fieldset className="flex flex-col gap-1.5">
            <legend className="mb-1.5 text-sm font-medium text-texto">Enviar por</legend>
            <div className="grid grid-cols-2 gap-2">
              {(
                [
                  ["correo", "Correo", Send],
                  ["whatsapp", "WhatsApp", MessageCircle],
                ] as const
              ).map(([v, t, Icono]) => (
                <label
                  key={v}
                  className={`flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-md border px-3 text-sm font-medium has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-acento ${canal === v ? "border-acento bg-acento-suave text-texto" : "border-borde text-texto-suave hover:text-texto"}`}
                >
                  <input
                    type="radio"
                    name={`canal-${tipo}`}
                    value={v}
                    checked={canal === v}
                    onChange={() => {
                      setCanal(v);
                      setError(null);
                    }}
                    className="sr-only"
                  />
                  <Icono className="size-4" aria-hidden /> {t}
                </label>
              ))}
            </div>
          </fieldset>
          {canal === "correo" ? (
            <>
              <p className="text-sm text-texto-suave">Se adjunta el PDF y queda registro del envío.</p>
              <Campo label="Para" htmlFor={`para-${tipo}`} hint={correoCliente ? "Correo del cliente por defecto." : "El cliente no tiene correo registrado."}>
                <input id={`para-${tipo}`} type="email" value={para} onChange={(ev) => setPara(ev.target.value)} required className={inputClass} />
              </Campo>
            </>
          ) : (
            <>
              <p className="text-sm text-texto-suave">
                Se descarga el PDF y se abre WhatsApp con el chat del cliente y el mensaje escrito. WhatsApp no deja adjuntar archivos
                desde un enlace: <strong className="font-medium text-texto">arrastra el PDF al chat</strong> (o usa el clip) y envía. Queda
                registro del envío.
              </p>
              <Campo
                label="Número de WhatsApp"
                htmlFor={`tel-${tipo}`}
                hint={
                  numeroWhatsapp(telefono)
                    ? `Se abre el chat con +${numeroWhatsapp(telefono)}. Si no es correcto, escríbelo con el indicativo del país.`
                    : whatsappCliente
                      ? "Escríbelo con el indicativo del país."
                      : "El cliente no tiene WhatsApp en su ficha: escríbelo con el indicativo del país."
                }
              >
                <input id={`tel-${tipo}`} type="tel" inputMode="tel" autoComplete="off" value={telefono} onChange={(ev) => setTelefono(ev.target.value)} required className={inputClass} />
              </Campo>
            </>
          )}
          <Campo label="Mensaje adicional (opcional)" htmlFor={`msg-${tipo}`}>
            <textarea id={`msg-${tipo}`} value={mensaje} onChange={(ev) => setMensaje(ev.target.value)} maxLength={2000} className={textareaClass} />
          </Campo>
          {error ? <p className="text-sm text-peligro">{error}</p> : null}
          <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
            <button type="button" onClick={() => setAbierto(false)} className={botonSecundarioClass}>
              Cancelar
            </button>
            <button type="submit" disabled={enviando} className={`${botonPrimarioClass} gap-2`}>
              {canal === "whatsapp" ? <MessageCircle className="size-4" aria-hidden /> : <Send className="size-4" aria-hidden />}{" "}
              {enviando ? "Enviando…" : canal === "whatsapp" ? "Descargar y abrir WhatsApp" : "Enviar"}
            </button>
          </div>
        </form>
      </Dialogo>
    </div>
  );
}

/** Resumen de totales al estilo de la factura: concepto, cantidad × precio, total; la última fila en negrita. */
export function ResumenTotales({ filas }: { filas: { concepto: string; detalle?: string; total: number; fuerte?: boolean; negativo?: boolean }[] }) {
  return (
    <dl className="flex flex-col divide-y divide-borde rounded-md border border-borde bg-superficie">
      {filas.map((f) => (
        <div key={f.concepto} className={`flex items-baseline justify-between gap-3 px-3 py-2 text-sm ${f.fuerte ? "bg-superficie-alterna font-semibold" : ""}`}>
          <dt className="min-w-0 text-texto">
            {f.concepto}
            {f.detalle ? <span className="ml-1 text-xs font-normal text-texto-suave">{f.detalle}</span> : null}
          </dt>
          <dd className="shrink-0 tabular-nums text-texto">{f.negativo ? `− ${usd(f.total)}` : usd(f.total)}</dd>
        </div>
      ))}
    </dl>
  );
}

export const filasCargo = (cargos: LineaCargo[]) =>
  cargos.map((c) => ({ concepto: c.descripcion, detalle: `${c.cantidad.toLocaleString("es-CO")} × ${usd(c.precio)}`, total: c.total }));

/** Mensaje de resultado bajo una acción (éxito o error). */
export function Aviso({ texto, error }: { texto: string | null; error?: boolean }) {
  if (!texto) return null;
  return (
    <p role="status" className={`rounded-md px-3 py-2 text-sm ${error ? "bg-peligro/15 text-peligro" : "bg-exito-fondo text-exito-texto"}`}>
      {texto}
    </p>
  );
}

/**
 * Campo de una fila editable. En móvil la etiqueta va encima de cada campo; en escritorio solo en la primera fila
 * (`cabecera`), que hace de encabezado de columna.
 */
export function CampoFila({ etiqueta, cabecera = false, className = "", children }: { etiqueta: string; cabecera?: boolean; className?: string; children: React.ReactNode }) {
  return (
    <div className={`flex min-w-0 flex-col gap-1 ${className}`}>
      <span aria-hidden className={`text-xs text-texto-suave ${cabecera ? "lg:font-medium lg:text-texto" : "lg:hidden"}`}>
        {etiqueta}
      </span>
      {children}
    </div>
  );
}

/** Etapas del embarque de cara al proceso: qué ya pasó, dónde va y qué sigue. */
const ETAPAS: { clave: string; titulo: string; estados: string[] }[] = [
  { clave: "preinvoice", titulo: "Preinvoice", estados: ["borrador", "preinvoice_enviada"] },
  { clave: "aprobada", titulo: "Aprobada: trámites y empaque", estados: ["confirmado"] },
  { clave: "factura", titulo: "Factura", estados: ["empacado"] },
  { clave: "cierre", titulo: "DOA y balance", estados: ["facturado"] },
];

const QUE_SIGUE: Record<string, string> = {
  borrador: "Arma la preinvoice (especies y precios) y envíala al cliente.",
  preinvoice_enviada: "Esperando que el cliente apruebe la preinvoice. Cuando la apruebe: «Cliente confirmó».",
  confirmado:
    "La preinvoice está aprobada y bloqueada. Ahora: trámites (proforma, VUCE, DEX) y empaque real en bodega. Si el cliente pide más, regístralo en Empaque → «Adiciones»: va al pedido para el picking y a la factura.",
  empacado: "Empaque terminado. Ahora: emitir la factura (sale del empaque real, con sus adiciones). Todavía se pueden registrar adiciones.",
  facturado: "Factura emitida. Ahora: DOA, nota crédito y balance.",
  cerrado: "Embarque cerrado.",
  cancelado: "Embarque cancelado.",
};

/** Franja «dónde voy»: las cuatro etapas del embarque con la actual resaltada y lo que hay que hacer. */
export function EtapaEmbarque({
  estado,
  pedido,
  pago,
}: {
  estado: string;
  pedido: EmbarqueDetalle["pedido"];
  pago: EmbarqueDetalle["pago"];
}) {
  const bodegaTermino = pedido?.estado === "despachado" && estado === "confirmado";
  const actual = estado === "cerrado" ? ETAPAS.length : ETAPAS.findIndex((e) => e.estados.includes(estado));
  return (
    <section aria-label="Dónde va el embarque" className="flex flex-col gap-2 rounded-md border border-borde bg-superficie-alterna p-3">
      <ol className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        {ETAPAS.map((e, i) => {
          const hecho = actual > i;
          const ahora = actual === i;
          return (
            <li
              key={e.clave}
              aria-current={ahora ? "step" : undefined}
              className={`flex items-center gap-2 rounded-md border px-2 py-1.5 text-sm ${ahora ? "border-acento bg-acento-suave font-medium text-texto" : "border-borde bg-superficie " + (hecho ? "text-texto" : "text-texto-suave")}`}
            >
              <span
                aria-hidden
                className={`flex size-5 shrink-0 items-center justify-center rounded-full text-xs ${hecho ? "bg-exito-fondo text-exito-texto" : ahora ? "bg-acento text-acento-texto" : "border border-borde"}`}
              >
                {hecho ? <Check className="size-3" /> : i + 1}
              </span>
              <span className="min-w-0">
                {e.titulo}
                {e.clave === "preinvoice" && hecho ? <Lock className="ml-1 inline size-3 text-texto-suave" aria-label="bloqueada" /> : null}
                <span className="sr-only">{hecho ? " (hecho)" : ahora ? " (paso actual)" : " (pendiente)"}</span>
              </span>
            </li>
          );
        })}
      </ol>
      <p className="text-sm text-texto">
        <span className="font-medium">Dónde vas:</span> {QUE_SIGUE[estado] ?? ""}
      </p>
      {pedido ? (
        <p className="text-sm text-texto">
          <span className="font-medium">Bodega:</span> pedido {pedido.codigo}{" "}
          {`(${(ESTADOS_PEDIDO_CLIENTE[pedido.estado] ?? pedido.estado).toLowerCase()}):`} {pedido.despachadas.toLocaleString("es-CO")} de{" "}
          {pedido.unidades.toLocaleString("es-CO")} peces despachados
          {pedido.unidades > 0 ? ` (${Math.round((pedido.despachadas * 100) / pedido.unidades)} %)` : ""}
        </p>
      ) : null}
      {pago ? (
        <p className={`text-sm ${pago.estadoPago === "pagado" ? "text-texto" : "rounded-md bg-advertencia-fondo px-3 py-2 text-advertencia-texto"}`}>
          <span className="font-medium">Pago:</span> {pago.estadoPago === "pagado" ? "pagado" : pago.estadoPago === "anticipo" ? "anticipo" : "pendiente"}
          {" · "}
          {pago.moneda} {pago.recibido.toLocaleString("es-CO", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} de{" "}
          {pago.neto.toLocaleString("es-CO", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
          {pago.notaCredito > 0 ? " (factura − nota crédito)" : ""}
          {pago.estadoPago !== "pagado" ? " recibidos. No bloquea el despacho: confirma con gerencia antes del vuelo y registra el pago en «8 Balance» o en Ventas → «Pagos»." : " recibidos."}
        </p>
      ) : null}
      {bodegaTermino ? (
        <p role="status" className="rounded-md bg-exito-fondo px-3 py-2 text-sm font-medium text-exito-texto">
          Bodega despachó el pedido: registra el empaque en «5 Empaque» (botón «Desde lo despachado») y marca «Empaque
          terminado».
        </p>
      ) : null}
    </section>
  );
}

/**
 * Lo despachado de verdad frente a la preinvoice aprobada, por especie: adiciones (más peces o especies que no estaban) y
 * faltantes. Sale del empaque; no cambia la preinvoice.
 */
/**
 * Especies empacadas por encima de lo que salió del inventario en el picking del pedido. Esos peces no tienen lote: el
 * inventario no los descontó y el certificado de trazabilidad no los incluye.
 */
export function faltantesPicking(d: EmbarqueDetalle) {
  if (!d.pedido || d.empaque.length === 0) return [];
  const filas = new Map<string, { codigo: string; nombre: string; empacado: number; despachado: number }>();
  for (const x of d.empaque) {
    const f = filas.get(x.productoId) ?? { codigo: x.productoCodigo, nombre: x.nombreCientifico, empacado: 0, despachado: 0 };
    f.empacado += x.cantidad;
    filas.set(x.productoId, f);
  }
  for (const x of d.pedido.porEspecie) {
    const f = filas.get(x.productoId);
    if (f) f.despachado += x.despachada;
  }
  return [...filas.values()].filter((f) => f.empacado > f.despachado).map((f) => ({ ...f, faltan: f.empacado - f.despachado }));
}

/** Aviso cuando el empaque lleva peces que no salieron del inventario (picking incompleto). */
export function AvisoPicking({ d }: { d: EmbarqueDetalle }) {
  const faltantes = faltantesPicking(d);
  if (faltantes.length === 0 || !d.pedido) return null;
  const total = faltantes.reduce((s, f) => s + f.faltan, 0);
  return (
    <section role="status" aria-labelledby="titulo-aviso-picking" className="flex flex-col gap-2 rounded-md bg-advertencia-fondo px-3 py-3 text-sm text-advertencia-texto">
      <h2 id="titulo-aviso-picking" className="font-semibold">
        Empacado sin salida del inventario: {total.toLocaleString("es-CO")} peces
      </h2>
      <p>
        Estas especies están en las cajas, pero no se registró su salida en el picking del pedido {d.pedido.codigo}. No se
        descontaron del inventario y no entran en el certificado de trazabilidad (no se sabe de qué acuario ni de qué lote salieron).
      </p>
      <ul className="flex flex-col gap-1">
        {faltantes.map((f) => (
          <li key={f.codigo} className="flex items-baseline justify-between gap-3">
            <span className="min-w-0">
              <span className="mr-1 font-mono text-xs">{f.codigo}</span>
              <span className="italic">{f.nombre}</span>
              <span className="block text-xs">
                Empacados {f.empacado.toLocaleString("es-CO")} · despachados en picking {f.despachado.toLocaleString("es-CO")}
              </span>
            </span>
            <span className="shrink-0 font-medium tabular-nums">Faltan {f.faltan.toLocaleString("es-CO")}</span>
          </li>
        ))}
      </ul>
      {["confirmado", "en_preparacion"].includes(d.pedido.estado) ? (
        <a href={`/crm/pedidos?id=${d.pedido.id}`} className="self-start font-medium underline underline-offset-2">
          Ir al pedido {d.pedido.codigo} para hacer el picking
        </a>
      ) : (
        <p className="text-xs">
          El pedido {d.pedido.codigo} ya está {(ESTADOS_PEDIDO_CLIENTE[d.pedido.estado] ?? d.pedido.estado).toLowerCase()}: su picking
          quedó cerrado y estos peces se quedan sin trazabilidad. En los próximos embarques, el picking va antes del empaque.
        </p>
      )}
    </section>
  );
}

export function DiferenciasPreinvoice({ d }: { d: EmbarqueDetalle }) {
  if (d.empaque.length === 0 && !d.pedido?.despachadas && d.adiciones.length === 0) return null;
  const filas = new Map<string, { codigo: string; nombre: string; pedido: number; adicion: number; despachado: number; empacado: number }>();
  const fila = (id: string, codigo: string, nombre: string) => {
    const f = filas.get(id) ?? { codigo, nombre, pedido: 0, adicion: 0, despachado: 0, empacado: 0 };
    filas.set(id, f);
    return f;
  };
  for (const l of d.lineas) fila(l.productoId, l.productoCodigo, l.nombreCientifico).pedido += l.cantidad;
  for (const x of d.adiciones) fila(x.productoId, x.productoCodigo, x.nombreCientifico).adicion += x.cantidad;
  for (const x of d.empaque) fila(x.productoId, x.productoCodigo, x.nombreCientifico).empacado += x.cantidad;
  for (const x of d.pedido?.porEspecie ?? [])
    if (filas.has(x.productoId)) filas.get(x.productoId)!.despachado += x.despachada;
  const hayEmpaque = d.empaque.length > 0;
  const distintas = [...filas.values()].filter(
    (f) => f.adicion > 0 || f.pedido !== (hayEmpaque ? f.empacado : f.despachado) || (hayEmpaque && f.despachado > 0 && f.despachado !== f.empacado),
  );
  return (
    <section aria-labelledby="titulo-diferencias" className="flex flex-col gap-2">
      <h2 id="titulo-diferencias" className="text-base font-semibold text-texto">
        Frente a la preinvoice aprobada
      </h2>
      {distintas.length === 0 ? (
        <p className="text-sm text-texto-suave">El empaque coincide con la preinvoice: sin adiciones ni faltantes.</p>
      ) : (
        <ul className="flex flex-col divide-y divide-borde rounded-md border border-borde text-sm">
          {distintas.map((f) => {
            // Lo esperado es la preinvoice más las adiciones registradas; lo que sobre de ahí no está registrado.
            // Lo real es el empaque; mientras no haya, lo despachado por bodega.
            const dif = (hayEmpaque ? f.empacado : f.despachado) - f.pedido - f.adicion;
            return (
              <li key={f.codigo} className="flex items-baseline justify-between gap-3 px-3 py-2">
                <span className="min-w-0 text-texto">
                  <span className="mr-1 font-mono text-xs text-texto-suave">{f.codigo}</span>
                  <span className="italic">{f.nombre}</span>
                  <span className="block text-xs text-texto-suave">
                    Preinvoice {f.pedido.toLocaleString("es-CO")}
                    {f.adicion ? ` · adición +${f.adicion.toLocaleString("es-CO")}` : ""}
                    {d.pedido ? ` · despachado ${f.despachado.toLocaleString("es-CO")}` : ""}
                    {hayEmpaque ? ` · empacado ${f.empacado.toLocaleString("es-CO")}` : ""}
                    {hayEmpaque && f.despachado > 0 && f.despachado !== f.empacado ? (
                      <span className="block font-medium text-advertencia-texto">El empaque no coincide con lo despachado.</span>
                    ) : null}
                  </span>
                </span>
                <span className={`shrink-0 text-right font-medium tabular-nums ${dif === 0 ? "text-exito-texto" : "text-advertencia-texto"}`}>
                  {dif === 0
                    ? `Adición +${f.adicion.toLocaleString("es-CO")}`
                    : dif > 0
                      ? `+${dif.toLocaleString("es-CO")} sin registrar`
                      : `Faltan ${(-dif).toLocaleString("es-CO")}`}
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
