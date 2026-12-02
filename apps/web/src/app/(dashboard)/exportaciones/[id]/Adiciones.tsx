"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { Plus } from "lucide-react";
import { BotonIcono, Campo, RejillaCampos, CampoAncho } from "@/components/campos";
import { DialogoConfirmacion } from "@/components/DialogoConfirmacion";
import { preinvoiceAprobada, usd, type AdicionEmbarque, type EmbarqueDetalle } from "@/lib/exportaciones";
import type { ProductoOpcion } from "@/lib/inventario";
import { botonPrimarioClass, inputClass, textareaClass } from "@/lib/estilos";
import { fechaHora } from "@/lib/formato";
import { SelectorProducto } from "../../inventario/comun";
import { agregarAdicionAction, eliminarAdicionAction } from "../actions";
import { Aviso, numero } from "./comun";

/**
 * Adiciones después de aprobada la preinvoice: especies o peces de más que pidió el cliente. La preinvoice no cambia; cada
 * adición pasa al pedido de cliente (bodega la alista y despacha) y, por el empaque, a la factura. Exige el motivo.
 */
export function Adiciones({ d, productos, puede }: { d: EmbarqueDetalle; productos: ProductoOpcion[]; puede: boolean }) {
  const router = useRouter();
  const e = d.embarque;
  const admite = e.estado === "confirmado" || e.estado === "empacado";
  const [productoId, setProductoId] = useState("");
  const [cantidad, setCantidad] = useState("");
  const [precio, setPrecio] = useState("");
  const [motivo, setMotivo] = useState("");
  const [aviso, setAviso] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [quitar, setQuitar] = useState<AdicionEmbarque | null>(null);
  const [procesando, iniciar] = useTransition();
  if (!preinvoiceAprobada(e.estado)) return null;

  // Precio de referencia: el de la preinvoice para esa especie o, si no estaba, el de la lista del embarque.
  const referencia =
    d.lineas.find((l) => l.productoId === productoId)?.precio ?? productos.find((p) => p.id === productoId)?.precios?.USD ?? null;
  const total = d.adiciones.reduce((s, a) => s + a.cantidad * a.precio, 0);

  return (
    <section aria-labelledby="titulo-adiciones" className="flex flex-col gap-3">
      <div>
        <h2 id="titulo-adiciones" className="text-base font-semibold text-texto">
          Adiciones ({d.adiciones.length})
        </h2>
        <p className="text-sm text-texto-suave">
          Lo que el cliente pidió después de aprobar la preinvoice. La preinvoice no cambia: la adición se suma al pedido de
          cliente para que bodega la aliste y despache, y llega a la factura con el empaque.
        </p>
      </div>
      <Aviso texto={aviso} />

      {d.adiciones.length > 0 ? (
        <ul className="flex flex-col divide-y divide-borde rounded-md border border-borde text-sm">
          {d.adiciones.map((a) => (
            <li key={a.id} className="flex items-start justify-between gap-3 px-3 py-2">
              <span className="min-w-0 text-texto">
                <span className="mr-1 font-mono text-xs text-texto-suave">{a.productoCodigo}</span>
                <span className="italic">{a.nombreCientifico}</span>
                {a.talla ? <span className="ml-1 text-xs text-texto-suave">{a.talla}</span> : null}
                <span className="block text-xs text-texto-suave">
                  {a.motivo} · {a.registradaPor ?? "—"} · {fechaHora(a.creadoEn)}
                </span>
              </span>
              <span className="flex shrink-0 items-center gap-1">
                <span className="text-right tabular-nums text-texto">
                  +{a.cantidad.toLocaleString("es-CO")} × {usd(a.precio)}
                  <span className="block text-xs text-texto-suave">{usd(a.cantidad * a.precio)}</span>
                </span>
                {puede && admite ? (
                  <BotonIcono accion="eliminar" etiqueta={`Quitar la adición de ${a.productoCodigo}`} onClick={() => setQuitar(a)} />
                ) : null}
              </span>
            </li>
          ))}
          <li className="flex justify-between px-3 py-2 font-medium text-texto">
            <span>Total adiciones</span>
            <span className="tabular-nums">{usd(total)}</span>
          </li>
        </ul>
      ) : (
        <p className="text-sm text-texto-suave">Sin adiciones.</p>
      )}

      {puede && admite ? (
        <form
          className="flex flex-col gap-4 rounded-md border border-borde p-3"
          onSubmit={(ev) => {
            ev.preventDefault();
            iniciar(async () => {
              const r = await agregarAdicionAction(e.id, {
                productoId,
                cantidad: numero(cantidad) ?? 0,
                precio: numero(precio),
                motivo,
              });
              if (r.error) {
                setError(r.error);
                setAviso(null);
                return;
              }
              setError(null);
              setAviso("Adición registrada: ya está en el pedido de cliente para el picking.");
              setProductoId("");
              setCantidad("");
              setPrecio("");
              setMotivo("");
              router.refresh();
            });
          }}
        >
          <RejillaCampos>
            <CampoAncho>
              <Campo label="Especie" htmlFor="adicion-especie">
                <SelectorProducto productos={productos} valor={productoId} onChange={setProductoId} etiqueta="Especie de la adición" />
              </Campo>
            </CampoAncho>
            <Campo label="Peces" htmlFor="adicion-cantidad">
              <input
                id="adicion-cantidad"
                type="number"
                inputMode="numeric"
                min={1}
                required
                value={cantidad}
                onChange={(ev) => setCantidad(ev.target.value)}
                className={inputClass}
              />
            </Campo>
            <Campo
              label="Precio USD"
              htmlFor="adicion-precio"
              hint={referencia != null ? `Vacío = ${usd(referencia)} (${d.lineas.some((l) => l.productoId === productoId) ? "preinvoice" : "lista"}).` : "Vacío = el de la lista."}
            >
              <input
                id="adicion-precio"
                type="number"
                inputMode="decimal"
                min={0}
                step="0.0001"
                value={precio}
                onChange={(ev) => setPrecio(ev.target.value)}
                className={inputClass}
              />
            </Campo>
            <CampoAncho>
              <Campo label="Motivo" htmlFor="adicion-motivo" hint="Por qué se agrega: queda en el historial (por ejemplo: el cliente pidió 20 más por WhatsApp).">
                <textarea
                  id="adicion-motivo"
                  required
                  minLength={5}
                  maxLength={500}
                  value={motivo}
                  onChange={(ev) => setMotivo(ev.target.value)}
                  className={textareaClass}
                />
              </Campo>
            </CampoAncho>
          </RejillaCampos>
          {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
          <div className="flex justify-end">
            <button type="submit" disabled={procesando || !productoId || !cantidad || motivo.trim().length < 5} className={`${botonPrimarioClass} gap-2`}>
              <Plus className="size-4" aria-hidden /> {procesando ? "Guardando…" : "Agregar adición"}
            </button>
          </div>
        </form>
      ) : null}

      <DialogoConfirmacion
        titulo={quitar ? `Quitar la adición de ${quitar.productoCodigo}` : ""}
        mensaje="Se quita del pedido de cliente. Si bodega ya despachó esos peces, no se puede quitar."
        textoConfirmar="Quitar"
        peligro
        abierto={quitar !== null}
        procesando={procesando}
        error={error}
        onConfirmar={() =>
          quitar &&
          iniciar(async () => {
            const r = await eliminarAdicionAction(e.id, quitar.id);
            if (r.error) {
              setError(r.error);
              return;
            }
            setError(null);
            setQuitar(null);
            setAviso("Adición quitada.");
            router.refresh();
          })
        }
        onCerrar={() => {
          setQuitar(null);
          setError(null);
        }}
      />
    </section>
  );
}
