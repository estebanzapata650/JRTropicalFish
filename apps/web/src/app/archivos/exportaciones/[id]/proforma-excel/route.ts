import { NextResponse } from "next/server";
import { API_URL } from "@/lib/api";
import { getSession } from "@/lib/session";

type Contexto = { params: Promise<{ id: string }> };

/** Proforma en Excel (VUCE). Streaming del cuerpo de la API (el proxy `api/[...path]` lee texto y lo corrompería). */
export async function GET(_request: Request, { params }: Contexto) {
  const { id } = await params;
  if (!/^[0-9a-f-]{36}$/i.test(id)) return new NextResponse(null, { status: 404 });
  const session = await getSession();
  if (!session) return new NextResponse(null, { status: 401 });

  const response = await fetch(`${API_URL}/api/v1/exportaciones/embarques/${id}/aunap/proforma/excel`, {
    headers: { Authorization: `Bearer ${session.token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) {
    const error = response.ok ? "No se pudo generar el Excel." : (((await response.json().catch(() => ({}))) as { error?: string }).error ?? "No se pudo generar el Excel.");
    return NextResponse.json({ error }, { status: response.ok ? 502 : response.status });
  }

  return new NextResponse(response.body, {
    status: 200,
    headers: {
      "Content-Type": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
      "Content-Disposition": response.headers.get("content-disposition") ?? `attachment; filename="Proforma.xlsx"`,
      "Cache-Control": "private, no-store",
      "X-Content-Type-Options": "nosniff",
    },
  });
}
