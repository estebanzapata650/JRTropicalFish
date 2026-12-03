import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import type { ListaPrecios } from "@/lib/catalogos";
import type { Cliente, Comercial, ListadoDisponibilidad, Oportunidad } from "@/lib/crm";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { DisponibilidadCliente } from "./DisponibilidadCliente";

export const metadata: Metadata = { title: "Disponibilidad" };

const uuid = (v: string | undefined) => (v && /^[0-9a-f-]{36}$/i.test(v) ? v : undefined);

/**
 * Listado de especies disponibles para el cliente: lo libre en bodega más lo que ofrecen los proveedores, con el precio de
 * una lista. Se descarga en PDF o Excel, se envía por correo y de aquí se arma la cotización. `?clienteId=&listaId=`.
 */
export default async function DisponibilidadPage({ searchParams }: { searchParams: Promise<{ clienteId?: string; listaId?: string }> }) {
  const { token, permisos } = await exigirPermiso(PERMISOS.CRM_LEER);
  const sp = await searchParams;
  const clienteId = uuid(sp.clienteId);
  const listaId = uuid(sp.listaId);
  const consulta = new URLSearchParams({ ...(clienteId ? { clienteId } : {}), ...(listaId ? { listaId } : {}) }).toString();
  const puedeVender = permisos.includes(PERMISOS.CRM_VENDER);
  const puedeAsignar = permisos.includes(PERMISOS.CRM_VER_TODO) || !puedeVender;
  const [listado, listas, clientes, oportunidades, comerciales] = await Promise.all([
    apiFetch<ListadoDisponibilidad>(`/api/v1/crm/disponibilidad${consulta ? `?${consulta}` : ""}`, { token }),
    permisos.includes(PERMISOS.PRECIOS_LEER) ? apiFetch<ListaPrecios[]>("/api/v1/catalogos/precios/listas", { token }) : Promise.resolve([]),
    permisos.includes(PERMISOS.CLIENTES_LEER) ? apiFetch<Cliente[]>("/api/v1/crm/clientes", { token }) : Promise.resolve([]),
    apiFetch<Oportunidad[]>("/api/v1/crm/oportunidades", { token }),
    puedeVender ? apiFetch<Comercial[]>("/api/v1/crm/comerciales", { token }) : Promise.resolve([]),
  ]);
  return (
    <DisponibilidadCliente
      listado={listado}
      listas={listas.filter((l) => !l.esCosto && l.activo).map((l) => ({ id: l.id, nombre: l.nombre, moneda: l.moneda }))}
      clientes={clientes.filter((c) => c.estado !== "inactivo").map((c) => ({ id: c.id, nombre: `${c.codigo} · ${c.nombreEmpresa}`, email: c.email }))}
      oportunidades={oportunidades
        .filter((o) => o.etapa !== "ganada" && o.etapa !== "perdida")
        .map((o) => ({ id: o.id, codigo: o.codigo, clienteId: o.clienteId, moneda: o.moneda, etapa: o.etapa }))}
      puedeVender={puedeVender}
      asignacion={{ comerciales, puedeAsignar, comercialObligatorio: puedeAsignar && !puedeVender }}
    />
  );
}
