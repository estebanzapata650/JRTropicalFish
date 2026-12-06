"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { FileCheck2, FileSpreadsheet, TriangleAlert } from "lucide-react";
import { Campo, EncabezadoTabla, Etiqueta, RejillaCampos, TablaResponsive, type TonoEtiqueta } from "@/components/campos";
import { botonPrimarioClass, botonSecundarioClass, inputClass } from "@/lib/estilos";
import { fecha } from "@/lib/formato";
import { Dialogo } from "@/components/Dialogo";
import { ESTADOS_AUNAP, usd, type EmbarqueDetalle, type EspecieAunap, type FilaAunap, type ResumenAunap } from "@/lib/exportaciones";
import { useDetalle } from "../../compras/useDetalle";
import { enlazarProductoAunapAction, generarProformaAction, guardarPermisoAunapAction } from "../actions";
import { FormEnlaceAunap } from "../aunap/FormEnlaceAunap";
import { Aviso, BotonesDocumento } from "./comun";

const TONO: Record<FilaAunap["estado"], TonoEtiqueta> = { sin_permiso: "neutro", no_autorizada: "peligro", excede: "peligro", ok: "exito" };

/** Estados en que el cliente ya aprobó la preinvoice: se puede generar la proforma. */
const CON_PROFORMA = new Set(["confirmado", "empacado", "facturado", "cerrado"]);

/** Rayas de agua dulce: las únicas especies del despacho que necesitan CITES (igual que `ReglasInformeAunap.RequiereCites`). */
const requiereCites = (nombre: string | null | undefined) => /^\s*(potamotrygon|paratrygon)\b/i.test(nombre ?? "");

/** Valor unitario como en la proforma: hasta 4 decimales (USD 0,0575). */
const usd4 = (v: number) => `USD ${v.toLocaleString("es-CO", { minimumFractionDigits: 2, maximumFractionDigits: 4 })}`;

const entero = (n: number | null | undefined) => (n === null || n === undefined ? "—" : n.toLocaleString("es-CO"));

/**
 * Trámites del despacho, en el orden en que se hacen: la preinvoice (paso 1) es la cotización; cuando el cliente
 * aprueba se genera la **proforma**, base de la **VUCE**; después el DEX, la factura DIAN y, si aplica, el CITES; por
 * último los documentos de aeropuerto y aduana. Todo sale de lo real y alimenta el informe mensual AUNAP.
 */
