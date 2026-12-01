import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { ApiError, apiFetch } from "@/lib/api";
import type { ListaPrecios, Producto } from "@/lib/catalogos";
import type { Cotizacion, CotizacionDetalle } from "@/lib/crm";
import type { EmbarqueDetalle } from "@/lib/exportaciones";
import type { PedidoCliente } from "@/lib/inventario";
import { hoyNegocio } from "@/lib/formato";
import { opcionesProducto } from "@/lib/inventario";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { CotizacionCliente } from "./CotizacionCliente";
import type { RutaDatos } from "../RutaComercial";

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
  const c = detalle.cotizacion;
  // Pedido y embarque que nacieron de la aprobación, para la ruta comercial.
  const [pedido, embarque] = c.ventaId
    ? await Promise.all([
        permisos.includes(PERMISOS.INVENTARIO_LEER)
          ? apiFetch<PedidoCliente | undefined>(`/api/v1/pedidos/por-venta/${c.ventaId}`, { token }).catch(() => undefined)
          : Promise.resolve(undefined),
        c.tipoVenta === "exportacion" && permisos.includes(PERMISOS.EXPORTACIONES_LEER)
          ? apiFetch<{ id: string } | undefined>(`/api/v1/exportaciones/embarques/por-venta/${c.ventaId}`, { token })
              .then((e) => (e ? apiFetch<EmbarqueDetalle>(`/api/v1/exportaciones/embarques/${e.id}`, { token }) : undefined))
              .catch(() => undefined)
          : Promise.resolve(undefined),
      ])
    : [undefined, undefined];
  const ruta: RutaDatos = {
    clienteId: c.clienteId,
    tipoVenta: c.tipoVenta,
    etapa: c.etapa,
    estado: c.estado,
    lineas: c.lineas,
    ventaCodigo: c.ventaCodigo,
    pedido: pedido ? { id: pedido.id, codigo: pedido.codigo, estado: pedido.estado } : null,
    embarque: embarque ? { id: embarque.embarque.id, codigo: embarque.embarque.codigo, estado: embarque.embarque.estado } : null,
  };
  return (
    <CotizacionCliente
      ruta={ruta}
      detalle={detalle}
      versiones={versiones.map((v) => ({ id: v.id, codigo: v.codigo, version: v.version, estado: v.estado }))}
      productos={opcionesProducto(productos, {}, true)}
      listas={listas.filter((l) => !l.esCosto && l.activo && l.moneda === detalle.cotizacion.moneda).map((l) => ({ id: l.id, nombre: l.nombre }))}
      puedeVender={puedeVender}
      hoy={hoyNegocio()}
    />
  );
}
