"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { ApiError, apiFetch } from "@/lib/api";
import { getSession } from "@/lib/session";
import type { EstadoFormulario } from "@/lib/types";

/** Server Actions de los pendientes de la semana de bodega. La API valida. */
async function ejecutar(ruta: string, metodo: "POST" | "PUT" | "DELETE", body: unknown, porDefecto: string): Promise<EstadoFormulario> {
  const session = await getSession();
  if (!session) redirect("/login");
  try {
    await apiFetch(ruta, { method: metodo, token: session.token, body });
  } catch (err) {
    if (err instanceof ApiError && err.status === 401) redirect("/login");
    return { error: err instanceof ApiError ? err.message : porDefecto };
  }
  revalidatePath("/inventario/semana");
  return { ok: true };
}

export type DatosPendiente = { titulo: string; fecha: string | null; responsableId: string | null; nota: string | null };

export async function guardarPendienteAction(id: string | null, datos: DatosPendiente) {
  return id
    ? ejecutar(`/api/v1/inventario/semana/pendientes/${id}`, "PUT", datos, "No se pudo guardar el pendiente.")
    : ejecutar("/api/v1/inventario/semana/pendientes", "POST", datos, "No se pudo crear el pendiente.");
}

export async function marcarPendienteAction(id: string, hecha: boolean) {
  return ejecutar(`/api/v1/inventario/semana/pendientes/${id}/hecha`, "PUT", { hecha }, "No se pudo marcar el pendiente.");
}

export async function eliminarPendienteAction(id: string) {
  return ejecutar(`/api/v1/inventario/semana/pendientes/${id}`, "DELETE", undefined, "No se pudo eliminar el pendiente.");
}

/** `visita` en ISO (UTC); null quita la visita. */
export async function programarIcaAction(embarqueId: string, visita: string | null) {
  return ejecutar(`/api/v1/inventario/semana/despachos/${embarqueId}/ica`, "PUT", { visita }, "No se pudo programar la visita del ICA.");
}
