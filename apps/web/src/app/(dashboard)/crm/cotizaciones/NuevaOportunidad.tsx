"use client";

import { Campo } from "@/components/campos";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { TIPOS_VENTA, type Comercial } from "@/lib/crm";
import { SelectMapa } from "../comun";

/** Oportunidad que nace con la cotización (la API la crea en Pre-invoice con el monto de la cotización). */
export type DatosNuevaOportunidad = { clienteId: string; tipoVenta: string; moneda: string; comercialId: string };

export const NUEVA_OPORTUNIDAD_VACIA: DatosNuevaOportunidad = { clienteId: "", tipoVenta: "exportacion", moneda: "USD", comercialId: "" };

/** Lo que espera la API en `nuevaOportunidad` (comercial vacío = quien cotiza). */
export function nuevaOportunidadApi(d: DatosNuevaOportunidad) {
  return { clienteId: d.clienteId, tipoVenta: d.tipoVenta, moneda: d.moneda, comercialId: d.comercialId || null };
}

/** Lista para enviar: con cliente y, si quien cotiza no es comercial, con el comercial elegido. */
export function nuevaOportunidadLista(d: DatosNuevaOportunidad, comercialObligatorio: boolean) {
  return !!d.clienteId && (!comercialObligatorio || !!d.comercialId);
}

/**
 * Campos de la oportunidad nueva: cliente (salvo que venga fijo), tipo de venta, moneda y, si quien cotiza asigna a otros,
 * el comercial. Avisa si el cliente ya tiene oportunidades abiertas.
 */
export function CamposNuevaOportunidad({
  valor,
  onChange,
  clientes,
  comerciales,
  puedeAsignar,
  comercialObligatorio,
  abiertas,
  clienteFijo,
}: {
  valor: DatosNuevaOportunidad;
  onChange: (d: DatosNuevaOportunidad) => void;
  clientes: { id: string; nombre: string; detalle?: string }[];
  comerciales: Comercial[];
  puedeAsignar: boolean;
  /** Quien cotiza no es comercial: tiene que elegir a quién se asigna. */
  comercialObligatorio: boolean;
  /** Oportunidades abiertas por cliente, para avisar antes de crear otra. */
  abiertas: { clienteId: string; codigo: string }[];
  clienteFijo?: boolean;
}) {
  const ya = abiertas.filter((o) => o.clienteId === valor.clienteId).map((o) => o.codigo);
  return (
    <div className="flex flex-col gap-4">
      {clienteFijo ? null : (
        <Campo label="Cliente" htmlFor="nueva-op-cliente">
          <SelectorBuscable
            id="nueva-op-cliente"
            opciones={clientes}
            valor={valor.clienteId}
            onChange={(clienteId) => onChange({ ...valor, clienteId })}
            placeholder="Nombre, código o iniciales…"
          />
        </Campo>
      )}
      {ya.length > 0 ? (
        <p className="rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto">
          Este cliente ya tiene abierta {ya.join(", ")}. Si es el mismo negocio, elige «Oportunidad abierta» para no duplicarla.
        </p>
      ) : null}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Campo label="Tipo de venta" htmlFor="nueva-op-tipo">
          <SelectMapa
            id="nueva-op-tipo"
            valor={valor.tipoVenta}
            // Exportación se negocia en USD y nacional en COP (se puede cambiar).
            onChange={(tipoVenta) => onChange({ ...valor, tipoVenta, moneda: tipoVenta === "exportacion" ? "USD" : "COP" })}
            mapa={TIPOS_VENTA}
          />
        </Campo>
        <Campo label="Moneda" htmlFor="nueva-op-moneda">
          <SelectMapa id="nueva-op-moneda" valor={valor.moneda} onChange={(moneda) => onChange({ ...valor, moneda })} mapa={{ USD: "USD", COP: "COP" }} />
        </Campo>
      </div>
      {puedeAsignar ? (
        <Campo label="Comercial" htmlFor="nueva-op-comercial">
          <SelectorBuscable
            id="nueva-op-comercial"
            opciones={comerciales.map((c) => ({ id: c.id, nombre: c.nombre, detalle: c.email }))}
            valor={valor.comercialId}
            onChange={(comercialId) => onChange({ ...valor, comercialId })}
            placeholder="Quién lleva el negocio…"
            vacio={comercialObligatorio ? undefined : "Yo"}
          />
        </Campo>
      ) : null}
      <p className="text-sm text-texto-suave">La oportunidad se crea en etapa Pre-invoice junto con la cotización.</p>
    </div>
  );
}
