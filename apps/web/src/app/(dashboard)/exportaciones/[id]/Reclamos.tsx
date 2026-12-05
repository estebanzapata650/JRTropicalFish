"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { Plus } from "lucide-react";
import { BotonIcono, Campo, CampoAncho, EncabezadoTabla, RejillaCampos, TablaResponsive } from "@/components/campos";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { SelectorMaestro } from "@/components/SelectorMaestro";
import { cifra, usd, type EmbarqueDetalle } from "@/lib/exportaciones";
import { botonSecundarioClass, inputClass } from "@/lib/estilos";
import { agregarReclamoAction, eliminarReclamoAction } from "../actions";
import { Aviso, numero } from "./comun";

const clave = (productoId: string, precio: number) => `${productoId}|${precio}`;

/**
 * Ajustes de precio por reclamo: el cliente recibió los peces pero no eran lo esperado (talla, calidad, color…) y se acordó
 * un precio menor. Se elige la especie con el precio con que se facturó, a cuántos peces aplica, el precio acordado y el
 * motivo. Va a la nota crédito: peces × (facturado − acordado). La factura no cambia.
 */
export function Reclamos({ d, puede }: { d: EmbarqueDetalle; puede: boolean }) {
  const router = useRouter();
  const reclamos = d.reclamos ?? [];
  const [especie, setEspecie] = useState("");
  const [peces, setPeces] = useState("");
  const [precioNuevo, setPrecioNuevo] = useState("");
  const [motivo, setMotivo] = useState("");
  const [nota, setNota] = useState("");
  const [mensaje, setMensaje] = useState<{ texto: string; error: boolean } | null>(null);
  const [guardando, iniciar] = useTransition();

  // Especie × precio de la factura con lo que queda sin DOA ni otro reclamo.
  const grupos = new Map<string, { productoId: string; codigo: string; cientifico: string; precio: number; libres: number }>();
  for (const f of d.empaque) {
    const k = clave(f.productoId, f.precio);
    const g = grupos.get(k) ?? { productoId: f.productoId, codigo: f.productoCodigo, cientifico: f.nombreCientifico, precio: f.precio, libres: 0 };
    g.libres += f.cantidad - (f.doa + f.doaAdicional + f.doaFinal);
    grupos.set(k, g);
  }
  for (const r of reclamos) {
    const g = grupos.get(clave(r.productoId, r.precioFacturado));
    if (g) g.libres -= r.peces;
  }
  const elegido = grupos.get(especie);
  const credito = elegido && numero(peces) && numero(precioNuevo) !== null ? Math.max(0, (numero(peces) ?? 0) * (elegido.precio - (numero(precioNuevo) ?? 0))) : null;

  const agregar = () =>
    iniciar(async () => {
      if (!elegido) {
        setMensaje({ texto: "Elige la especie y el precio de la factura.", error: true });
        return;
      }
      const r = await agregarReclamoAction(d.embarque.id, {
        productoId: elegido.productoId,
        motivoId: motivo,
        peces: numero(peces) ?? 0,
        precioFacturado: elegido.precio,
        precioNuevo: numero(precioNuevo) ?? -1,
        nota: nota.trim() || null,
      });
      if (r.error) {
        setMensaje({ texto: r.error, error: true });
        return;
      }
      setEspecie("");
      setPeces("");
      setPrecioNuevo("");
      setNota("");
      setMensaje({ texto: "Reclamo registrado: la nota crédito, el balance y la torre de vuelos se actualizaron.", error: false });
      router.refresh();
    });

  const quitar = (id: string) =>
    iniciar(async () => {
      const r = await eliminarReclamoAction(d.embarque.id, id);
      setMensaje(r.error ? { texto: r.error, error: true } : { texto: "Reclamo quitado.", error: false });
      if (!r.error) router.refresh();
    });

  return (
    <section aria-labelledby="titulo-reclamos" className="flex flex-col gap-4">
      <div className="flex flex-col gap-1">
        <h2 id="titulo-reclamos" className="text-base font-semibold text-texto">
          Ajustes por reclamo
        </h2>
        <p className="text-sm text-texto-suave">
          Cuando el cliente acepta los peces pero no eran lo esperado (talla, calidad, color…) y se acuerda un precio menor. Se acredita la
          diferencia en la nota crédito; la factura no cambia.
        </p>
      </div>

      {reclamos.length > 0 ? (
        <TablaResponsive compactaEnMovil>
          <EncabezadoTabla>
            <tr className="text-texto-suave">
              <th className="px-3 py-2 font-medium">Especie</th>
              <th className="hidden px-3 py-2 font-medium md:table-cell">Motivo</th>
              <th className="px-3 py-2 text-right font-medium">Peces</th>
              <th className="hidden px-3 py-2 text-right font-medium sm:table-cell">Precio</th>
              <th className="px-3 py-2 text-right font-medium">Crédito</th>
              {puede ? <th className="w-12 px-3 py-2"><span className="sr-only">Acciones</span></th> : null}
            </tr>
          </EncabezadoTabla>
          <tbody>
            {reclamos.map((r) => (
              <tr key={r.id} className="border-b border-borde last:border-0">
                <td className="px-3 py-2 text-sm text-texto">
                  <span className="mr-1 font-mono text-xs text-texto-suave">{r.productoCodigo}</span>
                  <span className="italic">{r.nombreCientifico}</span>
                  <span className="block text-xs text-texto-suave md:hidden">{r.motivo}</span>
                  {r.nota ? <span className="block text-xs text-texto-suave">{r.nota}</span> : null}
                  <span className="block text-xs text-texto-suave sm:hidden">
                    {usd(r.precioFacturado)} → {usd(r.precioNuevo)}
                  </span>
                </td>
                <td className="hidden px-3 py-2 text-sm text-texto md:table-cell">{r.motivo}</td>
                <td className="px-3 py-2 text-right tabular-nums text-texto">{r.peces.toLocaleString("es-CO")}</td>
                <td className="hidden whitespace-nowrap px-3 py-2 text-right tabular-nums text-texto sm:table-cell">
                  {usd(r.precioFacturado)} → {usd(r.precioNuevo)}
                </td>
                <td className="px-3 py-2 text-right font-medium tabular-nums text-texto">{usd(r.credito)}</td>
                {puede ? (
                  <td className="px-3 py-2 text-right">
                    <BotonIcono accion="eliminar" etiqueta={`Quitar reclamo de ${r.productoCodigo}`} disabled={guardando} onClick={() => quitar(r.id)} />
                  </td>
                ) : null}
              </tr>
            ))}
          </tbody>
        </TablaResponsive>
      ) : !puede ? (
        <p className="text-sm text-texto-suave">Sin reclamos.</p>
      ) : null}

      {puede ? (
        <div className="flex flex-col gap-4 rounded-md border border-borde p-4">
          <RejillaCampos>
            <CampoAncho>
              <Campo label="Especie y precio facturado" htmlFor="reclamo-especie">
                <SelectorBuscable
                  id="reclamo-especie"
                  opciones={[...grupos.entries()].map(([k, g]) => ({
                    id: k,
                    nombre: `${g.codigo} · ${g.cientifico} · ${usd(g.precio)}`,
                    detalle: `${g.libres.toLocaleString("es-CO")} peces sin DOA ni reclamo`,
                  }))}
                  valor={especie}
                  onChange={setEspecie}
                  placeholder="Escribe para buscar…"
                />
              </Campo>
            </CampoAncho>
            <Campo label="Peces" htmlFor="reclamo-peces" hint={elegido ? `Hasta ${Math.max(0, elegido.libres).toLocaleString("es-CO")}` : undefined}>
              <input id="reclamo-peces" type="number" inputMode="numeric" min={1} value={peces} onChange={(e) => setPeces(e.target.value)} className={inputClass} />
            </Campo>
            <Campo label="Precio acordado por pez (USD)" htmlFor="reclamo-precio" hint={elegido ? `Facturado: ${usd(elegido.precio)}` : undefined}>
              <input id="reclamo-precio" type="number" inputMode="decimal" min={0} step="0.0001" value={precioNuevo} onChange={(e) => setPrecioNuevo(e.target.value)} className={inputClass} />
            </Campo>
            <Campo label="Motivo" htmlFor="reclamo-motivo">
              <SelectorMaestro id="reclamo-motivo" clave="motivos-reclamo" guardar="id" valor={motivo} onChange={setMotivo} />
            </Campo>
            <CampoAncho>
              <Campo label="Nota (opcional)" htmlFor="reclamo-nota" hint="Sale en la nota crédito junto al motivo.">
                <input id="reclamo-nota" maxLength={300} value={nota} onChange={(e) => setNota(e.target.value)} className={inputClass} />
              </Campo>
            </CampoAncho>
          </RejillaCampos>
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
            <p className="text-sm text-texto">
              {credito !== null ? (
                <>
                  Crédito: <strong>{usd(credito)}</strong>{" "}
                  <span className="text-texto-suave">
                    ({cifra(numero(peces) ?? 0, 0)} × {usd(elegido!.precio - (numero(precioNuevo) ?? 0))})
                  </span>
                </>
              ) : (
                <span className="text-texto-suave">El crédito es peces × (precio facturado − precio acordado).</span>
              )}
            </p>
            <button type="button" disabled={guardando} onClick={agregar} className={`${botonSecundarioClass} w-full gap-2 sm:w-auto`}>
              <Plus className="size-4" aria-hidden /> {guardando ? "Guardando…" : "Agregar reclamo"}
            </button>
          </div>
        </div>
      ) : null}
      {mensaje ? <Aviso texto={mensaje.texto} error={mensaje.error} /> : null}
    </section>
  );
}
