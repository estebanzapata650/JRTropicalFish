import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import type { Cotizacion, Oportunidad } from "@/lib/crm";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { CotizacionesCliente } from "./CotizacionesCliente";

export const metadata: Metadata = { title: "Cotizaciones" };

/** Cotizaciones de las oportunidades. `?oportunidad=` filtra (y preselecciona) una oportunidad. */
export default async function CotizacionesPage({ searchParams }: { searchParams: Promise<{ oportunidad?: string }> }) {
  const { token, permisos } = await exigirPermiso(PERMISOS.CRM_LEER);
  const { oportunidad } = await searchParams;
  const filtro = oportunidad && /^[0-9a-f-]{36}$/i.test(oportunidad) ? oportunidad : null;
  const [cotizaciones, oportunidades] = await Promise.all([
    apiFetch<Cotizacion[]>(`/api/v1/crm/cotizaciones${filtro ? `?oportunidadId=${filtro}` : ""}`, { token }),
    apiFetch<Oportunidad[]>("/api/v1/crm/oportunidades", { token }),
  ]);
  return (
    <CotizacionesCliente
      cotizaciones={cotizaciones}
      oportunidades={oportunidades
        .filter((o) => o.etapa !== "ganada" && o.etapa !== "perdida")
        .map((o) => ({ id: o.id, nombre: `${o.codigo} · ${o.clienteNombre}`, detalle: `${o.moneda}` }))}
      oportunidadFiltro={filtro ? (oportunidades.find((o) => o.id === filtro) ?? null) : null}
      puedeVender={permisos.includes(PERMISOS.CRM_VENDER)}
    />
  );
}
