import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { ApiError, apiFetch } from "@/lib/api";
import type { ListaPrecios, Producto } from "@/lib/catalogos";
import type { Cotizacion, CotizacionDetalle } from "@/lib/crm";
import { hoyNegocio } from "@/lib/formato";
import { opcionesProducto } from "@/lib/inventario";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { CotizacionCliente } from "./CotizacionCliente";

export const metadata: Metadata = { title: "Cotización" };

export default async function CotizacionPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const { token, permisos } = await exigirPermiso(PERMISOS.CRM_LEER);
  let detalle: CotizacionDetalle;
  try {
    detalle = await apiFetch<CotizacionDetalle>(`/api/v1/crm/cotizaciones/${encodeURIComponent(id)}`, { token });
  } catch (err) {
    if (err instanceof ApiError && (err.status === 404 || err.status === 400)) notFound();
    throw err;
  }
  const puedeVender = permisos.includes(PERMISOS.CRM_VENDER);
  const editable = puedeVender && detalle.cotizacion.estado === "borrador";
  const [versiones, productos, listas] = await Promise.all([
    apiFetch<Cotizacion[]>(`/api/v1/crm/cotizaciones?oportunidadId=${detalle.cotizacion.oportunidadId}`, { token }),
    editable && permisos.includes(PERMISOS.CATALOGOS_LEER) ? apiFetch<Producto[]>("/api/v1/catalogos/productos", { token }) : Promise.resolve([]),
    editable && permisos.includes(PERMISOS.PRECIOS_LEER) ? apiFetch<ListaPrecios[]>("/api/v1/catalogos/precios/listas", { token }) : Promise.resolve([]),
  ]);
  return (
    <CotizacionCliente
      detalle={detalle}
      versiones={versiones.map((v) => ({ id: v.id, codigo: v.codigo, version: v.version, estado: v.estado }))}
      productos={opcionesProducto(productos, {}, true)}
      listas={listas.filter((l) => !l.esCosto && l.activo && l.moneda === detalle.cotizacion.moneda).map((l) => ({ id: l.id, nombre: l.nombre }))}
      puedeVender={puedeVender}
      hoy={hoyNegocio()}
    />
  );
}
