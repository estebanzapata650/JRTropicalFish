"use client";

import { useState } from "react";
import { Campo } from "@/components/campos";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { sugerenciasAunap, type EspecieAunap } from "@/lib/exportaciones";
import { botonPrimarioClass } from "@/lib/estilos";

export type ProductoParaEnlazar = {
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun?: string | null;
  especieAunapId?: string | null;
};

/**
 * Código AUNAP de un producto del catálogo (queda en el producto y en su historial, no solo en un embarque). Sugiere la
 * misma especie o, si aún no está descrita (número L), la entrada genérica de su género («Panaque sp.»); la persona confirma.
 */
export function FormEnlaceAunap({
  producto,
  especies,
  pendiente,
  error,
  onGuardar,
}: {
  producto: ProductoParaEnlazar;
  especies: EspecieAunap[];
  pendiente: boolean;
  error?: string | null;
  onGuardar: (especieId: string | null) => void;
}) {
  const [especieId, setEspecieId] = useState(producto.especieAunapId ?? "");
  const sugeridas = sugerenciasAunap(producto.nombreCientifico, especies);
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        onGuardar(especieId || null);
      }}
    >
      <p className="text-sm text-texto">
        <span className="font-medium">{producto.productoCodigo}</span>{" "}
        <span className="italic">{producto.nombreCientifico}</span>
        {producto.nombreComun ? <span className="text-texto-suave"> · {producto.nombreComun}</span> : null}
      </p>
      {sugeridas.length > 0 ? (
        <fieldset className="flex flex-col gap-1.5">
          <legend className="text-sm font-medium text-texto">Sugeridas</legend>
          <div className="flex flex-wrap gap-2">
            {sugeridas.map((s) => (
              <button
                key={s.id}
                type="button"
                aria-pressed={especieId === s.id}
                onClick={() => setEspecieId(s.id)}
                className={`min-h-11 rounded-md border px-3 py-1.5 text-left text-sm ${
                  especieId === s.id ? "border-acento bg-acento/10 text-texto" : "border-borde text-texto hover:bg-acento-suave"
                }`}
              >
                <span className="font-mono text-xs text-texto-suave">{s.codigo}</span> <span className="italic">{s.nombreCientifico}</span>
              </button>
            ))}
          </div>
          <p className="text-xs text-texto-suave">
            «sp.» es la entrada genérica del género: sirve para una especie aún sin describir (número L), no para otra especie ya
            descrita. Si hay «sp. 1, sp. 2…», confirma con la AUNAP cuál corresponde.
          </p>
        </fieldset>
      ) : null}
      <Campo
        label="Especie de la resolución"
        htmlFor="especie-aunap"
        hint="Solo la misma especie, su sinónimo taxonómico o la entrada genérica de su género. Vacío = sin código (no exportable)."
      >
        <SelectorBuscable
          id="especie-aunap"
          opciones={especies.map((e) => ({ id: e.id, nombre: e.nombreCientifico, detalle: `${e.codigo} · ${e.nombreComun ?? ""}` }))}
          valor={especieId}
          onChange={setEspecieId}
          placeholder="Nombre científico, común o código…"
        />
      </Campo>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
        {pendiente ? "Guardando…" : "Guardar"}
      </button>
    </form>
  );
}
