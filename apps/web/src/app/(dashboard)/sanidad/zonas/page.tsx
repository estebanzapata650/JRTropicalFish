import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import { PERMISOS } from "@/lib/permisos";
import { TIPOS_FORTALECIMIENTO, type FichaResumen, type Medicamento, type PlanFortalecimiento, type Zona, type ZonaAsignacion } from "@/lib/sanidad";
import { exigirPermiso } from "@/lib/usuario-actual";
import { ZonasCliente } from "./ZonasCliente";

export const metadata: Metadata = { title: "Zonas y fortalecimiento" };

export default async function ZonasPage() {
  const { token, permisos } = await exigirPermiso(PERMISOS.SANIDAD_LEER);
  const [zonas, asignacion, planes, medicamentos, productos] = await Promise.all([
    apiFetch<Zona[]>("/api/v1/sanidad/zonas", { token }),
    apiFetch<ZonaAsignacion[]>("/api/v1/sanidad/zonas/asignacion", { token }),
    apiFetch<PlanFortalecimiento[]>("/api/v1/sanidad/fortalecimiento", { token }),
    apiFetch<Medicamento[]>("/api/v1/sanidad/medicamentos", { token }),
    apiFetch<FichaResumen[]>("/api/v1/sanidad/fichas", { token }),
  ]);
  return (
    <ZonasCliente
      zonas={zonas}
      asignacion={asignacion}
      planes={planes}
      medicamentos={medicamentos
        .filter((m) => TIPOS_FORTALECIMIENTO.includes(m.tipoProducto))
        .map((m) => ({ id: m.id, nombre: m.nombre, detalle: m.sinDosis ? "Dosis pendiente del veterinario" : m.codigo, activo: m.activo }))}
      productos={productos.map((p) => ({ id: p.productoId, nombre: `${p.productoCodigo} · ${p.nombreCientifico}`, detalle: p.grupoNombre }))}
      gestionar={permisos.includes(PERMISOS.SANIDAD_GESTIONAR)}
    />
  );
}
