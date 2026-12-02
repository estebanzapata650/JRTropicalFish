"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState, useTransition } from "react";
import { ArrowLeft, CheckCircle2, Copy, Download, Eye, History, Lock, Send } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { DialogoConfirmacion } from "@/components/DialogoConfirmacion";
import { HistorialRemoto } from "@/components/HistorialCambios";
import { Campo, CampoAncho, EncabezadoTabla, Etiqueta, RejillaCampos, TablaResponsive } from "@/components/campos";
import { ESTADOS_COTIZACION, ETAPAS, tonoCotizacion, type CotizacionDetalle, type Oportunidad } from "@/lib/crm";
import { botonPeligroClass, botonPrimarioClass, botonSecundarioClass, casillaClass, inputClass, selectClass, textareaClass } from "@/lib/estilos";
import { dinero, fecha } from "@/lib/formato";
import type { ProductoOpcion } from "@/lib/inventario";
import { EditorLineas, aNumero, nuevaLinea, type LineaEditable } from "../../../inventario/comun";
import { FormularioGanar } from "../../pipeline/DialogosOportunidad";
import {
  aprobarCotizacionAction,
  eliminarCotizacionAction,
  enviarCotizacionAction,
  guardarCotizacionAction,
  nuevaVersionCotizacionAction,
  rechazarCotizacionAction,
} from "../../actions";
import { RutaComercial, type RutaDatos } from "../RutaComercial";

type Version = { id: string; codigo: string; version: number; estado: string };
type Dialogo = "enviar" | "aprobar" | "rechazar" | "eliminar" | "historial" | null;

/**
 * Editor de la cotización. En borrador se cambian especies, cantidades y precios (vacío = el de la lista); enviada, los
 * cambios van en una versión nueva. Aprobar gana la oportunidad y crea la venta, el pedido y (exportación) el embarque.
 */
