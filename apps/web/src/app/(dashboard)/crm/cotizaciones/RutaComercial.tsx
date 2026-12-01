import Link from "next/link";
import { Check } from "lucide-react";
import { ESTADOS_PEDIDO_CLIENTE } from "@/lib/inventario";
import { ESTADOS_EMBARQUE } from "@/lib/exportaciones";

export type RutaDatos = {
  clienteId: string;
  tipoVenta: string;
  etapa: string;
  estado: string;
  lineas: number;
  ventaCodigo: string | null;
  pedido: { id: string; codigo: string; estado: string } | null;
  embarque: { id: string; codigo: string; estado: string } | null;
};

type Paso = { titulo: string; detalle: string; estado: "hecho" | "actual" | "pendiente"; enlace?: { href: string; texto: string } };

/** Los pasos de la ruta comercial, de la disponibilidad al embarque, con lo que ya se hizo y lo que sigue. */
export function pasosRuta(r: RutaDatos): Paso[] {
  const aprobada = r.estado === "aprobada";
  const enviada = aprobada || r.estado === "enviada";
  const exportacion = r.tipoVenta === "exportacion";
  const pasos: Paso[] = [
    {
      titulo: "Disponibilidad",
      detalle: "Listado de lo que hay (opcional), en PDF, Excel o por correo.",
      estado: r.etapa !== "prospeccion" || r.lineas > 0 ? "hecho" : "actual",
      enlace: { href: `/crm/disponibilidad?clienteId=${r.clienteId}`, texto: "Abrir Disponibilidad" },
    },
    {
      titulo: "Armar la cotización",
      detalle: r.lineas > 0 ? `${r.lineas} especies con precio.` : "Agregue las especies, cantidades y precios, y pulse «Guardar».",
      estado: r.lineas > 0 ? "hecho" : "actual",
    },
    {
      titulo: "Enviar al cliente",
      detalle: enviada ? "Enviada. La oportunidad está en Pre-invoice." : "Pulse «Enviar»: por correo con el PDF o solo marcarla (WhatsApp).",
      estado: enviada ? "hecho" : r.lineas > 0 ? "actual" : "pendiente",
    },
    {
      titulo: "Aprobada por el cliente",
      detalle: aprobada
        ? `Se creó la venta ${r.ventaCodigo ?? ""}.`
        : r.estado === "rechazada"
          ? "El cliente la rechazó: haga una «Nueva versión» o márquela perdida en el Pipeline."
          : "Cuando el cliente confirme, pulse «Aprobada por el cliente»: crea la venta, el pedido y el embarque.",
      estado: aprobada ? "hecho" : enviada ? "actual" : "pendiente",
    },
    {
      titulo: "Pedido: picking y despacho",
      detalle: r.pedido
        ? `${r.pedido.codigo} · ${ESTADOS_PEDIDO_CLIENTE[r.pedido.estado] ?? r.pedido.estado}. Reservar acuarios, alistar y despachar.`
        : "Se crea al aprobar la cotización.",
      estado: r.pedido?.estado === "despachado" ? "hecho" : aprobada ? "actual" : "pendiente",
      enlace: r.pedido ? { href: `/crm/pedidos?id=${r.pedido.id}`, texto: `Abrir ${r.pedido.codigo}` } : undefined,
    },
  ];
  if (exportacion)
    pasos.push({
      titulo: "Embarque y trámites",
      detalle: r.embarque
        ? `${r.embarque.codigo} · ${ESTADOS_EMBARQUE[r.embarque.estado] ?? r.embarque.estado}. Proforma, VUCE, DEX y factura DIAN, CITES (rayas), empaque y factura.`
        : "Se crea al aprobar la cotización.",
      estado: r.embarque && ["facturado", "cerrado"].includes(r.embarque.estado) ? "hecho" : aprobada ? "actual" : "pendiente",
      enlace: r.embarque ? { href: `/exportaciones/${r.embarque.id}`, texto: `Abrir ${r.embarque.codigo}` } : undefined,
    });
  // Solo un paso «actual»: el primero que falta.
  let visto = false;
  return pasos.map((p) => {
    if (p.estado !== "actual") return p;
    if (visto) return { ...p, estado: "pendiente" };
    visto = true;
    return p;
  });
}

/** Ruta comercial con el paso actual resaltado: en móvil una lista vertical, en escritorio una fila. */
export function RutaComercial({ datos }: { datos: RutaDatos }) {
  const pasos = pasosRuta(datos);
  const actual = pasos.find((p) => p.estado === "actual");
  return (
    <section aria-label="Ruta comercial" className="flex flex-col gap-3 rounded-md border border-borde bg-superficie-alterna p-3 sm:p-4">
      <div className="flex flex-col gap-1">
        <h2 className="text-sm font-semibold text-texto">Ruta comercial</h2>
        <p className="text-sm text-texto">
          {actual ? (
            <>
              <span className="font-medium">Sigue: {actual.titulo}.</span> {actual.detalle}
            </>
          ) : (
            "Ruta completa."
          )}
        </p>
      </div>
      <ol className="grid grid-cols-1 gap-2 lg:grid-flow-col lg:auto-cols-fr">
        {pasos.map((p, i) => (
          <li
            key={p.titulo}
            aria-current={p.estado === "actual" ? "step" : undefined}
            className={`flex gap-2 rounded-md border p-2 ${p.estado === "actual" ? "border-acento bg-acento-suave" : "border-borde bg-superficie"}`}
          >
            <span
              className={`flex size-6 shrink-0 items-center justify-center rounded-full text-xs font-semibold ${
                p.estado === "hecho" ? "bg-exito-fondo text-exito-texto" : p.estado === "actual" ? "bg-acento text-acento-texto" : "border border-borde text-texto-suave"
              }`}
              aria-hidden
            >
              {p.estado === "hecho" ? <Check className="size-3.5" /> : i + 1}
            </span>
            <span className="flex min-w-0 flex-col gap-0.5">
              <span className={`text-sm font-medium ${p.estado === "pendiente" ? "text-texto-suave" : "text-texto"}`}>
                {p.titulo}
                <span className="sr-only">{p.estado === "hecho" ? " (hecho)" : p.estado === "actual" ? " (paso actual)" : " (pendiente)"}</span>
              </span>
              {p.enlace ? (
                <Link href={p.enlace.href} className="w-fit text-xs text-acento hover:underline">
                  {p.enlace.texto}
                </Link>
              ) : null}
            </span>
          </li>
        ))}
      </ol>
    </section>
  );
}
