import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ formato: string }> };

/** Planificador semanal de sanidad en PDF o Excel (`?semana=yyyy-mm-dd&responsableId=`), en streaming. */
export async function GET(request: NextRequest, { params }: Contexto) {
  const { formato } = await params;
  if (formato !== "pdf" && formato !== "excel") return new NextResponse(null, { status: 404 });
  const consulta = new URLSearchParams();
  const semana = request.nextUrl.searchParams.get("semana");
  if (semana && /^\d{4}-\d{2}-\d{2}$/.test(semana)) consulta.set("semana", semana);
  const responsable = request.nextUrl.searchParams.get("responsableId");
  if (responsable && /^[0-9a-f-]{36}$/i.test(responsable)) consulta.set("responsableId", responsable);

  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });
  const response = await fetch(`${API_URL}/api/v1/sanidad/planificador/${formato}?${consulta}`, {
    headers: { Authorization: `Bearer ${session.token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) return new NextResponse(null, { status: response.status === 200 ? 502 : response.status });
  const disposicion = response.headers.get("content-disposition") ?? `attachment; filename="planificador"`;
  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": response.headers.get("content-type") ?? "application/octet-stream",
      "Content-Disposition": formato === "pdf" ? disposicion.replace(/^attachment/, "inline") : disposicion,
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
