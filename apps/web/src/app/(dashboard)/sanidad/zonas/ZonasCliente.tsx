"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { History, Plus, X } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { BotonIcono, Campo, CampoAncho, Casilla, EncabezadoTabla, EtiquetaEstado, RejillaCampos, TablaResponsive } from "@/components/campos";
import { HistorialRemoto } from "@/components/HistorialCambios";
import { PageHeader } from "@/components/PageHeader";
import { SelectorBuscable, type OpcionBuscable } from "@/components/SelectorBuscable";
import { botonPrimarioClass, botonSecundarioClass, inputClass, selectClass, textareaClass } from "@/lib/estilos";
import { COLORES_ZONA, VIAS_FORTALECIMIENTO, num, type PlanFortalecimiento, type Zona, type ZonaAsignacion } from "@/lib/sanidad";
import { asignarZonaAction, guardarPlanFortalecimientoAction, guardarZonaAction } from "../actions";
import { InsigniaZona } from "../Insignias";

type OpcionMedicamento = OpcionBuscable & { activo: boolean };

/**
 * Sistema EXPRESS-5: zonas de manejo (Roja, Amarilla, Verde) con su ayuno pre-vuelo y parámetros del agua, la zona de cada
 * grupo (y las especies que son excepción) y los planes de fortalecimiento (vitaminas, minerales, probióticos) por zona,
 * grupo o especie.
 */