export function PasoAunap({ d, puedeGestionar, puedeConfigurar }: { d: EmbarqueDetalle; puedeGestionar: boolean; puedeConfigurar: boolean }) {
  const e = d.embarque;
  const [version, setVersion] = useState(0);
  const { cargando, datos: resumen, error } = useDetalle<ResumenAunap>(`/api/exportaciones/embarques/${e.id}/aunap`, version);

  if (cargando) return <p className="text-sm text-texto-suave">Cargando…</p>;
  if (error || !resumen) return <p className="text-sm text-peligro">{error ?? "No se pudo cargar."}</p>;

  const bloqueado = resumen.sinCodigo.length > 0;
  const puede = puedeGestionar && e.estado !== "cancelado";
  return (
    <div className="flex flex-col gap-6">
      {resumen.avisos.map((a) => (
        <p key={a} className="flex items-start gap-2 rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto">
          <TriangleAlert className="mt-0.5 size-4 shrink-0" aria-hidden /> {a}
        </p>
      ))}
      {bloqueado ? (
        <p className="text-sm text-texto-suave">
          Revisa los códigos en{" "}
          <Link href="/exportaciones/aunap" className="text-acento hover:underline">
            Exportaciones → AUNAP
          </Link>
          . Si la especie no está en la resolución, hay que retirarla del pedido o tramitar su autorización ante la AUNAP.
        </p>
      ) : null}

      <Proforma
        d={d}
        resumen={resumen}
        puede={puede}
        puedeConfigurar={puedeConfigurar}
        bloqueado={bloqueado}
        onGenerada={() => setVersion((v) => v + 1)}
      />

      <TramitesForm
        key={`${resumen.permiso?.actualizadoEn ?? "nuevo"}-${version}`}
        llevaRayas={[...d.lineas, ...d.empaque].some((l) => requiereCites(l.nombreCientifico))}
        embarqueId={e.id}
        resumen={resumen}
        puede={puede}
        onGuardado={() => setVersion((v) => v + 1)}
      />

      <section className="flex flex-col gap-3">
        <h2 className="text-base font-semibold text-texto">5 · Aeropuerto y aduana</h2>
        <p className="text-sm text-texto-suave">Salen del empaque real, con el código y el nombre de la Resolución AUNAP.</p>
        <Documento
          titulo="Packing list de aeropuerto y aduana"
          detalle="El empaque real, caja por caja."
          embarqueId={e.id}
          tipo="packing_aduana"
          motivo={bloqueado ? "Hay especies sin código AUNAP." : !resumen.hayEmpaque ? "Falta registrar el empaque real (paso Empaque)." : null}
        />
        <Documento
          titulo="Custom invoice"
          detalle="La factura real agrupada por especie AUNAP: mismos totales que la factura comercial."
          embarqueId={e.id}
          tipo="factura_aduana"
          motivo={bloqueado ? "Hay especies sin código AUNAP." : !resumen.hayEmpaque ? "Falta registrar el empaque real (paso Empaque)." : null}
        />
        <div className="flex flex-col gap-2 rounded-md border border-dashed border-borde p-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="min-w-0">
            <p className="font-medium text-texto">Certificado ICA</p>
            <p className="text-sm text-texto-suave">Para los despachos que lo exigen. Se agrega en una próxima fase.</p>
          </div>
          <Etiqueta texto="Próximamente" tono="neutro" />
        </div>
      </section>
    </div>
  );
}