export function CotizacionCliente({
  detalle,
  ruta,
  versiones,
  productos,
  listas,
  puedeVender,
  hoy,
}: {
  detalle: CotizacionDetalle;
  ruta: RutaDatos;
  versiones: Version[];
  productos: ProductoOpcion[];
  listas: { id: string; nombre: string }[];
  puedeVender: boolean;
  hoy: string;
}) {
  const router = useRouter();
  const c = detalle.cotizacion;
  const editable = puedeVender && c.estado === "borrador";
  const [dialogo, setDialogo] = useState<Dialogo>(null);
  const [procesando, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);

  const correr = (accion: () => Promise<{ error?: string; datos?: unknown }>, despues?: (datos: unknown) => void) =>
    iniciar(async () => {
      const r = await accion();
      if (r.error) {
        setError(r.error);
        return;
      }
      setError(null);
      setDialogo(null);
      despues?.(r.datos);
      router.refresh();
    });

  return (
    <div className="flex flex-col gap-6">
      <Link href={`/crm/cotizaciones?oportunidad=${c.oportunidadId}`} className="inline-flex w-fit items-center gap-1 text-sm text-texto-suave hover:text-texto">
        <ArrowLeft className="size-4" aria-hidden /> Cotizaciones de {c.oportunidadCodigo}
      </Link>
      <div className="flex flex-col gap-3 lg:flex-row lg:items-start lg:justify-between">
        <div className="flex flex-col gap-1">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-lg font-semibold text-texto sm:text-xl">
              {c.codigo}
              {c.version > 1 ? ` · versión ${c.version}` : ""}
            </h1>
            <Etiqueta texto={ESTADOS_COTIZACION[c.estado] ?? c.estado} tono={tonoCotizacion(c.estado)} />
          </div>
          <p className="text-texto">{c.clienteNombre}</p>
          <p className="text-sm text-texto-suave">
            {c.oportunidadCodigo} · {ETAPAS[c.etapa] ?? c.etapa} · {c.tipoVenta === "exportacion" ? "Exportación" : "Nacional"} · {c.moneda} · {c.comercialNombre}
          </p>
          {c.ventaCodigo ? (
            <p className="text-sm text-exito-texto">
              Aprobada: venta{" "}
              <Link href="/crm/ventas" className="underline">
                {c.ventaCodigo}
              </Link>{" "}
              ·{" "}
              <Link href={`/crm/pedidos?venta=${c.ventaId}`} className="underline">
                ver su pedido
              </Link>
            </p>
          ) : null}
        </div>
        <div className="flex flex-wrap gap-2">
          <a href={`/archivos/crm/cotizaciones/${c.id}`} target="_blank" rel="noreferrer" className={`${botonSecundarioClass} gap-2`}>
            <Eye className="size-4" aria-hidden /> PDF
          </a>
          <a href={`/archivos/crm/cotizaciones/${c.id}?descargar=1`} className={`${botonSecundarioClass} gap-2`} aria-label="Descargar el PDF">
            <Download className="size-4" aria-hidden />
          </a>
          <button type="button" onClick={() => setDialogo("historial")} className={`${botonSecundarioClass} gap-2`}>
            <History className="size-4" aria-hidden /> Historial
          </button>
          {puedeVender && ["borrador", "enviada", "aprobada"].includes(c.estado) ? (
            <button type="button" onClick={() => setDialogo("enviar")} className={`${botonSecundarioClass} gap-2`}>
              <Send className="size-4" aria-hidden /> {c.estado === "borrador" ? "Enviar" : "Reenviar"}
            </button>
          ) : null}
          {puedeVender && (c.estado === "borrador" || c.estado === "enviada") ? (
            <>
              <button type="button" onClick={() => setDialogo("aprobar")} className={`${botonPrimarioClass} gap-2`}>
                <CheckCircle2 className="size-4" aria-hidden /> Aprobada por el cliente
              </button>
            </>
          ) : null}
          {puedeVender && c.estado !== "borrador" && c.estado !== "aprobada" ? (
            <button
              type="button"
              disabled={procesando}
              onClick={() => correr(() => nuevaVersionCotizacionAction(c.id), (d) => router.push(`/crm/cotizaciones/${(d as { id: string }).id}`))}
              className={`${botonSecundarioClass} gap-2`}
            >
              <Copy className="size-4" aria-hidden /> Nueva versión
            </button>
          ) : null}
        </div>
      </div>

      <RutaComercial datos={ruta} />

      {versiones.length > 1 ? (
        <nav aria-label="Versiones" className="flex flex-wrap items-center gap-2 text-sm">
          <span className="text-texto-suave">Versiones:</span>
          {versiones
            .slice()
            .sort((a, b) => a.version - b.version)
            .map((v) => (
              <Link
                key={v.id}
                href={`/crm/cotizaciones/${v.id}`}
                aria-current={v.id === c.id ? "page" : undefined}
                className={`rounded-full border px-3 py-1 ${v.id === c.id ? "border-acento bg-acento-suave text-texto" : "border-borde text-texto-suave hover:text-texto"}`}
              >
                v{v.version} · {ESTADOS_COTIZACION[v.estado]}
              </Link>
            ))}
        </nav>
      ) : null}

      {mensaje ? (
        <p role="status" className="rounded-md bg-exito-fondo px-3 py-2 text-sm text-exito-texto">
          {mensaje}
        </p>
      ) : null}
      {error && dialogo === null ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}

      {editable ? (
        <Editor detalle={detalle} productos={productos} listas={listas} onEliminar={() => setDialogo("eliminar")} />
      ) : (
        <>
          {c.estado === "aprobada" ? (
            <p className="flex items-start gap-2 rounded-md border border-borde bg-superficie-alterna px-3 py-2 text-sm text-texto">
              <Lock className="mt-0.5 size-4 shrink-0 text-texto-suave" aria-hidden />
              <span>
                <strong className="font-medium">Aprobada por el cliente:</strong> ya no se modifica. Se puede ver, descargar y
                reenviar. Lo que cambie en el despacho real (adiciones o faltantes) se registra en el empaque del embarque y
                sale en la factura.
              </span>
            </p>
          ) : null}
          <Lectura detalle={detalle} />
        </>
      )}

      <Dialogo titulo={`Enviar ${c.codigo}`} abierto={dialogo === "enviar"} onCerrar={() => setDialogo(null)}>
        {dialogo === "enviar" ? (
          <FormEnviar
            aprobada={c.estado === "aprobada"}
            email={c.clienteEmail ?? ""}
            error={error}
            procesando={procesando}
            onEnviar={(datos) => correr(() => enviarCotizacionAction(c.id, datos), (d) => setMensaje((d as { mensaje: string }).mensaje))}
            onCancelar={() => setDialogo(null)}
          />
        ) : null}
      </Dialogo>
      <Dialogo titulo={`Aprobada por el cliente · ${c.codigo}`} abierto={dialogo === "aprobar"} onCerrar={() => setDialogo(null)}>
        {dialogo === "aprobar" ? (
          <div className="flex flex-col gap-4">
            <p className="text-sm text-texto">
              Se gana la oportunidad {c.oportunidadCodigo} y se crean la venta, el pedido confirmado con estas {c.lineas} especies
              {c.tipoVenta === "exportacion" ? " y el embarque (confirmado, listo para la proforma)" : ""}.
            </p>
            <FormularioGanar
              oportunidad={{ ...({} as Oportunidad), codigo: c.oportunidadCodigo, etapa: c.etapa, moneda: c.moneda, tipoVenta: c.tipoVenta, montoEstimado: c.total, cajasEstimadas: 0 }}
              hoy={hoy}
              guardando={procesando}
              error={error}
              onGanar={(datos) =>
                correr(
                  () => aprobarCotizacionAction(c.id, datos),
                  (d) => {
                    const a = d as { ventaCodigo: string; pedidoCodigo: string | null; embarqueId: string | null; embarqueCodigo: string | null; avisos: string[] };
                    setMensaje(
                      `Venta ${a.ventaCodigo} creada${a.pedidoCodigo ? `, pedido ${a.pedidoCodigo}` : ""}${a.embarqueCodigo ? ` y embarque ${a.embarqueCodigo}` : ""}.${a.avisos.length ? ` ${a.avisos.join(" ")}` : ""}`,
                    );
                    if (a.embarqueId) router.push(`/exportaciones/${a.embarqueId}`);
                  },
                )
              }
              onCancelar={() => setDialogo(null)}
            />
          </div>
        ) : null}
      </Dialogo>
      <Dialogo titulo={`Historial de ${c.codigo}`} abierto={dialogo === "historial"} onCerrar={() => setDialogo(null)}>
        {dialogo === "historial" ? <HistorialRemoto ruta={`/api/crm/cotizaciones/${c.id}/historial`} etiquetas={{}} /> : null}
      </Dialogo>
      <DialogoConfirmacion
        titulo={`Eliminar ${c.codigo}`}
        mensaje="El borrador se elimina. Las versiones enviadas no se tocan."
        textoConfirmar="Eliminar"
        peligro
        abierto={dialogo === "eliminar"}
        procesando={procesando}
        error={error}
        onConfirmar={() => correr(() => eliminarCotizacionAction(c.id), () => router.push(`/crm/cotizaciones?oportunidad=${c.oportunidadId}`))}
        onCerrar={() => setDialogo(null)}
      />
      {puedeVender && (c.estado === "borrador" || c.estado === "enviada") ? (
        <div className="flex">
          <button type="button" onClick={() => setDialogo("rechazar")} className="text-sm text-peligro hover:underline">
            El cliente la rechazó
          </button>
        </div>
      ) : null}
      <DialogoConfirmacion
        titulo={`Rechazada · ${c.codigo}`}
        mensaje="La cotización queda rechazada. La oportunidad sigue abierta: se puede hacer otra versión o marcarla perdida en el Pipeline."
        textoConfirmar="Marcar rechazada"
        peligro
        abierto={dialogo === "rechazar"}
        procesando={procesando}
        error={error}
        onConfirmar={() => correr(() => rechazarCotizacionAction(c.id))}
        onCerrar={() => setDialogo(null)}
      />
    </div>
  );
}

