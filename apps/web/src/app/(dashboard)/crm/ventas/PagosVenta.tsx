"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { ArrowRightLeft, Plus } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { BotonIcono, Campo, Etiqueta } from "@/components/campos";
import { DialogoConfirmacion } from "@/components/DialogoConfirmacion";
import { ESTADOS_PAGO, tonoPago, type CreditoDisponible, type CreditoVenta, type PagosVenta as Pagos, type PagoVenta, type Venta } from "@/lib/crm";
import { botonPrimarioClass, botonSecundarioClass, inputClass } from "@/lib/estilos";
import { dinero, fecha } from "@/lib/formato";
import { useDetalle } from "../../compras/useDetalle";
import { aplicarCreditoAction, eliminarPagoAction, quitarCreditoAction, registrarPagoAction } from "../actions";

const numero = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

/** De dónde viene (o a dónde fue) un crédito: la factura si la hay, si no la venta. */
const nombreVenta = (codigo: string, factura: string | null) => (factura ? `factura ${factura} (${codigo})` : codigo);

/**
 * Pagos del cliente a una venta: lo recibido frente al total y cada abono (fecha, monto, TRM del día si es USD). Aprobar la
 * preinvoice no es recibir el dinero: aquí se registra cuando llega. El estado de pago lo calcula el sistema.
 */
export function PagosVentaDialogo({
  venta,
  puedeRegistrar,
  hoy,
  onCerrar,
}: {
  venta: Venta | null;
  puedeRegistrar: boolean;
  hoy: string;
  onCerrar: () => void;
}) {
  return (
    <Dialogo titulo={venta ? `Pagos de ${venta.codigo}` : ""} abierto={venta !== null} onCerrar={onCerrar}>
      {venta ? (
        <PanelPagos key={venta.id} ventaId={venta.id} clienteNombre={venta.clienteNombre} trmSugerida={venta.trm} puedeRegistrar={puedeRegistrar} hoy={hoy} />
      ) : null}
    </Dialogo>
  );
}

/**
 * Lo recibido de una venta frente a lo que el cliente debe (total − nota crédito): abonos, saldo a favor traído de otros
 * pedidos del cliente o llevado a otros, y el saldo a favor que el cliente tiene en otras ventas para aplicar aquí. Se usa en
 * el diálogo de pagos de Ventas y en el paso Balance del embarque.
 */
