"use client";

import { useState, useTransition } from "react";
import { Download, Eye, MessageCircle, Send } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { Campo } from "@/components/campos";
import { enlaceWhatsapp, numeroWhatsapp } from "@/lib/crm";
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
  onEnviado,
}: {
  embarqueId: string;
  tipo: string;
  correoCliente: string | null;
  whatsappCliente?: string | null;
  puedeEnviar: boolean;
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

/** Campo de una fila editable: en móvil lleva su etiqueta visible; en escritorio la da el contexto de la grilla. */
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