function Editor({
  detalle,
  productos,
  listas,
  onEliminar,
}: {
  detalle: CotizacionDetalle;
  productos: ProductoOpcion[];
  listas: { id: string; nombre: string }[];
  onEliminar: () => void;
}) {
  const router = useRouter();
  const c = detalle.cotizacion;
  const [pendiente, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState<string | null>(null);
  const [lista, setLista] = useState(c.listaPreciosId ?? "");
  const [validaHasta, setValidaHasta] = useState(c.validaHasta ?? "");
  const [notas, setNotas] = useState(c.notas ?? "");
  const [lineas, setLineas] = useState<LineaEditable[]>(() =>
    detalle.lineas.length
      ? detalle.lineas.map((l) => nuevaLinea({ productoId: l.productoId, cantidad: String(l.cantidad), valor: String(l.precio), observacion: l.nota ?? "" }))
      : [nuevaLinea()],
  );
  // El precio de referencia (y el que entra si el precio queda vacío) es el de la lista elegida.
  const conLista = useMemo(
    () => productos.map((p) => ({ ...p, precios: lista && p.preciosPorLista?.[lista] != null ? { [c.moneda]: p.preciosPorLista[lista] } : {} })),
    [productos, lista, c.moneda],
  );
  const total = lineas.reduce((s, l) => {
    const precio = aNumero(l.valor) ?? conLista.find((p) => p.id === l.productoId)?.precios?.[c.moneda] ?? 0;
    return s + (aNumero(l.cantidad) ?? 0) * precio;
  }, 0);

  return (
    <form
      className="flex flex-col gap-6"
      onSubmit={(e) => {
        e.preventDefault();
        iniciar(async () => {
          const r = await guardarCotizacionAction(c.id, {
            oportunidadId: c.oportunidadId,
            listaPreciosId: lista || null,
            validaHasta: validaHasta || null,
            notas: notas || null,
            lineas: lineas
              .filter((l) => l.productoId)
              .map((l) => ({ productoId: l.productoId, cantidad: aNumero(l.cantidad) ?? 0, precio: aNumero(l.valor), nota: l.observacion || null })),
          });
          if (r.error) {
            setError(r.error);
            setOk(null);
          } else {
            setError(null);
            setOk("Cotización guardada.");
            router.refresh();
          }
        });
      }}
    >
      <RejillaCampos>
        <Campo label="Lista de precios" htmlFor="cot-lista" hint="El precio vacío toma el de esta lista.">
          <select id="cot-lista" value={lista} onChange={(e) => setLista(e.target.value)} className={selectClass}>
            <option value="">Sin lista (precios a mano)</option>
            {listas.map((l) => (
              <option key={l.id} value={l.id}>
                {l.nombre}
              </option>
            ))}
          </select>
        </Campo>
        <Campo label="Válida hasta" htmlFor="cot-valida">
          <input id="cot-valida" type="date" value={validaHasta} onChange={(e) => setValidaHasta(e.target.value)} className={inputClass} />
        </Campo>
        <CampoAncho>
          <Campo label="Notas para el cliente (opcional)" htmlFor="cot-notas">
            <textarea id="cot-notas" value={notas} maxLength={2000} onChange={(e) => setNotas(e.target.value)} className={textareaClass} />
          </Campo>
        </CampoAncho>
      </RejillaCampos>
      <fieldset className="flex flex-col gap-3">
        <legend className="mb-2 text-sm font-semibold text-texto">Especies</legend>
        <EditorLineas lineas={lineas} onChange={setLineas} productos={conLista} etiquetaValor={`Precio ${c.moneda}`} moneda={c.moneda} />
      </fieldset>
      <p className="text-right text-sm text-texto-suave">
        Total estimado: <strong className="text-texto tabular-nums">{dinero(total, c.moneda)}</strong>
      </p>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      {ok ? (
        <p role="status" className="rounded-md bg-exito-fondo px-3 py-2 text-sm text-exito-texto">
          {ok}
        </p>
      ) : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-between">
        <button type="button" onClick={onEliminar} className={botonPeligroClass}>
          Eliminar borrador
        </button>
        <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
          {pendiente ? "Guardando…" : "Guardar"}
        </button>
      </div>
    </form>
  );
}

function Lectura({ detalle }: { detalle: CotizacionDetalle }) {
  const c = detalle.cotizacion;
  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-texto-suave">
        {fecha(c.fecha)}
        {c.validaHasta ? ` · válida hasta ${fecha(c.validaHasta)}` : ""}
        {c.listaNombre ? ` · lista ${c.listaNombre}` : ""}
        {c.enviadaEn ? ` · enviada el ${fecha(c.enviadaEn.slice(0, 10))}` : ""}
      </p>
      {c.notas ? <p className="rounded-md bg-superficie-alterna px-3 py-2 text-sm whitespace-pre-line text-texto">{c.notas}</p> : null}
      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr className="text-texto-suave">
            <th className="px-3 py-2 font-medium">Especie</th>
            <th className="px-3 py-2 text-right font-medium">Cantidad</th>
            <th className="hidden px-3 py-2 text-right font-medium sm:table-cell">Precio</th>
            <th className="px-3 py-2 text-right font-medium">Total</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {detalle.lineas.map((l) => (
            <tr key={l.id} className="border-b border-borde align-top last:border-0">
              <td className="px-3 py-2">
                <span className="mr-1 font-mono text-xs text-texto-suave">{l.productoCodigo}</span>
                <span className="text-texto">{l.nombreEspanol ?? l.nombreComun ?? l.nombreCientifico}</span>
                {l.talla ? <span className="ml-1 text-xs text-texto-suave">{l.talla}</span> : null}
                <span className="block text-xs text-texto-suave italic">{l.nombreCientifico}</span>
                {l.nota ? <span className="block text-xs text-texto-suave">{l.nota}</span> : null}
                <span className="block text-xs text-texto-suave sm:hidden">{dinero(l.precio, c.moneda)} c/u</span>
              </td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">{l.cantidad.toLocaleString("es-CO")}</td>
              <td className="hidden px-3 py-2 text-right tabular-nums text-texto sm:table-cell">{dinero(l.precio, c.moneda)}</td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">{dinero(l.total, c.moneda)}</td>
            </tr>
          ))}
        </tbody>
      </TablaResponsive>
      <p className="text-right text-sm text-texto-suave">
        {c.peces.toLocaleString("es-CO")} peces · Total: <strong className="text-texto tabular-nums">{dinero(c.total, c.moneda)}</strong>
      </p>
    </div>
  );
}

function FormEnviar({
  aprobada,
  email,
  error,
  procesando,
  onEnviar,
  onCancelar,
}: {
  aprobada: boolean;
  email: string;
  error: string | null;
  procesando: boolean;
  onEnviar: (datos: Record<string, unknown>) => void;
  onCancelar: () => void;
}) {
  const [porCorreo, setPorCorreo] = useState(true);
  const [para, setPara] = useState(email);
  const [mensaje, setMensaje] = useState("");
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        onEnviar({ enviarCorreo: porCorreo, para: porCorreo ? para : null, mensaje: mensaje || null });
      }}
    >
      {aprobada ? (
        <p className="text-sm text-texto">La cotización está aprobada y no cambia: se reenvía el mismo PDF por correo. Para WhatsApp, descarga el PDF.</p>
      ) : (
        <label className="flex min-h-11 items-center gap-2 text-sm text-texto">
          <input type="checkbox" className={casillaClass} checked={porCorreo} onChange={(e) => setPorCorreo(e.target.checked)} />
          Enviar por correo con el PDF (si no, solo se marca como enviada: por WhatsApp, por ejemplo)
        </label>
      )}
      {porCorreo ? (
        <>
          <Campo label="Correo" htmlFor="env-cot-para">
            <input id="env-cot-para" type="email" required value={para} onChange={(e) => setPara(e.target.value)} className={inputClass} />
          </Campo>
          <Campo label="Mensaje (opcional)" htmlFor="env-cot-mensaje" hint="Vacío = un saludo en el idioma del cliente.">
            <textarea id="env-cot-mensaje" value={mensaje} maxLength={2000} onChange={(e) => setMensaje(e.target.value)} className={textareaClass} />
          </Campo>
        </>
      ) : null}
      {aprobada ? null : (
        <p className="text-xs text-texto-suave">La oportunidad avanza a «Pre-invoice». Una versión enviada anterior queda reemplazada.</p>
      )}
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" onClick={onCancelar} className={botonSecundarioClass}>
          Cancelar
        </button>
        <button type="submit" disabled={procesando} className={botonPrimarioClass}>
          {procesando ? "Enviando…" : porCorreo ? "Enviar" : "Marcar como enviada"}
        </button>
      </div>
    </form>
  );
}
