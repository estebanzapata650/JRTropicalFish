import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ id: string }> };

/**
 * Certificado de trazabilidad (PDF) de un pedido de cliente: sirve para la venta nacional (en exportación también sale
 * con los documentos del embarque). Streaming del cuerpo de la API, no por el proxy `api/[...path]` (lee texto). Se abre
 * en el navegador; con `?descargar=1` se descarga con el nombre que pone la API.
 */
export async function GET(request: NextRequest, { params }: Contexto) {
  const { id } = await params;
  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });

  const response = await fetch(`${API_URL}/api/v1/pedidos/${encodeURIComponent(id)}/trazabilidad`, {
    headers: { Authorization: `Bearer ${session.token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) {
    const error = response.ok
      ? "No se pudo generar el certificado."
      : (((await response.json().catch(() => ({}))) as { error?: string }).error ?? "No se pudo generar el certificado.");
    return NextResponse.json({ error }, { status: response.ok ? 502 : response.status });
  }

  const disposicion = response.headers.get("content-disposition") ?? 'attachment; filename="trazabilidad.pdf"';
  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": "application/pdf",
      "Content-Disposition": request.nextUrl.searchParams.has("descargar") ? disposicion : disposicion.replace(/^attachment/, "inline"),
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
