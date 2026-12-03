"use client";

import { useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import { ArrowDown, ArrowUp } from "lucide-react";
import { EncabezadoTabla, TablaResponsive } from "@/components/campos";
import type { EmbarqueDetalle, FilaCargue } from "@/lib/exportaciones";
import { botonPrimarioClass, inputClass } from "@/lib/estilos";
import { fechaHora } from "@/lib/formato";
import { guardarOrdenCargueAction } from "../actions";
import { Aviso, BotonesDocumento, CampoFila } from "./comun";

type Fila = {
  productoId: string;
  productoCodigo: string;
  especie: string;
  cantidad: number;
  cantidadAdicion: number;
  caja: string;
  cajas: string;
  empaque: string;
  cantidadBolsa: string;
  acuarios: string;
  nota: string;
};

const aFila = (f: FilaCargue): Fila => ({
  productoId: f.productoId,
  productoCodigo: f.productoCodigo,
  especie: f.especie,
  cantidad: f.cantidad,
  cantidadAdicion: f.cantidadAdicion,
  caja: f.caja ?? "",
  cajas: f.cajas === null ? "" : String(f.cajas),
  empaque: f.empaque ?? "",
  cantidadBolsa: f.cantidadBolsa ?? "",
  acuarios: f.acuarios ?? "",
  nota: f.nota ?? "",
});

const texto = (v: string) => (v.trim() === "" ? null : v.trim());
const entero = (n: number) => n.toLocaleString("es-CO");

/**
 * Paso 4: la orden de cargue la arma bodega a mano. Sale del pedido (preinvoice + adiciones); por cada especie se escribe
 * la caja, cuántas cajas ocupa, el empaque, la cantidad por bolsa, de qué acuarios se saca y notas, en el orden en que se
 * carga. No cambia precios ni cantidades; se puede ajustar con la preinvoice aprobada hasta facturar.
 */
export function PasoOrdenCargue({ d, puede }: { d: EmbarqueDetalle; puede: boolean }) {
  const orden = d.cargue;
  if (!orden || orden.filas.length === 0) {
    return <p className="text-sm text-texto-suave">El pedido no tiene especies. Agrégalas en el paso 1.</p>;
  }

  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-texto-suave">
        La arma bodega con el pedido y sus adiciones: en qué caja va cada especie, cuántas cajas ocupa, el empaque, la cantidad
        por bolsa y de qué acuarios sale. Precios y cantidades no cambian aquí.
        {orden.actualizadoPor ? ` Última modificación: ${orden.actualizadoPor}, ${fechaHora(orden.actualizadoEn)}.` : ""}
      </p>
      {puede ? <Editor key={`${orden.actualizadoEn ?? "nueva"}`} d={d} /> : <SoloLectura filas={orden.filas} />}
      <BotonesDocumento embarqueId={d.embarque.id} tipo="orden_cargue" correoCliente={null} puedeEnviar={false} />
    </div>
  );
}

