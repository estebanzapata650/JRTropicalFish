import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ id: string }> };

/** PDF de la cotización. Se abre en el navegador; con `?descargar=1` se descarga. Streaming del cuerpo de la API (el proxy `api/[...path]` lee texto y lo corrompería). */
export async function GET(request: NextRequest, { params }: Contexto) {
  const { id } = await params;
  if (!/^[0-9a-f-]{36}$/i.test(id)) return new NextResponse(null, { status: 404 });
  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });
  const response = await fetch(`${API_URL}/api/v1/crm/cotizaciones/${id}/pdf`, { headers: { Authorization: `Bearer ${session.token}` }, cache: "no-store" });
  if (!response.ok || !response.body) return new NextResponse(null, { status: response.status === 200 ? 502 : response.status });
  const disposicion = response.headers.get("content-disposition") ?? `attachment; filename="cotizacion.pdf"`;
  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": response.headers.get("content-type") ?? "application/pdf",
      "Content-Disposition": request.nextUrl.searchParams.has("descargar") ? disposicion : disposicion.replace(/^attachment/, "inline"),
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
