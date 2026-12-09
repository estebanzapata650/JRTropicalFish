import { Etiqueta } from "@/components/campos";
import { COLORES_ZONA, KITS } from "@/lib/sanidad";

/** Kit de la estación «Cero Cálculos»: el nombre del kit con un punto de su color (nunca el color solo). */
export function InsigniaKit({ color }: { color: string | null }) {
  const kit = color ? KITS[color] : null;
  if (!kit) return null;
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full border border-borde bg-superficie px-2 py-0.5 text-xs font-medium whitespace-nowrap text-texto">
      <span className={`size-2.5 rounded-full border border-borde ${kit.punto}`} aria-hidden />
      Kit {kit.nombre}
    </span>
  );
}

/** Zona de manejo: letra (R/A/V) en el tablero y el planificador; nombre completo donde hay espacio. */
export function InsigniaZona({ color, corta = false }: { color: string | null; corta?: boolean }) {
  const zona = color ? COLORES_ZONA[color] : null;
  if (!zona) return null;
  return corta ? (
    <span title={`Zona ${zona.nombre}`}>
      <Etiqueta texto={zona.letra} tono={zona.tono} />
      <span className="sr-only">Zona {zona.nombre}</span>
    </span>
  ) : (
    <Etiqueta texto={`Zona ${zona.nombre}`} tono={zona.tono} />
  );
}