function Editor({ d }: { d: EmbarqueDetalle }) {
  const router = useRouter();
  const [filas, setFilas] = useState<Fila[]>(() => (d.cargue?.filas ?? []).map(aFila));
  const [mensaje, setMensaje] = useState<{ texto: string; error: boolean } | null>(null);
  const [guardando, iniciar] = useTransition();
  const cambiar = (i: number, cambio: Partial<Fila>) => setFilas((fs) => fs.map((f, j) => (j === i ? { ...f, ...cambio } : f)));
  const mover = (i: number, delta: number) =>
    setFilas((fs) => {
      const j = i + delta;
      if (j < 0 || j >= fs.length) return fs;
      const copia = [...fs];
      [copia[i], copia[j]] = [copia[j], copia[i]];
      return copia;
    });
  const totalCajas = filas.reduce((s, f) => s + (Number(f.cajas.replace(",", ".")) || 0), 0);

  const guardar = () =>
    iniciar(async () => {
      const r = await guardarOrdenCargueAction(
        d.embarque.id,
        filas.map((f) => ({
          productoId: f.productoId,
          caja: texto(f.caja),
          cajas: f.cajas.trim() === "" ? null : Number(f.cajas.replace(",", ".")),
          empaque: texto(f.empaque),
          cantidadBolsa: texto(f.cantidadBolsa),
          acuarios: texto(f.acuarios),
          nota: texto(f.nota),
        })),
      );
      setMensaje(r.error ? { texto: r.error, error: true } : { texto: "Orden de cargue guardada.", error: false });
      if (!r.error) router.refresh();
    });

  return (
    <div className="flex flex-col gap-3">
      <ol className="flex flex-col gap-3">
        {filas.map((f, i) => (
          <li
            key={f.productoId}
            className="grid grid-cols-2 gap-2 rounded-md border border-borde p-3 lg:grid-cols-[minmax(12rem,2fr)_5rem_4.5rem_6rem_7rem_1.5fr_1.5fr_auto] lg:items-end"
          >
            <div className="col-span-2 flex min-w-0 flex-col gap-0.5 lg:col-span-1 lg:self-center">
              <span className="text-sm text-texto">
                <span className="mr-1 font-mono text-xs text-texto-suave">{f.productoCodigo}</span>
                {f.especie}
              </span>
              <span className="text-xs text-texto-suave">
                {entero(f.cantidad)} peces
                {f.cantidadAdicion > 0 ? <span className="text-advertencia-texto"> · incluye {entero(f.cantidadAdicion)} de adición</span> : null}
              </span>
            </div>
            <CampoFila etiqueta="Caja n.º" cabecera={i === 0}>
              <input aria-label={`Caja de ${f.productoCodigo}`} placeholder={i === 0 ? "4 - 7" : undefined} maxLength={30} value={f.caja} onChange={(e) => cambiar(i, { caja: e.target.value })} className={inputClass} />
            </CampoFila>
            <CampoFila etiqueta="Cajas" cabecera={i === 0}>
              <input
                aria-label={`Cajas que ocupa ${f.productoCodigo}`}
                type="number"
                inputMode="decimal"
                min={0}
                max={100}
                step="0.01"
                placeholder={i === 0 ? "1" : undefined}
                value={f.cajas}
                onChange={(e) => cambiar(i, { cajas: e.target.value })}
                className={inputClass}
              />
            </CampoFila>
            <CampoFila etiqueta="Empaque" cabecera={i === 0}>
              <input aria-label={`Empaque de ${f.productoCodigo}`} placeholder={i === 0 ? "4 * 500" : undefined} maxLength={50} value={f.empaque} onChange={(e) => cambiar(i, { empaque: e.target.value })} className={inputClass} />
            </CampoFila>
            <CampoFila etiqueta="Cant/bolsa" cabecera={i === 0}>
              <input aria-label={`Cantidad por bolsa de ${f.productoCodigo}`} placeholder={i === 0 ? "500 - 600" : undefined} maxLength={50} value={f.cantidadBolsa} onChange={(e) => cambiar(i, { cantidadBolsa: e.target.value })} className={inputClass} />
            </CampoFila>
            <CampoFila etiqueta="Acuarios" cabecera={i === 0}>
              <input aria-label={`Acuarios de ${f.productoCodigo}`} placeholder={i === 0 ? "A-12, A-14" : undefined} maxLength={200} value={f.acuarios} onChange={(e) => cambiar(i, { acuarios: e.target.value })} className={inputClass} />
            </CampoFila>
            <CampoFila etiqueta="Notas" cabecera={i === 0}>
              <input aria-label={`Notas de ${f.productoCodigo}`} maxLength={300} value={f.nota} onChange={(e) => cambiar(i, { nota: e.target.value })} className={inputClass} />
            </CampoFila>
            <div className="col-span-2 flex justify-end gap-1 lg:col-span-1">
              <button
                type="button"
                onClick={() => mover(i, -1)}
                disabled={i === 0}
                aria-label={`Subir ${f.productoCodigo}`}
                className="inline-flex size-10 items-center justify-center rounded-md text-texto-suave hover:bg-acento-suave disabled:opacity-30"
              >
                <ArrowUp className="size-4" aria-hidden />
              </button>
              <button
                type="button"
                onClick={() => mover(i, 1)}
                disabled={i === filas.length - 1}
                aria-label={`Bajar ${f.productoCodigo}`}
                className="inline-flex size-10 items-center justify-center rounded-md text-texto-suave hover:bg-acento-suave disabled:opacity-30"
              >
                <ArrowDown className="size-4" aria-hidden />
              </button>
            </div>
          </li>
        ))}
      </ol>
      <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-sm text-texto-suave">
          {filas.length} especies · {totalCajas.toLocaleString("es-CO", { maximumFractionDigits: 2 })} cajas
        </p>
        <button type="button" disabled={guardando} onClick={guardar} className={`${botonPrimarioClass} w-full sm:w-auto`}>
          {guardando ? "Guardando…" : "Guardar orden de cargue"}
        </button>
      </div>
      {mensaje ? <Aviso texto={mensaje.texto} error={mensaje.error} /> : null}
    </div>
  );
}

function SoloLectura({ filas }: { filas: FilaCargue[] }) {
  return (
    <TablaResponsive compactaEnMovil>
      <EncabezadoTabla>
        <tr>
          <th className="px-3 py-2 font-medium">Caja</th>
          <th className="px-3 py-2 font-medium">Especie</th>
          <th className="px-3 py-2 text-right font-medium">Cantidad</th>
          <th className="hidden px-3 py-2 font-medium sm:table-cell">Empaque</th>
          <th className="hidden px-3 py-2 font-medium md:table-cell">Cant/bolsa</th>
          <th className="hidden px-3 py-2 font-medium md:table-cell">Acuarios</th>
          <th className="hidden px-3 py-2 font-medium lg:table-cell">Notas</th>
        </tr>
      </EncabezadoTabla>
      <tbody>
        {filas.map((f) => (
          <tr key={f.productoId} className="border-b border-borde last:border-0">
            <td className="whitespace-nowrap px-3 py-2 font-medium text-texto">{f.caja ?? "—"}</td>
            <td className="px-3 py-2 text-texto">
              <span className="mr-1 font-mono text-xs text-texto-suave">{f.productoCodigo}</span>
              {f.especie}
              <span className="block text-xs text-texto-suave sm:hidden">{[f.empaque, f.acuarios].filter(Boolean).join(" · ")}</span>
            </td>
            <td className="px-3 py-2 text-right tabular-nums text-texto">
              {entero(f.cantidad)}
              {f.cantidadAdicion > 0 ? <span className="block text-xs text-advertencia-texto">+{entero(f.cantidadAdicion)} adición</span> : null}
            </td>
            <td className="hidden px-3 py-2 sm:table-cell">{f.empaque ?? "—"}</td>
            <td className="hidden px-3 py-2 md:table-cell">{f.cantidadBolsa ?? "—"}</td>
            <td className="hidden px-3 py-2 md:table-cell">{f.acuarios ?? "—"}</td>
            <td className="hidden px-3 py-2 text-texto-suave lg:table-cell">{f.nota ?? ""}</td>
          </tr>
        ))}
      </tbody>
    </TablaResponsive>
  );
}