function Proforma({
  d,
  resumen,
  puede,
  puedeConfigurar,
  bloqueado,
  onGenerada,
}: {
  d: EmbarqueDetalle;
  resumen: ResumenAunap;
  puede: boolean;
  puedeConfigurar: boolean;
  bloqueado: boolean;
  onGenerada: () => void;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [mensaje, setMensaje] = useState<string | null>(null);
  const e = d.embarque;
  const numero = resumen.permiso?.proformaNumero ?? null;
  const aprobado = CON_PROFORMA.has(e.estado);

  const generar = () =>
    iniciar(async () => {
      const r = await generarProformaAction(e.id);
      setMensaje(r.error ?? null);
      if (!r.error) {
        onGenerada();
        router.refresh();
      }
    });

  return (
    <section className="flex flex-col gap-3">
      <div>
        <h2 className="text-base font-semibold text-texto">1 · Proforma</h2>
        <p className="text-sm text-texto-suave">
          La preinvoice es la cotización al cliente. Cuando la aprueba, la proforma es el documento con el que se tramita la VUCE.
        </p>
      </div>
      {numero ? (
        <div className="flex flex-col gap-2 rounded-md border border-borde bg-superficie p-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex min-w-0 items-center gap-2">
            <FileCheck2 className="size-5 shrink-0 text-exito-texto" aria-hidden />
            <div>
              <p className="font-medium text-texto">Proforma {numero}</p>
              <p className="text-sm text-texto-suave">{fecha(resumen.permiso?.proformaFecha)} · especies y cantidades del pedido</p>
            </div>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <BotonesDocumento embarqueId={e.id} tipo="solicitud_aunap" correoCliente={null} puedeEnviar={false} excel={false} />
            {/* Especies y cantidades reales; el valor unitario va en blanco para diligenciarlo en la VUCE. */}
            <a
              href={`/archivos/exportaciones/${e.id}/proforma-excel`}
              className={`${botonSecundarioClass} gap-2`}
              aria-label={`Descargar la proforma ${numero} en Excel, con el valor unitario en blanco`}
            >
              <FileSpreadsheet className="size-4" aria-hidden /> Excel
            </a>
          </div>
        </div>
      ) : aprobado ? (
        puede ? (
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <button type="button" disabled={pendiente || bloqueado || d.lineas.length === 0} onClick={generar} className={`${botonPrimarioClass} w-full sm:w-auto`}>
              {pendiente ? "Generando…" : "Generar proforma"}
            </button>
            <p className="text-sm text-texto-suave">
              {bloqueado ? "Hay especies sin código AUNAP." : d.lineas.length === 0 ? "El embarque no tiene especies." : "Le asigna número y fecha."}
            </p>
          </div>
        ) : (
          <p className="text-sm text-texto-suave">Aún no se ha generado.</p>
        )
      ) : (
        <p className="rounded-md bg-info-fondo px-3 py-2 text-sm text-info-texto">
          Se genera cuando el cliente aprueba la preinvoice: marca el embarque como <strong>confirmado</strong>.
        </p>
      )}
      {mensaje ? <Aviso texto={mensaje} error /> : null}
      <LineasProforma d={d} resumen={resumen} puedeConfigurar={puedeConfigurar} onEnlazado={onGenerada} />
    </section>
  );
}

/**
 * Lo que dice (o dirá) la proforma, como la del Excel: código y nombres de la lista AUNAP, cantidad, valor unitario y total,
 * todo del pedido aprobado. Los productos sin código no entran: se les asigna desde aquí (queda en el catálogo).
 */
function LineasProforma({
  d,
  resumen,
  puedeConfigurar,
  onEnlazado,
}: {
  d: EmbarqueDetalle;
  resumen: ResumenAunap;
  puedeConfigurar: boolean;
  onEnlazado: () => void;
}) {
  const router = useRouter();
  const [enlazando, setEnlazando] = useState<ResumenAunap["sinCodigo"][number] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pendiente, iniciar] = useTransition();
  const especies = useDetalle<EspecieAunap[]>(enlazando ? "/api/exportaciones/aunap/especies" : null, 0);
  const lineas = resumen.proforma ?? [];
  if (lineas.length === 0 && resumen.sinCodigo.length === 0) return null;
  const subtotal = lineas.reduce((s, l) => s + l.total, 0);
  const descuento = d.embarque.descuentoPeces;

  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold text-texto">{resumen.permiso?.proformaNumero ? "Contenido de la proforma" : "Así quedará la proforma"}</h3>
      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr>
            <th className="px-3 py-2 font-medium">Código</th>
            <th className="px-3 py-2 font-medium">Nombre científico</th>
            <th className="hidden px-3 py-2 font-medium md:table-cell">Nombre común</th>
            <th className="px-3 py-2 text-right font-medium">Cantidad</th>
            <th className="hidden px-3 py-2 text-right font-medium sm:table-cell">Vlr unit.</th>
            <th className="px-3 py-2 text-right font-medium">Total</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {lineas.map((l) => (
            <tr key={l.codigo} className="border-b border-borde last:border-0">
              <td className="px-3 py-2 font-mono text-xs">{l.codigo}</td>
              <td className="px-3 py-2">
                <span className="italic text-texto">{l.nombreCientifico}</span>
                <span className="block text-xs text-texto-suave md:hidden">{l.nombreComun}</span>
              </td>
              <td className="hidden px-3 py-2 md:table-cell">{l.nombreComun || "—"}</td>
              <td className="px-3 py-2 text-right tabular-nums">{entero(l.cantidad)}</td>
              <td className="hidden px-3 py-2 text-right tabular-nums sm:table-cell">{usd4(l.precioPromedio)}</td>
              <td className="px-3 py-2 text-right tabular-nums">{usd(l.total)}</td>
            </tr>
          ))}
          {resumen.sinCodigo.map((s) => (
            <tr key={s.productoId} className="border-b border-borde bg-advertencia-fondo last:border-0">
              <td className="px-3 py-2 text-xs text-advertencia-texto">Sin código</td>
              <td className="px-3 py-2">
                <span className="text-xs text-texto-suave">{s.productoCodigo}</span> <span className="italic text-texto">{s.nombreCientifico}</span>
                <span className="block text-xs text-advertencia-texto">No entra en la proforma hasta tener código.</span>
                {puedeConfigurar ? (
                  <button
                    type="button"
                    onClick={() => {
                      setError(null);
                      setEnlazando(s);
                    }}
                    className={`${botonSecundarioClass} mt-2 text-sm`}
                    aria-label={`Asignar código AUNAP a ${s.productoCodigo}`}
                  >
                    Asignar código
                  </button>
                ) : null}
              </td>
              <td className="hidden px-3 py-2 md:table-cell" />
              <td className="px-3 py-2 text-right tabular-nums">{entero(s.cantidad)}</td>
              <td className="hidden px-3 py-2 sm:table-cell" />
              <td className="px-3 py-2 text-right text-texto-suave">—</td>
            </tr>
          ))}
        </tbody>
      </TablaResponsive>
      <dl className="flex flex-col items-end gap-1 text-sm">
        <div className="flex gap-3">
          <dt className="text-texto-suave">Subtotal</dt>
          <dd className="tabular-nums text-texto">{usd(subtotal)}</dd>
        </div>
        {descuento > 0 ? (
          <div className="flex gap-3">
            <dt className="text-texto-suave">Descuento del cliente</dt>
            <dd className="tabular-nums text-texto">{descuento.toLocaleString("es-CO")} %</dd>
          </div>
        ) : null}
      </dl>
      <p className="text-xs text-texto-suave">
        Precios y cantidades son los de la preinvoice aprobada. Para cambiarlos, reabre la preinvoice con el motivo: así
        preinvoice, proforma y factura dicen lo mismo.
      </p>

      <Dialogo
        titulo={enlazando ? `Código AUNAP de ${enlazando.productoCodigo}` : ""}
        abierto={enlazando !== null}
        onCerrar={() => setEnlazando(null)}
        ancho="max-w-xl"
      >
        {enlazando ? (
          especies.datos ? (
            <FormEnlaceAunap
              key={enlazando.productoId}
              producto={enlazando}
              especies={especies.datos.filter((x) => x.activo)}
              pendiente={pendiente}
              error={error}
              onGuardar={(especieId) =>
                iniciar(async () => {
                  const r = await enlazarProductoAunapAction(enlazando.productoId, especieId);
                  if (r.error) {
                    setError(r.error);
                    return;
                  }
                  setEnlazando(null);
                  onEnlazado();
                  router.refresh();
                })
              }
            />
          ) : (
            <p className="text-sm text-texto-suave">{especies.error ?? "Cargando el listado AUNAP…"}</p>
          )
        ) : null}
      </Dialogo>
    </div>
  );
}

