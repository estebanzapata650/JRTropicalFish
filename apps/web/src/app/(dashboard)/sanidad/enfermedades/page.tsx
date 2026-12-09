import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import { PERMISOS } from "@/lib/permisos";
import type { Enfermedad, Medicamento } from "@/lib/sanidad";
import { exigirPermiso } from "@/lib/usuario-actual";
import { EnfermedadesCliente } from "./EnfermedadesCliente";

export const metadata: Metadata = { title: "Enfermedades" };

export default async function EnfermedadesPage() {
  const { token, permisos } = await exigirPermiso(PERMISOS.SANIDAD_LEER);
  const [enfermedades, medicamentos] = await Promise.all([
    apiFetch<Enfermedad[]>("/api/v1/sanidad/enfermedades", { token }),
    apiFetch<Medicamento[]>("/api/v1/sanidad/medicamentos", { token }),
  ]);
  return (
    <EnfermedadesCliente
      enfermedades={enfermedades}
      medicamentos={medicamentos.map((m) => ({ id: m.id, nombre: m.nombre, detalle: m.codigo }))}
      gestionar={permisos.includes(PERMISOS.SANIDAD_GESTIONAR)}
    />
  );
}
