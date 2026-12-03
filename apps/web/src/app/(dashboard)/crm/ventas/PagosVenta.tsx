"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { Plus } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { BotonIcono, Campo, Etiqueta } from "@/components/campos";
import { DialogoConfirmacion } from "@/components/DialogoConfirmacion";
import { ESTADOS_PAGO, tonoPago, type PagosVenta as Pagos, type PagoVenta, type Venta } from "@/lib/crm";
import { botonPrimarioClass, inputClass } from "@/lib/estilos";
import { dinero, fecha } from "@/lib/formato";
import { useDetalle } from "../../compras/useDetalle";
import { eliminarPagoAction, registrarPagoAction } from "../actions";

const numero = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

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
      {venta ? <Contenido key={venta.id} venta={venta} puedeRegistrar={puedeRegistrar} hoy={hoy} /> : null}
    </Dialogo>
  );
}

function Contenido({ venta, puedeRegistrar, hoy }: { venta: Venta; puedeRegistrar: boolean; hoy: string }) {
  const router = useRouter();
  const [version, setVersion] = useState(0);
  const datos = useDetalle<Pagos>(`/api/crm/ventas/${venta.id}/pagos`, version);
  const [quitar, setQuitar] = useState<PagoVenta | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [procesando, iniciar] = useTransition();

  if (datos.cargando && !datos.datos) return <p className="text-sm text-texto-suave">Cargando pagos…</p>;
  if (datos.error || !datos.datos) return <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{datos.error ?? "No se pudieron cargar los pagos."}</p>;
  const { resumen: r, pagos } = datos.datos;
  const usd = r.moneda === "USD";
  const recargar = () => {
    setVersion((v) => v + 1);
    router.refresh();
  };

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-2 rounded-md border border-borde p-3 text-sm">
        <div className="flex items-center justify-between gap-3">
          <span className="text-texto-suave">{venta.clienteNombre}</span>
          <Etiqueta texto={ESTADOS_PAGO[r.estadoPago] ?? r.estadoPago} tono={tonoPago(r.estadoPago)} />
        </div>
        <dl className="grid grid-cols-3 gap-2 text-center">
          <div>
            <dt className="text-xs text-texto-suave">Total</dt>
            <dd className="font-medium tabular-nums text-texto">{dinero(r.total, r.moneda)}</dd>
          </div>
          <div>
            <dt className="text-xs text-texto-suave">Recibido</dt>
            <dd className="font-medium tabular-nums text-texto">{dinero(r.pagado, r.moneda)}</dd>
          </div>
          <div>
            <dt className="text-xs text-texto-suave">Saldo</dt>
            <dd className="font-medium tabular-nums text-texto">{dinero(r.saldo, r.moneda)}</dd>
          </div>
        </dl>
        {r.abonos === 0 && r.estadoPago !== "pendiente" ? (
          <p className="text-xs text-texto-suave">
            El estado viene de antes de registrar pagos. Al registrar el primero, se calcula con lo recibido.
          </p>
        ) : null}
      </div>

      <section aria-labelledby="titulo-abonos" className="flex flex-col gap-2">
        <h3 id="titulo-abonos" className="text-sm font-semibold text-texto">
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

      {puedeRegistrar && r.saldo > 0 ? (
        <FormPago
          key={`${version}`}
          saldo={r.saldo}
          moneda={r.moneda}
          usd={usd}
          trmSugerida={venta.trm}
          hoy={hoy}
          onGuardar={(cuerpo, listo) =>
            iniciar(async () => {
              const res = await registrarPagoAction(venta.id, cuerpo);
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
            const res = await eliminarPagoAction(venta.id, quitar.id);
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
    </div>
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
