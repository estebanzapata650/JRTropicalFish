import type { Metadata } from "next";
import { apiFetch } from "@/lib/api";
import type { SemanaBodega } from "@/lib/inventario";
import { PERMISOS } from "@/lib/permisos";
import { exigirPermiso } from "@/lib/usuario-actual";
import { SemanaBodegaCliente } from "./SemanaBodegaCliente";

export const metadata: Metadata = { title: "Semana de bodega" };

/** El tablero de bodega: despachos, llegadas y pendientes numerados, y lunes a domingo con la rutina. */
export default async function SemanaBodegaPage({ searchParams }: { searchParams: Promise<{ semana?: string }> }) {
  const { token, permisos } = await exigirPermiso(PERMISOS.INVENTARIO_LEER);
  const { semana } = await searchParams;
  const consulta = semana && /^\d{4}-\d{2}-\d{2}$/.test(semana) ? `?semana=${semana}` : "";
  const datos = await apiFetch<SemanaBodega>(`/api/v1/inventario/semana${consulta}`, { token });
  return <SemanaBodegaCliente semana={datos} puedeEditar={permisos.includes(PERMISOS.INVENTARIO_OPERAR)} />;
}
