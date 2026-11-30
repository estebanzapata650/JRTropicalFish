import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ formato: string }> };
const uuid = /^[0-9a-f-]{36}$/i;

/** Listado de disponibilidad en PDF o Excel (`?clienteId=&listaId=`). Streaming del cuerpo de la API (el proxy `api/[...path]` lee texto y lo corrompería). */
export async function GET(request: NextRequest, { params }: Contexto) {
  const { formato } = await params;
  if (formato !== "pdf" && formato !== "excel") return new NextResponse(null, { status: 404 });
  const consulta = new URLSearchParams();
  for (const k of ["clienteId", "listaId"]) {
    const v = request.nextUrl.searchParams.get(k);
    if (v && uuid.test(v)) consulta.set(k, v);
  }
  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });
  const response = await fetch(`${API_URL}/api/v1/crm/disponibilidad/${formato}?${consulta}`, { headers: { Authorization: `Bearer ${session.token}` }, cache: "no-store" });
  if (!response.ok || !response.body) return new NextResponse(null, { status: response.status === 200 ? 502 : response.status });
  const disposicion = response.headers.get("content-disposition") ?? `attachment; filename="disponibilidad"`;
  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": response.headers.get("content-type") ?? "application/octet-stream",
      "Content-Disposition": request.nextUrl.searchParams.has("descargar") ? disposicion : disposicion.replace(/^attachment/, "inline"),
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
