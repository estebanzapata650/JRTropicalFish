import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import type { Cliente, Comercial, Cotizacion, Oportunidad } from "@/lib/crm";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { CotizacionesCliente } from "./CotizacionesCliente";

export const metadata: Metadata = { title: "Cotizaciones" };

/** Cotizaciones de las oportunidades. `?oportunidad=` filtra (y preselecciona) una oportunidad. */
export default async function CotizacionesPage({ searchParams }: { searchParams: Promise<{ oportunidad?: string }> }) {
  const { token, permisos } = await exigirPermiso(PERMISOS.CRM_LEER);
  const { oportunidad } = await searchParams;
  const filtro = oportunidad && /^[0-9a-f-]{36}$/i.test(oportunidad) ? oportunidad : null;
  const puedeVender = permisos.includes(PERMISOS.CRM_VENDER);
  const esComercial = puedeVender;
  const [cotizaciones, oportunidades, clientes, comerciales] = await Promise.all([
    apiFetch<Cotizacion[]>(`/api/v1/crm/cotizaciones${filtro ? `?oportunidadId=${filtro}` : ""}`, { token }),
    apiFetch<Oportunidad[]>("/api/v1/crm/oportunidades", { token }),
    puedeVender && permisos.includes(PERMISOS.CLIENTES_LEER) ? apiFetch<Cliente[]>("/api/v1/crm/clientes", { token }) : Promise.resolve([]),
    puedeVender ? apiFetch<Comercial[]>("/api/v1/crm/comerciales", { token }) : Promise.resolve([]),
  ]);
  const abiertas = oportunidades.filter((o) => o.etapa !== "ganada" && o.etapa !== "perdida");
  const puedeAsignar = permisos.includes(PERMISOS.CRM_VER_TODO) || !esComercial;
  return (
    <CotizacionesCliente
      cotizaciones={cotizaciones}
      nuevaDatos={{
        oportunidades: abiertas.map((o) => ({
          id: o.id,
          codigo: o.codigo,
          clienteId: o.clienteId,
          nombre: `${o.codigo} · ${o.clienteNombre}`,
          detalle: o.moneda,
        })),
        clientes: clientes
          .filter((c) => c.estado !== "inactivo")
          .map((c) => ({ id: c.id, nombre: c.nombreEmpresa, detalle: c.codigo })),
        comerciales,
        puedeAsignar,
        comercialObligatorio: puedeAsignar && !esComercial,
      }}
      oportunidadFiltro={filtro ? (oportunidades.find((o) => o.id === filtro) ?? null) : null}
      puedeVender={puedeVender}
    />
  );
}
