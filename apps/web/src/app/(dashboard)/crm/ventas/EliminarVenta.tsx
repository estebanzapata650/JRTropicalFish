"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { Dialogo } from "@/components/Dialogo";
import { Campo } from "@/components/campos";
import type { Venta } from "@/lib/crm";
import { botonPeligroClass, botonSecundarioClass, inputClass, textareaClass } from "@/lib/estilos";
import { useDetalle } from "../../compras/useDetalle";
import { eliminarVentaAction } from "../actions";

/** Lo que la API dice que se va a borrar con la venta. */
type Resumen = {
  ventaCodigo: string;
  oportunidadCodigo: string | null;
  cotizaciones: string | null;
  pedidos: string | null;
  embarques: string | null;
  facturaNumero: number | null;
  pecesDespachados: number;
  documentos: number;
  sePuedeEliminar: boolean;
};

/**
 * Eliminar una venta (permiso `ventas:eliminar`): muestra qué se borra, pide el motivo y la contraseña de quien elimina.
 * Con factura emitida no se puede.
 */
export function EliminarVenta({ venta, onCerrar }: { venta: Venta | null; onCerrar: () => void }) {
  return (
    <Dialogo titulo={venta ? `Eliminar ${venta.codigo}` : ""} abierto={venta !== null} onCerrar={onCerrar}>
      {venta ? <Formulario key={venta.id} venta={venta} onCerrar={onCerrar} /> : null}
    </Dialogo>
  );
}

function Formulario({ venta, onCerrar }: { venta: Venta; onCerrar: () => void }) {
  const router = useRouter();
  const resumen = useDetalle<Resumen>(`/api/crm/ventas/${venta.id}/eliminacion`);
  const [motivo, setMotivo] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [procesando, iniciar] = useTransition();
  const r = resumen.datos;
  const valido = motivo.trim().length >= 5 && password.length > 0 && !!r?.sePuedeEliminar;

  if (resumen.cargando) return <p className="text-sm text-texto-suave">Revisando qué depende de esta venta…</p>;
  if (resumen.error || !r) return <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{resumen.error ?? "No se pudo revisar la venta."}</p>;

  const filas: [string, string][] = [
    ["Venta", `${r.ventaCodigo} · ${venta.clienteNombre}`],
    ...(r.cotizaciones ? [["Cotización", `${r.cotizaciones} (vuelve a «enviada» en ${r.oportunidadCodigo ?? "la oportunidad"})`] as [string, string]] : []),
    ...(r.oportunidadCodigo ? [["Oportunidad", `${r.oportunidadCodigo} vuelve a Pre-invoice`] as [string, string]] : []),
    ...(r.pedidos ? [["Pedido de bodega", r.pedidos] as [string, string]] : []),
    ...(r.embarques ? [["Embarque", `${r.embarques}${r.documentos ? ` con ${r.documentos} documento(s) guardado(s)` : ""}`] as [string, string]] : []),
    ...(r.pecesDespachados > 0
      ? [["Bodega", `${r.pecesDespachados.toLocaleString("es-CO")} peces despachados vuelven a su lote y acuario de origen`] as [string, string]]
      : []),
  ];

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(ev) => {
        ev.preventDefault();
        if (!valido) return;
        iniciar(async () => {
          const res = await eliminarVentaAction(venta.id, motivo.trim(), password);
          if (res.error) {
            setError(res.error);
            setPassword("");
            return;
          }
          onCerrar();
          router.refresh();
        });
      }}
    >
      {!r.sePuedeEliminar ? (
        <p role="alert" className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">
          Tiene la factura n.º {r.facturaNumero} emitida: no se puede eliminar. Si hay un error, se corrige con nota crédito.
        </p>
      ) : (
        <p className="text-sm text-texto">
          Se elimina de forma <strong>definitiva</strong>. Queda en el historial quién, cuándo y por qué.
        </p>
      )}
      <dl className="flex flex-col divide-y divide-borde rounded-md border border-borde text-sm">
        {filas.map(([k, v]) => (
          <div key={k} className="flex flex-col gap-0.5 px-3 py-2 sm:flex-row sm:gap-3">
            <dt className="shrink-0 font-medium text-texto sm:w-36">{k}</dt>
            <dd className="min-w-0 text-texto-suave">{v}</dd>
          </div>
        ))}
      </dl>
      {r.sePuedeEliminar ? (
        <>
          <Campo label="Motivo" htmlFor="eliminar-motivo" hint="Por qué se borra (por ejemplo: venta de prueba, cliente equivocado).">
            <textarea
              id="eliminar-motivo"
              required
              minLength={5}
              maxLength={500}
              value={motivo}
              onChange={(ev) => setMotivo(ev.target.value)}
              className={textareaClass}
            />
          </Campo>
          <Campo label="Tu contraseña" htmlFor="eliminar-password" hint="La misma con la que entras al sistema: confirma que eres tú.">
            <input
              id="eliminar-password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(ev) => setPassword(ev.target.value)}
              className={inputClass}
            />
          </Campo>
        </>
      ) : null}
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" onClick={onCerrar} className={botonSecundarioClass}>
          Cancelar
        </button>
        {r.sePuedeEliminar ? (
          <button type="submit" disabled={procesando || !valido} className={botonPeligroClass}>
            {procesando ? "Eliminando…" : "Eliminar definitivamente"}
          </button>
        ) : null}
      </div>
    </form>
  );
}
