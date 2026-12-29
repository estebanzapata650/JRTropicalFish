import { NextRequest, NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ id: string; tipo: string }> };

const TIPOS = new Set(["preinvoice", "flete", "orden_cargue", "empaque", "factura", "nota_credito", "balance", "solicitud_aunap", "packing_aduana", "factura_aduana", "trazabilidad"]);

/**
 * PDF de un documento del embarque. Streaming del cuerpo de la API (no por el proxy `api/[...path]`, que lee
 * texto y corrompería el PDF). Por defecto se abre en el navegador; con `?descargar=1` se descarga con el
 * nombre que pone la API ("Invoice 12187 Kamihata….pdf"). Con `?formato=excel` sale el mismo documento en Excel
 * (formato de la proforma), siempre como descarga.
 */
export async function GET(request: NextRequest, { params }: Contexto) {
  const { id, tipo } = await params;
  if (!TIPOS.has(tipo)) return new NextResponse(null, { status: 404 });
  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });

  const excel = request.nextUrl.searchParams.get("formato") === "excel";
  const response = await fetch(`${API_URL}/api/v1/exportaciones/embarques/${encodeURIComponent(id)}/documentos/${tipo}${excel ? "/excel" : ""}`, {
    headers: { Authorization: `Bearer ${session.token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) {
    const error = response.ok ? "No se pudo generar el documento." : (((await response.json().catch(() => ({}))) as { error?: string }).error ?? "No se pudo generar el documento.");
    return NextResponse.json({ error }, { status: response.ok ? 502 : response.status });
  }

  if (excel) {
    return new NextResponse(response.body, {
      status: 200,
      headers: {
        "Content-Type": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "Content-Disposition": response.headers.get("content-disposition") ?? `attachment; filename="${tipo}.xlsx"`,
        "Cache-Control": "private, no-store",
        "X-Content-Type-Options": "nosniff",
      },
    });
  }

  const disposicion = response.headers.get("content-disposition") ?? `attachment; filename="${tipo}.pdf"`;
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
