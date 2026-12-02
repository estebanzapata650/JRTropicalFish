import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import type { Cliente, Comercial, Cotizacion, Venta } from "@/lib/crm";
import type { Embarque } from "@/lib/exportaciones";
import type { PedidoCliente } from "@/lib/inventario";
import { hoyNegocio } from "@/lib/formato";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { VentasCliente, type Relacionados } from "./VentasCliente";

export const metadata: Metadata = { title: "Ventas" };

/** Ventas. `?q=` llega desde el pedido o el embarque y deja la búsqueda puesta. */
export default async function VentasPage({ searchParams }: { searchParams: Promise<{ q?: string }> }) {
  const { token, permisos } = await exigirPermiso(PERMISOS.CRM_LEER);
  const { q } = await searchParams;
  const verPedidos = permisos.includes(PERMISOS.INVENTARIO_LEER);
  const verExportaciones = permisos.includes(PERMISOS.EXPORTACIONES_LEER);
  const puedeGestionar = permisos.includes(PERMISOS.VENTAS_GESTIONAR);
  const esComercial = permisos.includes(PERMISOS.CRM_VENDER);

  const [ventas, clientes, comerciales, pedidos, embarques, cotizaciones] = await Promise.all([
    apiFetch<Venta[]>("/api/v1/crm/ventas", { token }),
    puedeGestionar && permisos.includes(PERMISOS.CLIENTES_LEER)
      ? apiFetch<Cliente[]>("/api/v1/crm/clientes", { token })
      : Promise.resolve([]),
    apiFetch<Comercial[]>("/api/v1/crm/comerciales", { token }),
    verPedidos ? apiFetch<PedidoCliente[]>("/api/v1/pedidos", { token }) : Promise.resolve([]),
    verExportaciones ? apiFetch<Embarque[]>("/api/v1/exportaciones/embarques", { token }) : Promise.resolve([]),
    apiFetch<Cotizacion[]>("/api/v1/crm/cotizaciones", { token }),
  ]);
  // Lo que nació de cada venta: cotización aprobada, pedido de bodega y embarque.
  const relacionados: Relacionados = {};
  const de = (ventaId: string) => (relacionados[ventaId] ??= {});
  for (const c of cotizaciones) if (c.ventaId && c.estado === "aprobada") de(c.ventaId).cotizacion = { id: c.id, codigo: c.codigo };
  for (const p of pedidos) if (p.ventaId && p.estado !== "cancelado") de(p.ventaId).pedido = { id: p.id, codigo: p.codigo };
  for (const e of embarques) if (e.estado !== "cancelado") de(e.ventaId).embarque = { id: e.id, codigo: e.codigo };

  return (
    <VentasCliente
      ventas={ventas}
      clientes={clientes.filter((c) => c.estado !== "inactivo").map(({ id, codigo, nombreEmpresa }) => ({ id, codigo, nombreEmpresa }))}
      comerciales={comerciales}
      puedeGestionar={puedeGestionar}
      puedeAsignar={permisos.includes(PERMISOS.CRM_VER_TODO) || !esComercial}
      puedeEliminar={permisos.includes(PERMISOS.VENTAS_ELIMINAR)}
      relacionados={relacionados}
      busquedaInicial={typeof q === "string" ? q.slice(0, 60) : ""}
      verPedidos={verPedidos}
      verExportaciones={verExportaciones}
      hoy={hoyNegocio()}
    />
  );
}
