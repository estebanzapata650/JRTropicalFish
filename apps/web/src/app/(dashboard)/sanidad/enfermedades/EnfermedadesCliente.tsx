"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { History, Plus, Trash2 } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { BotonIcono, Campo, CampoAncho, Casilla, Etiqueta, EtiquetaEstado, RejillaCampos } from "@/components/campos";
import { HistorialRemoto } from "@/components/HistorialCambios";
import { PageHeader } from "@/components/PageHeader";
import { SelectorBuscable, type OpcionBuscable } from "@/components/SelectorBuscable";
import { botonPrimarioClass, botonSecundarioClass, inputClass, selectClass, textareaClass } from "@/lib/estilos";
import { TIPOS_ENFERMEDAD, type Enfermedad } from "@/lib/sanidad";
import { guardarEnfermedadAction } from "../actions";

/**
 * Enfermedades de los reportes AQUAVET con los medicamentos indicados y la pauta tal como la escribió el veterinario.
 * Es una referencia: cada reporte vale solo para el grupo muestreado; el tratamiento real lo prescribe el veterinario.
 */
export function EnfermedadesCliente({
  enfermedades,
  medicamentos,
  gestionar,
}: {
  enfermedades: Enfermedad[];
  medicamentos: OpcionBuscable[];
  gestionar: boolean;
}) {
  const [editando, setEditando] = useState<Enfermedad | "nueva" | null>(null);
  const [historial, setHistorial] = useState<Enfermedad | null>(null);

  return (
    <div className="flex flex-col gap-4">
      <PageHeader
        titulo="Enfermedades"
        descripcion="Diagnósticos de los reportes del veterinario con su tratamiento sugerido. Úsalos para elegir el protocolo de tratamiento."
        acciones={
          gestionar ? (
            <button type="button" className={botonPrimarioClass} onClick={() => setEditando("nueva")}>
              <Plus className="mr-1 size-4" aria-hidden /> Nueva
            </button>
          ) : null
        }
      />
      <p className="rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto">
        Cada reporte AQUAVET vale únicamente para el grupo de peces muestreado: no se replica en otro grupo sin el veterinario.
      </p>

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        {enfermedades.map((e) => (
          <article key={e.id} className="flex flex-col gap-3 rounded-md border border-borde bg-superficie p-4">
            <header className="flex items-start justify-between gap-2">
              <div className="min-w-0">
                <h2 className="font-semibold text-texto">{e.nombre}</h2>
                <p className="text-sm text-texto-suave">{e.agente ?? "—"}</p>
                <div className="mt-1 flex flex-wrap gap-1.5">
                  <Etiqueta texto={TIPOS_ENFERMEDAD[e.tipo] ?? e.tipo} tono="info" />
                  {!e.activo ? <EtiquetaEstado activo={false} /> : null}
                </div>
              </div>
              <div className="flex shrink-0">
                <BotonIcono accion="otra" icono={History} etiqueta={`Historial de ${e.nombre}`} onClick={() => setHistorial(e)} />
                {gestionar ? <BotonIcono accion="editar" etiqueta={`Editar ${e.nombre}`} onClick={() => setEditando(e)} /> : null}
              </div>
            </header>
            <dl className="grid grid-cols-1 gap-2 text-sm">
              {e.organos ? (
                <div>
                  <dt className="text-xs font-medium text-texto-suave">Órganos</dt>
                  <dd className="text-texto">{e.organos}</dd>
                </div>
              ) : null}
              {e.signos ? (
                <div>
                  <dt className="text-xs font-medium text-texto-suave">Signos</dt>
                  <dd className="text-texto">{e.signos}</dd>
                </div>
              ) : null}
            </dl>
            <div>
              <h3 className="text-xs font-medium text-texto-suave">Tratamiento sugerido en el reporte</h3>
              {e.medicamentos.length === 0 ? (
                <p className="text-sm text-texto-suave">Sin medicamentos asociados.</p>
              ) : (
                <ul className="mt-1 flex flex-col gap-2">
                  {e.medicamentos.map((m) => (
                    <li key={m.medicamentoId} className="rounded-md bg-fondo-sutil px-3 py-2 text-sm">
                      <span className="font-medium text-texto">{m.nombre}</span>
                      {m.pauta ? <span className="block text-texto">«{m.pauta}»</span> : null}
                      {m.fuente ? <span className="block text-xs text-texto-suave">{m.fuente}</span> : null}
                    </li>
                  ))}
                </ul>
              )}
            </div>
            {e.nota ? <p className="rounded-md bg-advertencia-fondo px-3 py-2 text-xs text-advertencia-texto">{e.nota}</p> : null}
            {e.fuente ? <p className="text-xs text-texto-suave">Fuente: {e.fuente}</p> : null}
          </article>
        ))}
      </div>

      <Dialogo
        titulo={editando === "nueva" ? "Nueva enfermedad" : `Editar ${editando?.nombre ?? ""}`}
        abierto={editando !== null}
        onCerrar={() => setEditando(null)}
        ancho="max-w-3xl"
      >
        {editando ? (
          <FormEnfermedad
            key={editando === "nueva" ? "nueva" : editando.id}
            enfermedad={editando === "nueva" ? null : editando}
            medicamentos={medicamentos}
            onGuardado={() => setEditando(null)}
          />
        ) : null}
      </Dialogo>
      <Dialogo titulo={`Historial de ${historial?.nombre ?? ""}`} abierto={historial !== null} onCerrar={() => setHistorial(null)}>
        {historial ? <HistorialRemoto ruta={`/api/sanidad/historial/Enfermedad/${historial.id}`} etiquetas={{}} /> : null}
      </Dialogo>
    </div>
  );
}