export function PanelPagos({
  ventaId,
  clienteNombre,
  trmSugerida,
  puedeRegistrar,
  hoy,
  version: versionExterna = 0,
}: {
  ventaId: string;
  clienteNombre: string;
  trmSugerida: number | null;
  puedeRegistrar: boolean;
  hoy: string;
  /** Cambia cuando la página se refrescó por fuera (para volver a leer). */
  version?: number;
}) {
  const router = useRouter();
  const [version, setVersion] = useState(0);
  const datos = useDetalle<Pagos>(`/api/crm/ventas/${ventaId}/pagos`, version + versionExterna);
  const [quitar, setQuitar] = useState<PagoVenta | null>(null);
  const [quitarCredito, setQuitarCredito] = useState<CreditoVenta | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [procesando, iniciar] = useTransition();

  if (datos.cargando && !datos.datos) return <p className="text-sm text-texto-suave">Cargando pagos…</p>;
  if (datos.error || !datos.datos) return <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{datos.error ?? "No se pudieron cargar los pagos."}</p>;
  const { resumen: r, pagos, creditos, disponibles } = datos.datos;
  const usd = r.moneda === "USD";
  const recargar = () => {
    setVersion((v) => v + 1);
    router.refresh();
  };

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-2 rounded-md border border-borde p-3 text-sm">
        <div className="flex items-center justify-between gap-3">
          <span className="text-texto-suave">{clienteNombre}</span>
          <Etiqueta texto={ESTADOS_PAGO[r.estadoPago] ?? r.estadoPago} tono={tonoPago(r.estadoPago)} />
        </div>
        <dl className="grid grid-cols-3 gap-2 text-center">
          <div>
            <dt className="text-xs text-texto-suave">{r.notaCredito > 0 ? "Debe (factura − NC)" : "Total"}</dt>
            <dd className="font-medium tabular-nums text-texto">{dinero(r.neto, r.moneda)}</dd>
          </div>
          <div>
            <dt className="text-xs text-texto-suave">Recibido</dt>
            <dd className="font-medium tabular-nums text-texto">{dinero(r.recibido, r.moneda)}</dd>
          </div>
          <div>
            <dt className="text-xs text-texto-suave">{r.aFavor > 0 ? "A favor del cliente" : "Saldo"}</dt>
            <dd className={`font-medium tabular-nums ${r.aFavor > 0 ? "text-exito-texto" : "text-texto"}`}>{dinero(r.aFavor > 0 ? r.aFavor : r.saldo, r.moneda)}</dd>
          </div>
        </dl>
        {r.notaCredito > 0 ? (
          <p className="text-xs text-texto-suave">
            Factura {dinero(r.total, r.moneda)} menos nota crédito {dinero(r.notaCredito, r.moneda)}.
          </p>
        ) : null}
        {r.aFavor > 0 ? (
          <p className="text-xs text-texto-suave">El saldo a favor se aplica como pago en el próximo pedido del cliente (desde los pagos de esa venta).</p>
        ) : null}
        {r.abonos === 0 && creditos.length === 0 && r.estadoPago !== "pendiente" ? (
          <p className="text-xs text-texto-suave">
            El estado viene de antes de registrar pagos. Al registrar el primero, se calcula con lo recibido.
          </p>
        ) : null}
      </div>

      <section aria-labelledby={`titulo-abonos-${ventaId}`} className="flex flex-col gap-2">
        <h3 id={`titulo-abonos-${ventaId}`} className="text-sm font-semibold text-texto">
          Abonos ({pagos.length})
        </h3>
        {pagos.length === 0 ? (
          <p className="text-sm text-texto-suave">Aún no se ha registrado ningún pago.</p>
        ) : (
          <ul className="flex flex-col divide-y divide-borde rounded-md border border-borde text-sm">
            {pagos.map((p) => (
              <li key={p.id} className="flex items-start justify-between gap-3 px-3 py-2">
                <span className="min-w-0 text-texto">
                  <span className="font-medium tabular-nums">{dinero(p.monto, r.moneda)}</span> · {fecha(p.fecha)}
                  <span className="block text-xs text-texto-suave">
                    {[p.trm ? `TRM ${p.trm.toLocaleString("es-CO")}` : null, p.referencia, p.notas, p.registradoPor].filter(Boolean).join(" · ")}
                  </span>
                </span>
                {puedeRegistrar ? (
                  <BotonIcono accion="eliminar" etiqueta={`Quitar el pago de ${dinero(p.monto, r.moneda)} del ${fecha(p.fecha)}`} onClick={() => setQuitar(p)} />
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </section>

      {creditos.length > 0 ? (
        <section aria-labelledby={`titulo-creditos-${ventaId}`} className="flex flex-col gap-2">
          <h3 id={`titulo-creditos-${ventaId}`} className="text-sm font-semibold text-texto">
            Saldo a favor entre pedidos ({creditos.length})
          </h3>
          <ul className="flex flex-col divide-y divide-borde rounded-md border border-borde text-sm">
            {creditos.map((c) => (
              <li key={c.id} className="flex items-start justify-between gap-3 px-3 py-2">
                <span className="min-w-0 text-texto">
                  <span className="font-medium tabular-nums">{c.recibido ? "" : "−"}{dinero(c.monto, r.moneda)}</span> ·{" "}
                  {c.recibido ? "traído de" : "llevado a"} {nombreVenta(c.otraVentaCodigo, c.otraFactura)}
                  <span className="block text-xs text-texto-suave">{[fecha(c.fecha), c.registradoPor].filter(Boolean).join(" · ")}</span>
                </span>
                {puedeRegistrar ? (
                  <BotonIcono
                    accion="eliminar"
                    etiqueta={`Quitar el crédito de ${dinero(c.monto, r.moneda)} ${c.recibido ? "traído de" : "llevado a"} ${c.otraVentaCodigo}`}
                    onClick={() => setQuitarCredito(c)}
                  />
                ) : null}
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      {puedeRegistrar && r.saldo > 0 && disponibles.length > 0 ? (
        <CreditosDisponibles
          ventaId={ventaId}
          disponibles={disponibles}
          saldo={r.saldo}
          moneda={r.moneda}
          hoy={hoy}
          onAplicado={recargar}
        />
      ) : null}

      {puedeRegistrar && r.saldo > 0 ? (
        <FormPago
          key={`${version}`}
          saldo={r.saldo}
          moneda={r.moneda}
          usd={usd}
          trmSugerida={trmSugerida}
          hoy={hoy}
          onGuardar={(cuerpo, listo) =>
            iniciar(async () => {
              const res = await registrarPagoAction(ventaId, cuerpo);
              listo(res.error ?? null);
              if (!res.error) recargar();
            })
          }
          procesando={procesando}
        />
      ) : null}

      <DialogoConfirmacion
        titulo={quitar ? `Quitar el pago de ${dinero(quitar.monto, r.moneda)}` : ""}
        mensaje="El estado de pago de la venta se recalcula. Queda en el historial."
        textoConfirmar="Quitar"
        peligro
        abierto={quitar !== null}
        procesando={procesando}
        error={error}
        onConfirmar={() =>
          quitar &&
          iniciar(async () => {
            const res = await eliminarPagoAction(ventaId, quitar.id);
            if (res.error) {
              setError(res.error);
              return;
            }
            setError(null);
            setQuitar(null);
            recargar();
          })
        }
        onCerrar={() => {
          setQuitar(null);
          setError(null);
        }}
      />
      <DialogoConfirmacion
        titulo={quitarCredito ? `Quitar el crédito de ${dinero(quitarCredito.monto, r.moneda)}` : ""}
        mensaje={
          quitarCredito
            ? `El saldo vuelve a ${quitarCredito.recibido ? quitarCredito.otraVentaCodigo : "esta venta"} y las dos ventas recalculan su estado de pago. Queda en el historial.`
            : ""
        }
        textoConfirmar="Quitar"
        peligro
        abierto={quitarCredito !== null}
        procesando={procesando}
        error={error}
        onConfirmar={() =>
          quitarCredito &&
          iniciar(async () => {
            const res = await quitarCreditoAction(ventaId, quitarCredito.id);
            if (res.error) {
              setError(res.error);
              return;
            }
            setError(null);
            setQuitarCredito(null);
            recargar();
          })
        }
        onCerrar={() => {
          setQuitarCredito(null);
          setError(null);
        }}
      />
    </div>
  );
}

/**
 * Saldo a favor que el cliente tiene en otras ventas (la nota crédito dejó pagado de más). Aplicarlo aquí cuenta como pago de
 * esta venta y lo descuenta de la otra.
 */
export function CreditosDisponibles({
  ventaId,
  disponibles,
  saldo,
  moneda,
  hoy,
  onAplicado,
}: {
  ventaId: string;
  disponibles: CreditoDisponible[];
  saldo: number;
  moneda: string;
  hoy: string;
  onAplicado: () => void;
}) {
  const [montos, setMontos] = useState<Record<string, string>>({});
  const [error, setError] = useState<string | null>(null);
  const [procesando, iniciar] = useTransition();
  return (
    <section aria-labelledby={`titulo-disponibles-${ventaId}`} className="flex flex-col gap-3 rounded-md border border-borde bg-exito-fondo p-3">
      <div className="flex flex-col gap-1">
        <h3 id={`titulo-disponibles-${ventaId}`} className="text-sm font-semibold text-texto">
          El cliente tiene saldo a favor
        </h3>
        <p className="text-xs text-texto-suave">Se aplica como pago de esta venta y se descuenta del pedido de donde viene.</p>
      </div>
      <ul className="flex flex-col gap-3">
        {disponibles.map((c) => {
          const sugerido = Math.min(c.disponible, saldo);
          const valor = montos[c.ventaId] ?? String(Math.round(sugerido * 100) / 100);
          return (
            <li key={c.ventaId} className="flex flex-col gap-2 sm:flex-row sm:items-end sm:justify-between">
              <p className="text-sm text-texto">
                <span className="font-medium tabular-nums">{dinero(c.disponible, moneda)}</span> en {nombreVenta(c.ventaCodigo, c.factura)}
              </p>
              <div className="flex items-end gap-2">
                <Campo label="Aplicar" htmlFor={`credito-${c.ventaId}`}>
                  <input
                    id={`credito-${c.ventaId}`}
                    type="number"
                    inputMode="decimal"
                    min={0.01}
                    max={sugerido}
                    step="0.01"
                    value={valor}
                    onChange={(e) => setMontos((m) => ({ ...m, [c.ventaId]: e.target.value }))}
                    className={`${inputClass} w-32`}
                  />
                </Campo>
                <button
                  type="button"
                  disabled={procesando || !numero(valor)}
                  onClick={() =>
                    iniciar(async () => {
                      const res = await aplicarCreditoAction(ventaId, { origenVentaId: c.ventaId, monto: numero(valor) ?? 0, fecha: hoy });
                      if (res.error) {
                        setError(res.error);
                        return;
                      }
                      setError(null);
                      onAplicado();
                    })
                  }
                  className={`${botonSecundarioClass} gap-2`}
                  aria-label={`Aplicar el saldo a favor de ${c.ventaCodigo}`}
                >
                  <ArrowRightLeft className="size-4" aria-hidden /> {procesando ? "Aplicando…" : "Aplicar"}
                </button>
              </div>
            </li>
          );
        })}
      </ul>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
    </section>
  );
}

function FormPago({
  saldo,
  moneda,
  usd,
  trmSugerida,
  hoy,
  procesando,
  onGuardar,
}: {
  saldo: number;
  moneda: string;
  usd: boolean;
  trmSugerida: number | null;
  hoy: string;
  procesando: boolean;
  onGuardar: (cuerpo: Record<string, unknown>, listo: (error: string | null) => void) => void;
}) {
  const [fechaPago, setFechaPago] = useState(hoy);
  const [monto, setMonto] = useState(String(saldo));
  const [trm, setTrm] = useState(trmSugerida ? String(trmSugerida) : "");
  const [referencia, setReferencia] = useState("");
  const [error, setError] = useState<string | null>(null);
  return (
    <form
      className="flex flex-col gap-4 rounded-md border border-borde p-3"
      onSubmit={(e) => {
        e.preventDefault();
        onGuardar(
          { fecha: fechaPago, monto: numero(monto) ?? 0, trm: usd ? numero(trm) : null, referencia: referencia || null, notas: null },
          setError,
        );
      }}
    >
      <h3 className="text-sm font-semibold text-texto">Registrar pago</h3>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Campo label="Fecha en que llegó" htmlFor="pago-fecha">
          <input id="pago-fecha" type="date" max={hoy} required value={fechaPago} onChange={(e) => setFechaPago(e.target.value)} className={inputClass} />
        </Campo>
        <Campo label={`Monto (${moneda})`} htmlFor="pago-monto" hint={`Saldo: ${dinero(saldo, moneda)}. Un anticipo es un pago parcial.`}>
          <input
            id="pago-monto"
            type="number"
            inputMode="decimal"
            min={0.01}
            max={saldo}
            step="0.01"
            required
            value={monto}
            onChange={(e) => setMonto(e.target.value)}
            className={inputClass}
          />
        </Campo>
        {usd ? (
          <Campo label="TRM de ese día (COP por USD)" htmlFor="pago-trm" hint="La de la monetización. Por defecto, la de la venta.">
            <input
              id="pago-trm"
              type="number"
              inputMode="decimal"
              min={1000}
              max={20000}
              step="0.01"
              required
              value={trm}
              onChange={(e) => setTrm(e.target.value)}
              className={inputClass}
            />
          </Campo>
        ) : null}
        <Campo label="Referencia (opcional)" htmlFor="pago-referencia" hint="N.º de transferencia o banco.">
          <input id="pago-referencia" maxLength={100} value={referencia} onChange={(e) => setReferencia(e.target.value)} className={inputClass} />
        </Campo>
      </div>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={procesando || !monto} className={`${botonPrimarioClass} gap-2 sm:self-end`}>
        <Plus className="size-4" aria-hidden /> {procesando ? "Guardando…" : "Registrar pago"}
      </button>
    </form>
  );
}
