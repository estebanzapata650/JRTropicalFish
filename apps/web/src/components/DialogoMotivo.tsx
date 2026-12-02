"use client";

import { useState } from "react";
import { Dialogo } from "@/components/Dialogo";
import { Campo } from "@/components/campos";
import { botonPrimarioClass, botonSecundarioClass, textareaClass } from "@/lib/estilos";

/**
 * Pide el motivo antes de una acción que reabre algo aprobado (preinvoice, pedido confirmado). El motivo queda en el
 * historial; la API lo exige (5 a 500 caracteres).
 */
export function DialogoMotivo({
  abierto,
  titulo,
  explicacion,
  textoConfirmar,
  procesando,
  error,
  onConfirmar,
  onCerrar,
}: {
  abierto: boolean;
  titulo: string;
  explicacion: string;
  textoConfirmar: string;
  procesando: boolean;
  error: string | null;
  onConfirmar: (motivo: string) => void;
  onCerrar: () => void;
}) {
  return (
    <Dialogo titulo={titulo} abierto={abierto} onCerrar={onCerrar}>
      {abierto ? (
        <Formulario
          explicacion={explicacion}
          textoConfirmar={textoConfirmar}
          procesando={procesando}
          error={error}
          onConfirmar={onConfirmar}
          onCerrar={onCerrar}
        />
      ) : null}
    </Dialogo>
  );
}

function Formulario({
  explicacion,
  textoConfirmar,
  procesando,
  error,
  onConfirmar,
  onCerrar,
}: {
  explicacion: string;
  textoConfirmar: string;
  procesando: boolean;
  error: string | null;
  onConfirmar: (motivo: string) => void;
  onCerrar: () => void;
}) {
  const [motivo, setMotivo] = useState("");
  const valido = motivo.trim().length >= 5;
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(ev) => {
        ev.preventDefault();
        if (valido) onConfirmar(motivo.trim());
      }}
    >
      <p className="text-sm text-texto">{explicacion}</p>
      <Campo label="Motivo" htmlFor="motivo-reabrir" hint="Qué hay que corregir y por qué (por ejemplo: el proveedor no tuvo la especie LO090).">
        <textarea
          id="motivo-reabrir"
          required
          minLength={5}
          maxLength={500}
          value={motivo}
          onChange={(ev) => setMotivo(ev.target.value)}
          className={textareaClass}
        />
      </Campo>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" onClick={onCerrar} className={botonSecundarioClass}>
          Cancelar
        </button>
        <button type="submit" disabled={procesando || !valido} className={botonPrimarioClass}>
          {procesando ? "Guardando…" : textoConfirmar}
        </button>
      </div>
    </form>
  );
}
