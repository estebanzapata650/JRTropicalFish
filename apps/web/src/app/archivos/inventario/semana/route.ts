import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

/** Semana de bodega en PDF (`?semana=yyyy-mm-dd`), en streaming. */
export async function GET(request: NextRequest) {
  const consulta = new URLSearchParams();
  const semana = request.nextUrl.searchParams.get("semana");
  if (semana && /^\d{4}-\d{2}-\d{2}$/.test(semana)) consulta.set("semana", semana);

  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });
  const response = await fetch(`${API_URL}/api/v1/inventario/semana/pdf?${consulta}`, {
    headers: { Authorization: `Bearer ${session.token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) return new NextResponse(null, { status: response.status === 200 ? 502 : response.status });
  const disposicion = response.headers.get("content-disposition") ?? `attachment; filename="semana-bodega.pdf"`;
  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": response.headers.get("content-type") ?? "application/pdf",
      "Content-Disposition": disposicion.replace(/^attachment/, "inline"),
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
