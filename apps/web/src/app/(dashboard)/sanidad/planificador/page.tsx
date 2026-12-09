import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import { PERMISOS } from "@/lib/permisos";
import type { PlanSemanal } from "@/lib/sanidad";
import { exigirPermiso } from "@/lib/usuario-actual";
import { PlanificadorCliente } from "./PlanificadorCliente";

export const metadata: Metadata = { title: "Planificador semanal" };

/** Acuarios × lunes a domingo: alimentación, ayunos (llegada, tratamiento, 48 h antes del vuelo), medicación y cambios de agua. */
export default async function PlanificadorPage({ searchParams }: { searchParams: Promise<{ semana?: string }> }) {
  const { token } = await exigirPermiso(PERMISOS.SANIDAD_LEER);
  const { semana } = await searchParams;
  const consulta = semana && /^\d{4}-\d{2}-\d{2}$/.test(semana) ? `?semana=${semana}` : "";
  const plan = await apiFetch<PlanSemanal>(`/api/v1/sanidad/planificador${consulta}`, { token });
  return <PlanificadorCliente plan={plan} />;
}