export function ZonasCliente({
  zonas,
  asignacion,
  planes,
  medicamentos,
  productos,
  gestionar,
}: {
  zonas: Zona[];
  asignacion: ZonaAsignacion[];
  planes: PlanFortalecimiento[];
  medicamentos: OpcionMedicamento[];
  productos: OpcionBuscable[];
  gestionar: boolean;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const [zonaEditando, setZonaEditando] = useState<Zona | "nueva" | null>(null);
  const [planEditando, setPlanEditando] = useState<PlanFortalecimiento | "nuevo" | null>(null);
  const [historial, setHistorial] = useState<{ ruta: string; titulo: string } | null>(null);
  const [excepcion, setExcepcion] = useState({ productoId: "", zonaId: "" });
  const grupos = asignacion.filter((a) => a.tipo === "grupo");
  const excepciones = asignacion.filter((a) => a.tipo === "producto");
  const activas = zonas.filter((z) => z.activo);

  const asignar = (tipo: "grupo" | "producto", id: string, zonaId: string | null, despues?: () => void) =>
    iniciar(async () => {
      setError(null);
      const r = await asignarZonaAction(tipo, id, zonaId);
      if (r.error) setError(r.error);
      else {
        despues?.();
        router.refresh();
      }
    });

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Zonas y fortalecimiento"
        descripcion="Sistema EXPRESS-5: cada especie pertenece a una zona de manejo por su sensibilidad; la zona define el ayuno pre-vuelo (mínimo 48 h) y los parámetros del agua."
      />
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}

      <section className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-lg font-semibold text-texto">Zonas de manejo</h2>
          {gestionar ? (
            <button type="button" className={botonSecundarioClass} onClick={() => setZonaEditando("nueva")}>
              <Plus className="mr-1 size-4" aria-hidden /> Nueva zona
            </button>
          ) : null}
        </div>
        <TablaResponsive compactaEnMovil>
          <EncabezadoTabla>
            <tr>
              <th className="px-3 py-2 font-medium">Zona</th>
              <th className="px-3 py-2 font-medium">Ayuno pre-vuelo</th>
              <th className="hidden px-3 py-2 font-medium md:table-cell">Temperatura</th>
              <th className="hidden px-3 py-2 font-medium md:table-cell">pH</th>
              <th className="hidden px-3 py-2 font-medium lg:table-cell">Asignada a</th>
              <th className="px-3 py-2">
                <span className="sr-only">Acciones</span>
              </th>
            </tr>
          </EncabezadoTabla>
          <tbody>
            {zonas.map((z) => (
              <tr key={z.id} className="border-b border-borde align-top last:border-0">
                <td className="px-3 py-2">
                  <InsigniaZona color={z.color} />
                  {!z.activo ? (
                    <span className="ml-1">
                      <EtiquetaEstado activo={false} />
                    </span>
                  ) : null}
                  {z.descripcion ? <span className="mt-1 block max-w-96 text-xs text-texto-suave">{z.descripcion}</span> : null}
                </td>
                <td className="px-3 py-2 whitespace-nowrap">{z.horasAyunoVuelo} h</td>
                <td className="hidden px-3 py-2 whitespace-nowrap md:table-cell">{rango(z.temperaturaMin, z.temperaturaMax, " °C")}</td>
                <td className="hidden px-3 py-2 whitespace-nowrap md:table-cell">{rango(z.phMin, z.phMax, "")}</td>
                <td className="hidden px-3 py-2 lg:table-cell">
                  {z.grupos} {z.grupos === 1 ? "grupo" : "grupos"} · {z.productos} {z.productos === 1 ? "especie" : "especies"}
                </td>
                <td className="px-3 py-2 text-right whitespace-nowrap">
                  <BotonIcono
                    accion="otra"
                    icono={History}
                    etiqueta={`Historial de ${z.nombre}`}
                    onClick={() => setHistorial({ ruta: `/api/sanidad/historial/ZonaManejo/${z.id}`, titulo: z.nombre })}
                  />
                  {gestionar ? <BotonIcono accion="editar" etiqueta={`Editar ${z.nombre}`} onClick={() => setZonaEditando(z)} /> : null}
                </td>
              </tr>
            ))}
          </tbody>
        </TablaResponsive>
      </section>

      <section className="flex flex-col gap-3">
        <h2 className="text-lg font-semibold text-texto">Zona de cada grupo</h2>
        <p className="text-sm text-texto-suave">Todas las especies del grupo quedan en su zona, salvo las excepciones de abajo.</p>
        <TablaResponsive compactaEnMovil>
          <EncabezadoTabla>
            <tr>
              <th className="px-3 py-2 font-medium">Grupo</th>
              <th className="px-3 py-2 font-medium">Zona</th>
            </tr>
          </EncabezadoTabla>
          <tbody>
            {grupos.map((g) => (
              <tr key={g.id} className="border-b border-borde last:border-0">
                <td className="px-3 py-2">
                  <span className="font-medium text-texto">{g.nombre}</span>
                  <span className="block text-xs text-texto-suave">{g.codigo}</span>
                </td>
                <td className="px-3 py-2">
                  {gestionar ? (
                    <select
                      aria-label={`Zona de ${g.nombre}`}
                      className={selectClass}
                      value={g.zonaId ?? ""}
                      disabled={pendiente}
                      onChange={(e) => asignar("grupo", g.id, e.target.value || null)}
                    >
                      <option value="">Sin zona</option>
                      {activas.map((z) => (
                        <option key={z.id} value={z.id}>
                          {z.nombre}
                        </option>
                      ))}
                    </select>
                  ) : g.zonaColor ? (
                    <InsigniaZona color={g.zonaColor} />
                  ) : (
                    <span className="text-sm text-texto-suave">Sin zona</span>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </TablaResponsive>
      </section>

      <section className="flex flex-col gap-3">
        <h2 className="text-lg font-semibold text-texto">Especies con zona propia</h2>
        <p className="text-sm text-texto-suave">Excepciones a la zona del grupo (por ejemplo, el Altum en la Roja aunque los cíclidos estén en la Amarilla).</p>
        {excepciones.length === 0 ? (
          <p className="text-sm text-texto-suave">Ninguna especie tiene zona propia.</p>
        ) : (
          <ul className="flex flex-col divide-y divide-borde rounded-md border border-borde bg-superficie">
            {excepciones.map((p) => (
              <li key={p.id} className="flex items-center justify-between gap-2 px-3 py-2">
                <div className="min-w-0">
                  <span className="font-medium text-texto">
                    {p.codigo} · {p.nombre}
                  </span>
                  <span className="block text-xs text-texto-suave">{p.grupoNombre}</span>
                </div>
                <div className="flex shrink-0 items-center gap-1">
                  <InsigniaZona color={p.zonaColor} />
                  {gestionar ? (
                    <BotonIcono
                      accion="eliminar"
                      icono={X}
                      etiqueta={`Quitar la zona propia de ${p.codigo}`}
                      onClick={() => asignar("producto", p.id, null)}
                      disabled={pendiente}
                    />
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        )}
        {gestionar ? (
          <div className="flex flex-col gap-4 rounded-md border border-borde bg-superficie p-3 md:flex-row md:items-end">
            <div className="min-w-0 flex-1">
              <Campo label="Especie" htmlFor="exc-producto">
                <SelectorBuscable id="exc-producto" opciones={productos} valor={excepcion.productoId} onChange={(v) => setExcepcion({ ...excepcion, productoId: v })} />
              </Campo>
            </div>
            <Campo label="Zona" htmlFor="exc-zona">
              <select id="exc-zona" className={selectClass} value={excepcion.zonaId} onChange={(e) => setExcepcion({ ...excepcion, zonaId: e.target.value })}>
                <option value="">Elige…</option>
                {activas.map((z) => (
                  <option key={z.id} value={z.id}>
                    {z.nombre}
                  </option>
                ))}
              </select>
            </Campo>
            <button
              type="button"
              className={botonPrimarioClass}
              disabled={pendiente || !excepcion.productoId || !excepcion.zonaId}
              onClick={() => asignar("producto", excepcion.productoId, excepcion.zonaId, () => setExcepcion({ productoId: "", zonaId: "" }))}
            >
              Asignar zona propia
            </button>
          </div>
        ) : null}
      </section>

      <section className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-lg font-semibold text-texto">Fortalecimiento</h2>
          {gestionar ? (
            <button type="button" className={botonSecundarioClass} onClick={() => setPlanEditando("nuevo")}>
              <Plus className="mr-1 size-4" aria-hidden /> Nuevo plan
            </button>
          ) : null}
        </div>
        <p className="text-sm text-texto-suave">
          Vitaminas, minerales y probióticos según el pez. Gana el plan más específico: especie, luego grupo, luego zona. La dosis es la del
          producto en Medicamentos (sección Fortalecimiento).
        </p>
        {medicamentos.length === 0 ? (
          <p className="rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto">
            No hay vitaminas, minerales ni probióticos en Medicamentos: créalos allí (tipo de producto) antes de armar un plan.
          </p>
        ) : null}
        <TablaResponsive compactaEnMovil>
          <EncabezadoTabla>
            <tr>
              <th className="px-3 py-2 font-medium">Para</th>
              <th className="px-3 py-2 font-medium">Producto</th>
              <th className="hidden px-3 py-2 font-medium md:table-cell">Vía</th>
              <th className="hidden px-3 py-2 font-medium md:table-cell">Frecuencia</th>
              <th className="px-3 py-2 font-medium">Estado</th>
              <th className="px-3 py-2">
                <span className="sr-only">Acciones</span>
              </th>
            </tr>
          </EncabezadoTabla>
          <tbody>
            {planes.length === 0 ? (
              <tr>
                <td colSpan={6} className="px-3 py-6 text-center text-sm text-texto-suave">
                  Sin planes de fortalecimiento.
                </td>
              </tr>
            ) : null}
            {planes.map((p) => {
              const para = paraPlan(p);
              return (
                <tr key={p.id} className="border-b border-borde align-top last:border-0">
                  <td className="px-3 py-2">{para}</td>
                  <td className="px-3 py-2">
                    {p.medicamentoNombre}
                    <span className="block text-xs text-texto-suave md:hidden">
                      {VIAS_FORTALECIMIENTO[p.via]} · {frecuencia(p.cadaDias)}
                    </span>
                    {p.nota ? <span className="block text-xs text-texto-suave">{p.nota}</span> : null}
                  </td>
                  <td className="hidden px-3 py-2 md:table-cell">{VIAS_FORTALECIMIENTO[p.via] ?? p.via}</td>
                  <td className="hidden px-3 py-2 md:table-cell">{frecuencia(p.cadaDias)}</td>
                  <td className="px-3 py-2">
                    <EtiquetaEstado activo={p.activo} />
                  </td>
                  <td className="px-3 py-2 text-right whitespace-nowrap">
                    <BotonIcono
                      accion="otra"
                      icono={History}
                      etiqueta={`Historial de ${p.medicamentoNombre} para ${para}`}
                      onClick={() => setHistorial({ ruta: `/api/sanidad/historial/PlanFortalecimiento/${p.id}`, titulo: `${p.medicamentoNombre} · ${para}` })}
                    />
                    {gestionar ? <BotonIcono accion="editar" etiqueta={`Editar ${p.medicamentoNombre} para ${para}`} onClick={() => setPlanEditando(p)} /> : null}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </TablaResponsive>
      </section>

      <Dialogo
        titulo={zonaEditando === "nueva" ? "Nueva zona" : `Editar ${zonaEditando?.nombre ?? ""}`}
        abierto={zonaEditando !== null}
        onCerrar={() => setZonaEditando(null)}
        ancho="max-w-3xl"
      >
        {zonaEditando ? (
          <FormZona key={zonaEditando === "nueva" ? "nueva" : zonaEditando.id} zona={zonaEditando === "nueva" ? null : zonaEditando} onGuardado={() => setZonaEditando(null)} />
        ) : null}
      </Dialogo>
      <Dialogo
        titulo={planEditando === "nuevo" ? "Nuevo plan de fortalecimiento" : "Editar plan de fortalecimiento"}
        abierto={planEditando !== null}
        onCerrar={() => setPlanEditando(null)}
        ancho="max-w-3xl"
      >
        {planEditando ? (
          <FormPlan
            key={planEditando === "nuevo" ? "nuevo" : planEditando.id}
            plan={planEditando === "nuevo" ? null : planEditando}
            zonas={activas}
            grupos={grupos.map((g) => ({ id: g.id, nombre: g.nombre, detalle: g.codigo }))}
            productos={productos}
            medicamentos={medicamentos}
            onGuardado={() => setPlanEditando(null)}
          />
        ) : null}
      </Dialogo>
      <Dialogo titulo={`Historial de ${historial?.titulo ?? ""}`} abierto={historial !== null} onCerrar={() => setHistorial(null)}>
        {historial ? <HistorialRemoto ruta={historial.ruta} etiquetas={{}} /> : null}
      </Dialogo>
    </div>
  );
}

const rango = (min: number | null, max: number | null, unidad: string) =>
  min === null && max === null ? "—" : `${num(min, 2)}–${num(max, 2)}${unidad}`;

const frecuencia = (cadaDias: number) => (cadaDias === 1 ? "Todos los días" : `Cada ${cadaDias} días`);

const paraPlan = (p: PlanFortalecimiento) =>
  p.zonaNombre ?? (p.grupoNombre ? `Grupo ${p.grupoNombre}` : p.productoCodigo ? `${p.productoCodigo} · ${p.productoNombre ?? ""}` : "—");

function FormZona({ zona, onGuardado }: { zona: Zona | null; onGuardado: () => void }) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const z = zona;
  const texto = (v: number | null) => (v === null ? "" : String(v));
  const [f, setF] = useState({
    codigo: z?.codigo ?? "",
    nombre: z?.nombre ?? "",
    color: z?.color ?? "amarilla",
    horasAyunoVuelo: String(z?.horasAyunoVuelo ?? 48),
    temperaturaMin: texto(z?.temperaturaMin ?? null),
    temperaturaMax: texto(z?.temperaturaMax ?? null),
    phMin: texto(z?.phMin ?? null),
    phMax: texto(z?.phMax ?? null),
    descripcion: z?.descripcion ?? "",
    activo: z?.activo ?? true,
  });
  const set = (cambio: Partial<typeof f>) => setF((x) => ({ ...x, ...cambio }));
  const decimal = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

  const enviar = () =>
    iniciar(async () => {
      setError(null);
      const r = await guardarZonaAction(z?.id ?? null, {
        ...f,
        horasAyunoVuelo: Number(f.horasAyunoVuelo) || 0,
        temperaturaMin: decimal(f.temperaturaMin),
        temperaturaMax: decimal(f.temperaturaMax),
        phMin: decimal(f.phMin),
        phMax: decimal(f.phMax),
      });
      if (r.error) setError(r.error);
      else {
        onGuardado();
        router.refresh();
      }
    });

  return (
    <form
      className="flex flex-col gap-6"
      onSubmit={(e) => {
        e.preventDefault();
        enviar();
      }}
    >
      <RejillaCampos>
        <Campo label="Código" htmlFor="zon-codigo">
          <input id="zon-codigo" className={inputClass} value={f.codigo} onChange={(e) => set({ codigo: e.target.value })} maxLength={20} required />
        </Campo>
        <Campo label="Nombre" htmlFor="zon-nombre">
          <input id="zon-nombre" className={inputClass} value={f.nombre} onChange={(e) => set({ nombre: e.target.value })} maxLength={100} required />
        </Campo>
        <Campo label="Color" htmlFor="zon-color">
          <select id="zon-color" className={selectClass} value={f.color} onChange={(e) => set({ color: e.target.value })}>
            {Object.entries(COLORES_ZONA).map(([v, c]) => (
              <option key={v} value={v}>
                {c.nombre}
              </option>
            ))}
          </select>
        </Campo>
        <Campo label="Ayuno pre-vuelo (horas)" htmlFor="zon-ayuno" hint="Mínimo 48 h (regla firme)">
          <input id="zon-ayuno" type="number" min={48} max={168} className={inputClass} value={f.horasAyunoVuelo} onChange={(e) => set({ horasAyunoVuelo: e.target.value })} required />
        </Campo>
        <Campo label="Temperatura mínima (°C)" htmlFor="zon-tmin">
          <input id="zon-tmin" inputMode="decimal" className={inputClass} value={f.temperaturaMin} onChange={(e) => set({ temperaturaMin: e.target.value })} />
        </Campo>
        <Campo label="Temperatura máxima (°C)" htmlFor="zon-tmax">
          <input id="zon-tmax" inputMode="decimal" className={inputClass} value={f.temperaturaMax} onChange={(e) => set({ temperaturaMax: e.target.value })} />
        </Campo>
        <Campo label="pH mínimo" htmlFor="zon-phmin">
          <input id="zon-phmin" inputMode="decimal" className={inputClass} value={f.phMin} onChange={(e) => set({ phMin: e.target.value })} />
        </Campo>
        <Campo label="pH máximo" htmlFor="zon-phmax">
          <input id="zon-phmax" inputMode="decimal" className={inputClass} value={f.phMax} onChange={(e) => set({ phMax: e.target.value })} />
        </Campo>
        <div className="flex flex-col justify-end">
          <Casilla label="Activa" checked={f.activo} onChange={(v) => set({ activo: v })} />
        </div>
        <CampoAncho>
          <Campo label="Descripción" htmlFor="zon-desc">
            <textarea id="zon-desc" className={textareaClass} value={f.descripcion} onChange={(e) => set({ descripcion: e.target.value })} maxLength={1000} />
          </Campo>
        </CampoAncho>
      </RejillaCampos>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
        Guardar
      </button>
    </form>
  );
}

function FormPlan({
  plan,
  zonas,
  grupos,
  productos,
  medicamentos,
  onGuardado,
}: {
  plan: PlanFortalecimiento | null;
  zonas: Zona[];
  grupos: OpcionBuscable[];
  productos: OpcionBuscable[];
  medicamentos: OpcionMedicamento[];
  onGuardado: () => void;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const p = plan;
  const [para, setPara] = useState<"zona" | "grupo" | "producto">(p?.productoId ? "producto" : p?.grupoId ? "grupo" : "zona");
  const [f, setF] = useState({
    zonaId: p?.zonaId ?? "",
    grupoId: p?.grupoId ?? "",
    productoId: p?.productoId ?? "",
    medicamentoId: p?.medicamentoId ?? "",
    via: p?.via ?? "alimento",
    cadaDias: String(p?.cadaDias ?? 1),
    nota: p?.nota ?? "",
    activo: p?.activo ?? true,
  });
  const set = (cambio: Partial<typeof f>) => setF((x) => ({ ...x, ...cambio }));

  const enviar = () =>
    iniciar(async () => {
      setError(null);
      const r = await guardarPlanFortalecimientoAction(p?.id ?? null, {
        zonaId: para === "zona" ? f.zonaId || null : null,
        grupoId: para === "grupo" ? f.grupoId || null : null,
        productoId: para === "producto" ? f.productoId || null : null,
        medicamentoId: f.medicamentoId,
        via: f.via,
        cadaDias: Number(f.cadaDias) || 0,
        nota: f.nota,
        activo: f.activo,
      });
      if (r.error) setError(r.error);
      else {
        onGuardado();
        router.refresh();
      }
    });

  return (
    <form
      className="flex flex-col gap-6"
      onSubmit={(e) => {
        e.preventDefault();
        enviar();
      }}
    >
      <RejillaCampos>
        <Campo label="Para" htmlFor="pla-para">
          <select id="pla-para" className={selectClass} value={para} onChange={(e) => setPara(e.target.value as typeof para)}>
            <option value="zona">Una zona</option>
            <option value="grupo">Un grupo (reemplaza el de la zona)</option>
            <option value="producto">Una especie (reemplaza el del grupo)</option>
          </select>
        </Campo>
        {para === "zona" ? (
          <Campo label="Zona" htmlFor="pla-zona">
            <select id="pla-zona" className={selectClass} value={f.zonaId} onChange={(e) => set({ zonaId: e.target.value })} required>
              <option value="">Elige…</option>
              {zonas.map((z) => (
                <option key={z.id} value={z.id}>
                  {z.nombre}
                </option>
              ))}
            </select>
          </Campo>
        ) : para === "grupo" ? (
          <Campo label="Grupo" htmlFor="pla-grupo">
            <SelectorBuscable id="pla-grupo" opciones={grupos} valor={f.grupoId} onChange={(v) => set({ grupoId: v })} requerido />
          </Campo>
        ) : (
          <Campo label="Especie" htmlFor="pla-producto">
            <SelectorBuscable id="pla-producto" opciones={productos} valor={f.productoId} onChange={(v) => set({ productoId: v })} requerido />
          </Campo>
        )}
        <Campo label="Producto" htmlFor="pla-medicamento" hint="Vitaminas, minerales y probióticos de Medicamentos">
          <SelectorBuscable
            id="pla-medicamento"
            opciones={medicamentos.filter((m) => m.activo || m.id === f.medicamentoId)}
            valor={f.medicamentoId}
            onChange={(v) => set({ medicamentoId: v })}
            requerido
          />
        </Campo>
        <Campo label="Vía" htmlFor="pla-via">
          <select id="pla-via" className={selectClass} value={f.via} onChange={(e) => set({ via: e.target.value })}>
            {Object.entries(VIAS_FORTALECIMIENTO).map(([v, t]) => (
              <option key={v} value={v}>
                {t}
              </option>
            ))}
          </select>
        </Campo>
        <Campo label="Cada cuántos días" htmlFor="pla-cada" hint="1 = todos los días; se cuenta desde la llegada">
          <input id="pla-cada" type="number" min={1} max={30} className={inputClass} value={f.cadaDias} onChange={(e) => set({ cadaDias: e.target.value })} required />
        </Campo>
        <div className="flex flex-col justify-end">
          <Casilla label="Activo" checked={f.activo} onChange={(v) => set({ activo: v })} />
        </div>
        <CampoAncho>
          <Campo label="Nota" htmlFor="pla-nota">
            <input id="pla-nota" className={inputClass} value={f.nota} onChange={(e) => set({ nota: e.target.value })} maxLength={300} />
          </Campo>
        </CampoAncho>
      </RejillaCampos>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
        Guardar
      </button>
    </form>
  );
}