function Documento({ titulo, detalle, embarqueId, tipo, motivo }: { titulo: string; detalle: string; embarqueId: string; tipo: string; motivo: string | null }) {
  return (
    <div className="flex flex-col gap-2 rounded-md border border-borde bg-superficie p-3 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        <p className="font-medium text-texto">{titulo}</p>
        <p className="text-sm text-texto-suave">{motivo ?? detalle}</p>
      </div>
      {motivo ? <Etiqueta texto="No disponible" tono="neutro" /> : <BotonesDocumento embarqueId={embarqueId} tipo={tipo} correoCliente={null} puedeEnviar={false} />}
    </div>
  );
}

function TramitesForm({
  embarqueId,
  resumen,
  puede,
  llevaRayas,
  onGuardado,
}: {
  embarqueId: string;
  resumen: ResumenAunap;
  puede: boolean;
  llevaRayas: boolean;
  onGuardado: () => void;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [mensaje, setMensaje] = useState<{ texto: string; error: boolean } | null>(null);
  const t = resumen.permiso;
  const [campos, setCampos] = useState({
    numero: t?.numero ?? "",
    vuceFechaSolicitud: t?.vuceFechaSolicitud ?? "",
    fecha: t?.fecha ?? "",
    dexNumero: t?.dexNumero ?? "",
    facturaDian: t?.facturaDian ?? "",
    citesNumero: t?.citesNumero ?? "",
    citesFecha: t?.citesFecha ?? "",
  });
  const [autorizados, setAutorizados] = useState<Record<string, string>>(
    Object.fromEntries(resumen.filas.map((f) => [f.especieAunapId, f.autorizado === null ? "" : String(f.autorizado)])),
  );
  const cambiar = (clave: keyof typeof campos) => (ev: React.ChangeEvent<HTMLInputElement>) =>
    setCampos((c) => ({ ...c, [clave]: ev.target.value }));
  const texto = (clave: keyof typeof campos, id: string, maximo: number, placeholder?: string) => (
    <input id={id} className={inputClass} value={campos[clave]} onChange={cambiar(clave)} maxLength={maximo} placeholder={placeholder} disabled={!puede} />
  );
  const dia = (clave: keyof typeof campos, id: string) => (
    <input id={id} type="date" className={inputClass} value={campos[clave]} onChange={cambiar(clave)} disabled={!puede} />
  );

  const guardar = () =>
    iniciar(async () => {
      const r = await guardarPermisoAunapAction(embarqueId, {
        numero: campos.numero || null,
        fecha: campos.fecha || null,
        vuceFechaSolicitud: campos.vuceFechaSolicitud || null,
        dexNumero: campos.dexNumero || null,
        facturaDian: campos.facturaDian || null,
        citesNumero: campos.citesNumero || null,
        citesFecha: campos.citesFecha || null,
        notas: t?.notas ?? null,
        lineas: resumen.filas.map((f) => ({ especieAunapId: f.especieAunapId, cantidad: Number(autorizados[f.especieAunapId] || 0) })),
      });
      setMensaje(r.error ? { texto: r.error, error: true } : { texto: "Trámites guardados.", error: false });
      if (!r.error) {
        onGuardado();
        router.refresh();
      }
    });

  return (
    <div className="flex flex-col gap-6">
      <section className="flex flex-col gap-3">
        <div>
          <h2 className="text-base font-semibold text-texto">2 · VUCE</h2>
          <p className="text-sm text-texto-suave">Todo despacho tiene su VUCE. Escribe lo que aprobó, especie por especie.</p>
        </div>
        <RejillaCampos>
          <Campo label="N.º de trámite (TM)" htmlFor="vuce-numero">
            {texto("numero", "vuce-numero", 60, "TM-00017927-20260918")}
          </Campo>
          <Campo label="Fecha de solicitud" htmlFor="vuce-solicitud">
            {dia("vuceFechaSolicitud", "vuce-solicitud")}
          </Campo>
          <Campo label="Fecha de aprobación" htmlFor="vuce-aprobacion">
            {dia("fecha", "vuce-aprobacion")}
          </Campo>
        </RejillaCampos>

        <TablaResponsive compactaEnMovil>
          <EncabezadoTabla>
            <tr>
              <th className="px-3 py-2 font-medium">Especie AUNAP</th>
              <th className="hidden px-3 py-2 text-right font-medium md:table-cell">Pedido</th>
              <th className="px-3 py-2 text-right font-medium">Aprobado</th>
              <th className="hidden px-3 py-2 text-right font-medium md:table-cell">Empacado</th>
              <th className="px-3 py-2 font-medium">Estado</th>
            </tr>
          </EncabezadoTabla>
          <tbody>
            {resumen.filas.length === 0 ? (
              <tr>
                <td colSpan={5} className="px-3 py-6 text-center text-texto-suave">
                  Sin especies con código AUNAP.
                </td>
              </tr>
            ) : null}
            {resumen.filas.map((f) => (
              <tr key={f.especieAunapId} className="border-b border-borde align-top last:border-0">
                <td className="px-3 py-2">
                  <span className="font-mono text-xs text-texto-suave">{f.codigo}</span> <span className="italic text-texto">{f.nombreCientifico}</span>
                  <span className="block text-xs text-texto-suave">{f.productos.join(", ")}</span>
                  <span className="block text-xs text-texto-suave md:hidden">
                    Pedido {entero(f.solicitado)} · empacado {entero(f.empacado)}
                  </span>
                </td>
                <td className="hidden px-3 py-2 text-right tabular-nums md:table-cell">{entero(f.solicitado)}</td>
                <td className="px-3 py-2 text-right">
                  <input
                    type="number"
                    min={0}
                    inputMode="numeric"
                    aria-label={`Cantidad aprobada de ${f.nombreCientifico}`}
                    className={`${inputClass} w-24 text-right`}
                    value={autorizados[f.especieAunapId] ?? ""}
                    onChange={(ev) => setAutorizados((a) => ({ ...a, [f.especieAunapId]: ev.target.value }))}
                    disabled={!puede}
                  />
                </td>
                <td className="hidden px-3 py-2 text-right tabular-nums md:table-cell">{entero(f.empacado)}</td>
                <td className="px-3 py-2">
                  <Etiqueta texto={ESTADOS_AUNAP[f.estado]} tono={TONO[f.estado]} />
                </td>
              </tr>
            ))}
          </tbody>
        </TablaResponsive>
        {puede && resumen.filas.length > 0 ? (
          <button
            type="button"
            className={`${botonSecundarioClass} w-full sm:w-fit`}
            onClick={() => setAutorizados(Object.fromEntries(resumen.filas.map((f) => [f.especieAunapId, String(f.solicitado)])))}
          >
            Copiar lo pedido
          </button>
        ) : null}
        <p className="text-xs text-texto-suave">Si lo empacado supera lo aprobado, pide la ampliación antes de despachar.</p>
      </section>

      <section className="flex flex-col gap-3">
        <h2 className="text-base font-semibold text-texto">3 · DEX y factura DIAN</h2>
        <RejillaCampos>
          <Campo label="N.º documento DEX" htmlFor="dex">
            {texto("dexNumero", "dex", 40)}
          </Campo>
          <Campo label="Factura DIAN (Siigo)" htmlFor="factura-dian" hint="La factura electrónica, ej. JRE437.">
            {texto("facturaDian", "factura-dian", 40)}
          </Campo>
        </RejillaCampos>
      </section>

      <section className="flex flex-col gap-3">
        <h2 className="text-base font-semibold text-texto">4 · CITES</h2>
        {llevaRayas || campos.citesNumero || campos.citesFecha ? (
          <>
            {llevaRayas ? <p className="text-sm text-texto-suave">El despacho lleva rayas: necesita CITES.</p> : null}
            <RejillaCampos>
              <Campo label="N.º CITES" htmlFor="cites">
                {texto("citesNumero", "cites", 60)}
              </Campo>
              <Campo label="Fecha de aprobación CITES" htmlFor="cites-fecha">
                {dia("citesFecha", "cites-fecha")}
              </Campo>
            </RejillaCampos>
          </>
        ) : (
          <p className="text-sm text-texto-suave">No aplica: el CITES solo se pide cuando el despacho lleva rayas.</p>
        )}
      </section>

      {mensaje ? <Aviso texto={mensaje.texto} error={mensaje.error} /> : null}
      {puede ? (
        <button type="button" disabled={pendiente} className={`${botonPrimarioClass} w-full sm:w-fit`} onClick={guardar}>
          {pendiente ? "Guardando…" : "Guardar trámites"}
        </button>
      ) : null}
    </div>
  );
}