type Fila = { clave: number; medicamentoId: string; pauta: string; fuente: string };

function FormEnfermedad({ enfermedad, medicamentos, onGuardado }: { enfermedad: Enfermedad | null; medicamentos: OpcionBuscable[]; onGuardado: () => void }) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const e = enfermedad;
  const [f, setF] = useState({
    codigo: e?.codigo ?? "",
    nombre: e?.nombre ?? "",
    agente: e?.agente ?? "",
    tipo: e?.tipo ?? "parasito_externo",
    organos: e?.organos ?? "",
    signos: e?.signos ?? "",
    fuente: e?.fuente ?? "",
    nota: e?.nota ?? "",
    activo: e?.activo ?? true,
  });
  const [filas, setFilas] = useState<Fila[]>(
    (e?.medicamentos ?? []).map((m, i) => ({ clave: i, medicamentoId: m.medicamentoId, pauta: m.pauta ?? "", fuente: m.fuente ?? "" })),
  );
  const set = (cambio: Partial<typeof f>) => setF((x) => ({ ...x, ...cambio }));
  const setFila = (clave: number, cambio: Partial<Fila>) => setFilas((x) => x.map((r) => (r.clave === clave ? { ...r, ...cambio } : r)));

  const enviar = () =>
    iniciar(async () => {
      setError(null);
      const r = await guardarEnfermedadAction(e?.id ?? null, {
        ...f,
        medicamentos: filas.filter((x) => x.medicamentoId).map((x) => ({ medicamentoId: x.medicamentoId, pauta: x.pauta, fuente: x.fuente })),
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
      onSubmit={(ev) => {
        ev.preventDefault();
        enviar();
      }}
    >
      <RejillaCampos>
        <Campo label="Código" htmlFor="enf-codigo">
          <input id="enf-codigo" className={inputClass} value={f.codigo} onChange={(ev) => set({ codigo: ev.target.value })} maxLength={20} required />
        </Campo>
        <Campo label="Nombre" htmlFor="enf-nombre">
          <input id="enf-nombre" className={inputClass} value={f.nombre} onChange={(ev) => set({ nombre: ev.target.value })} maxLength={150} required />
        </Campo>
        <Campo label="Tipo" htmlFor="enf-tipo">
          <select id="enf-tipo" className={selectClass} value={f.tipo} onChange={(ev) => set({ tipo: ev.target.value })}>
            {Object.entries(TIPOS_ENFERMEDAD).map(([v, t]) => (
              <option key={v} value={v}>
                {t}
              </option>
            ))}
          </select>
        </Campo>
        <Campo label="Agente" htmlFor="enf-agente">
          <input id="enf-agente" className={inputClass} value={f.agente} onChange={(ev) => set({ agente: ev.target.value })} maxLength={200} />
        </Campo>
        <Campo label="Órganos" htmlFor="enf-organos">
          <input id="enf-organos" className={inputClass} value={f.organos} onChange={(ev) => set({ organos: ev.target.value })} maxLength={300} />
        </Campo>
        <div className="flex flex-col justify-end">
          <Casilla label="Activa" checked={f.activo} onChange={(v) => set({ activo: v })} />
        </div>
        <CampoAncho>
          <Campo label="Signos" htmlFor="enf-signos">
            <textarea id="enf-signos" className={textareaClass} value={f.signos} onChange={(ev) => set({ signos: ev.target.value })} maxLength={1000} />
          </Campo>
        </CampoAncho>
        <CampoAncho>
          <Campo label="Fuente" htmlFor="enf-fuente" hint="Reporte del veterinario y fecha">
            <input id="enf-fuente" className={inputClass} value={f.fuente} onChange={(ev) => set({ fuente: ev.target.value })} maxLength={500} />
          </Campo>
        </CampoAncho>
        <CampoAncho>
          <Campo label="Nota" htmlFor="enf-nota">
            <textarea id="enf-nota" className={textareaClass} value={f.nota} onChange={(ev) => set({ nota: ev.target.value })} maxLength={1000} />
          </Campo>
        </CampoAncho>
      </RejillaCampos>

      <fieldset className="flex flex-col gap-4">
        <legend className="text-sm font-medium text-texto">Medicamentos indicados (pauta tal como la escribió el veterinario)</legend>
        {filas.map((fila, i) => (
          <div key={fila.clave} className="flex flex-col gap-4 rounded-md border border-borde p-3">
            <div className="flex items-end gap-2">
              <div className="min-w-0 flex-1">
                <Campo label={`Medicamento ${i + 1}`} htmlFor={`enf-med-${fila.clave}`}>
                  <SelectorBuscable
                    id={`enf-med-${fila.clave}`}
                    opciones={medicamentos}
                    valor={fila.medicamentoId}
                    onChange={(v) => setFila(fila.clave, { medicamentoId: v })}
                    requerido
                  />
                </Campo>
              </div>
              <BotonIcono
                accion="eliminar"
                icono={Trash2}
                etiqueta={`Quitar ${medicamentos.find((m) => m.id === fila.medicamentoId)?.nombre ?? `medicamento ${i + 1}`}`}
                onClick={() => setFilas((x) => x.filter((r) => r.clave !== fila.clave))}
              />
            </div>
            <Campo label="Pauta" htmlFor={`enf-pauta-${fila.clave}`}>
              <textarea id={`enf-pauta-${fila.clave}`} className={textareaClass} value={fila.pauta} onChange={(ev) => setFila(fila.clave, { pauta: ev.target.value })} maxLength={500} />
            </Campo>
            <Campo label="Fuente" htmlFor={`enf-mfuente-${fila.clave}`}>
              <input id={`enf-mfuente-${fila.clave}`} className={inputClass} value={fila.fuente} onChange={(ev) => setFila(fila.clave, { fuente: ev.target.value })} maxLength={300} />
            </Campo>
          </div>
        ))}
        <button
          type="button"
          className={botonSecundarioClass}
          onClick={() => setFilas((x) => [...x, { clave: Math.max(-1, ...x.map((r) => r.clave)) + 1, medicamentoId: "", pauta: "", fuente: "" }])}
        >
          <Plus className="mr-1 size-4" aria-hidden /> Agregar medicamento
        </button>
      </fieldset>

      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
        Guardar
      </button>
    </form>
  );
}
