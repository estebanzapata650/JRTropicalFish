"use client";

import { SelectorBuscable } from "@/components/SelectorBuscable";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import {
  Ban,
  CircleCheck,
  Droplets,
  PackageOpen,
  PlaneTakeoff,
  Sprout,
  Syringe,
  TriangleAlert,
  Truck,
  Utensils,
} from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { Campo } from "@/components/campos";
import { SelectorMaestro } from "@/components/SelectorMaestro";
import { PageHeader } from "@/components/PageHeader";
import {
  botonPrimarioClass,
  botonSecundarioClass,
  inputClass,
  textareaClass,
} from "@/lib/estilos";
import {
  ACCIONES,
  MOTIVOS_AYUNO,
  TIPOS_PRODUCTO,
  VIAS_FORTALECIMIENTO,
  fechaCorta,
  horaCorta,
  num,
  unidad,
  type Aplicacion,
  type Llegada,
  type MiDia,
  type Ronda,
} from "@/lib/sanidad";
import {
  alimentarAction,
  aplicarAction,
  crearTratamientoAction,
  omitirAction,
  registrarFortalecimientoAction,
  repartirLlegadaAction,
} from "./actions";
import { InsigniaKit } from "./Insignias";

type AcuarioOpcion = { id: string; codigo: string; litros: number | null };

/** Botón grande para manos mojadas: mínimo 48 px de alto. */
const botonGrande = `${botonPrimarioClass} h-12 min-w-28`;
const botonGrandeSecundario = `${botonSecundarioClass} h-12`;

/**
 * Mi día en bodega: cinco bloques de acción rápida, pensados para el celular. Cada acción es un toque;
 * la API valida y recalcula, y la pantalla se refresca.
 */
export function MiDiaCliente({
  dia,
  acuarios,
  operar,
  ubicar,
}: {
  dia: MiDia;
  acuarios: AcuarioOpcion[];
  operar: boolean;
  ubicar: boolean;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [mensaje, setMensaje] = useState<{
    tipo: "ok" | "error";
    texto: string;
  } | null>(null);
  const [omitiendo, setOmitiendo] = useState<Aplicacion | null>(null);
  const [repartiendo, setRepartiendo] = useState<Llegada | null>(null);

  // Profilaxis sugerida para cada acuario donde quedó el lote (sin tratamiento todavía).
  const Profilaxis = (l: Llegada) => {
    const acuariosLote = l.ubicaciones.filter(
      (u, i, t) => t.findIndex((x) => x.acuarioId === u.acuarioId) === i,
    );
    if (acuariosLote.length === 0) return null;
    if (!l.protocoloSugeridoId) {
      return (
        <p className="text-sm text-texto-suave">
          Sin protocolo aprobado para esta especie.
        </p>
      );
    }
    if (!operar) {
      return (
        <p className="text-sm text-texto-suave">
          Sugerido: {l.protocoloSugerido}
        </p>
      );
    }
    return (
      <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap">
        {acuariosLote.map((u) =>
          u.tieneTratamiento ? (
            <p key={u.acuarioId} className="text-sm text-texto-suave">
              {u.acuarioCodigo} ya tiene tratamiento.
            </p>
          ) : (
            <button
              key={u.acuarioId}
              type="button"
              disabled={pendiente}
              className={botonGrandeSecundario}
              onClick={() =>
                correr(
                  () =>
                    crearTratamientoAction({
                      acuarioId: u.acuarioId,
                      protocoloId: l.protocoloSugeridoId,
                    }),
                  `Profilaxis iniciada en ${u.acuarioCodigo}.`,
                )
              }
            >
              Iniciar «{l.protocoloSugerido}» en {u.acuarioCodigo}
            </button>
          ),
        )}
      </div>
    );
  };

  const correr = (
    accion: () => Promise<{ error?: string; ok?: boolean }>,
    exito: string,
  ) =>
    iniciar(async () => {
      const r = await accion();
      setMensaje(
        r.error
          ? { tipo: "error", texto: r.error }
          : { tipo: "ok", texto: exito },
      );
      if (!r.error) router.refresh();
    });

  // Las llegadas vienen ordenadas por región (centro de acopio); se agrupan conservando ese orden.
  const regiones: {
    region: string;
    cuenca: string | null;
    lotes: MiDia["llegadas"];
    peces: number;
    porUbicar: number;
  }[] = [];
  for (const l of dia.llegadas) {
    let g = regiones.find((x) => x.region === l.region);
    if (!g) {
      g = {
        region: l.region,
        cuenca: l.cuenca,
        lotes: [],
        peces: 0,
        porUbicar: 0,
      };
      regiones.push(g);
    }
    g.lotes.push(l);
    g.peces += l.cantidad;
    if (l.porUbicar) g.porUbicar++;
  }

  const pendientesMedicar = dia.medicacion.filter(
    (a) => a.estado === "pendiente",
  ).length;
  const rojos = dia.alimentacion.filter((r) => !r.alimentar).length;
  const pendientesFortalecer = dia.fortalecimiento.filter(
    (f) => !f.hecho && !f.bloqueado,
  ).length;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Mi día en bodega"
        descripcion={`${new Date(`${dia.hoy}T12:00:00`).toLocaleDateString("es-CO", { weekday: "long", day: "numeric", month: "long" })} · ayuno pre-vuelo de ${dia.horasAyunoVuelo} h`}
      />

      <nav
        aria-label="Bloques del día"
        className="-mx-4 flex gap-2 overflow-x-auto px-4 md:mx-0 md:px-0"
      >
        {[
          {
            href: "#llegadas",
            texto: "Llegadas",
            n: dia.llegadas.length,
            Icono: PackageOpen,
          },
          {
            href: "#medicacion",
            texto: "Medicar",
            n: pendientesMedicar,
            Icono: Syringe,
          },
          {
            href: "#alimentacion",
            texto: "Alimentar",
            n: dia.alimentacion.length,
            Icono: Utensils,
          },
          {
            href: "#fortalecimiento",
            texto: "Fortalecer",
            n: pendientesFortalecer,
            Icono: Sprout,
          },
          {
            href: "#salidas",
            texto: "Salidas",
            n: dia.salidas.length,
            Icono: Truck,
          },
        ].map(({ href, texto, n, Icono }) => (
          <a
            key={href}
            href={href}
            className="inline-flex h-11 shrink-0 items-center gap-2 rounded-full border border-borde bg-superficie px-4 text-sm font-medium text-texto"
          >
            <Icono className="size-4" aria-hidden /> {texto}
            <span className="rounded-full bg-neutro-fondo px-2 text-xs tabular-nums text-neutro-texto">
              {n}
            </span>
          </a>
        ))}
      </nav>

      {dia.avisos.map((a) => (
        <p
          key={a}
          className="flex items-start gap-2 rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto"
        >
          <TriangleAlert className="mt-0.5 size-4 shrink-0" aria-hidden /> {a}
        </p>
      ))}

      {mensaje ? (
        <p
          role="status"
          className={`rounded-md px-3 py-2 text-sm ${mensaje.tipo === "ok" ? "bg-exito-fondo text-exito-texto" : "bg-peligro/15 text-peligro"}`}
        >
          {mensaje.texto}
        </p>
      ) : null}

      {/* 1. Llegadas */}
      <Bloque
        id="llegadas"
        titulo="1. Llegadas de hoy"
        Icono={PackageOpen}
        vacio="No hay lotes por ubicar ni llegadas hoy."
      >
        {regiones.map((r, i) => (
          <li
            key={r.region}
            aria-labelledby={`region-${i}`}
            className="flex flex-col gap-2 [&:not(:first-child)]:mt-3"
          >
            <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1 border-b border-borde pb-1">
              <h3
                id={`region-${i}`}
                className="text-base font-semibold text-texto"
              >
                {r.region}
                {r.cuenca ? (
                  <span className="font-normal text-texto-suave">
                    {" "}
                    · {r.cuenca}
                  </span>
                ) : null}
              </h3>
              <span className="text-sm tabular-nums text-texto-suave">
                {r.lotes.length} {r.lotes.length === 1 ? "especie" : "especies"}{" "}
                · {num(r.peces, 0)} peces
                {r.porUbicar > 0 ? ` · ${r.porUbicar} por ubicar` : ""}
              </span>
            </div>
            <ul className="flex flex-col gap-2">
              {r.lotes.map((l) => (
                <li
                  key={l.loteId}
                  className="flex flex-col gap-3 rounded-md border border-borde bg-superficie p-3"
                >
                  <div className="flex flex-wrap items-baseline justify-between gap-2">
                    <p className="text-base font-semibold text-texto">
                      {l.productoCodigo}{" "}
                      <span className="font-normal text-texto-suave">
                        {l.productoNombre}
                      </span>
                    </p>
                    <span className="text-sm tabular-nums text-texto">
                      {num(l.cantidad, 0)} peces
                    </span>
                  </div>
                  <p className="text-xs text-texto-suave">
                    {l.loteCodigo} · llegó {horaCorta(l.llegada)}
                    {l.sanosPorUbicar > 0
                      ? ` · ${num(l.sanosPorUbicar, 0)} por ubicar`
                      : ""}
                  </p>
                  {l.ubicaciones.length > 0 ? (
                    <ul className="flex flex-wrap gap-1.5 text-xs">
                      {l.ubicaciones.map((u) => (
                        <li
                          key={`${u.acuarioId}-${u.condicion}`}
                          className={`rounded-full border px-2 py-0.5 tabular-nums ${
                            u.condicion === "enfermo"
                              ? "border-peligro text-peligro"
                              : "border-borde text-texto"
                          }`}
                        >
                          {u.acuarioCodigo} · {num(u.cantidad, 0)}
                          {u.condicion === "enfermo" ? " enfermos" : ""}
                        </li>
                      ))}
                    </ul>
                  ) : null}
                  {l.sanosPorUbicar > 0 && ubicar ? (
                    <button
                      type="button"
                      disabled={pendiente}
                      className={`${botonGrande} sm:self-start`}
                      onClick={() => setRepartiendo(l)}
                    >
                      {l.ubicaciones.length > 0
                        ? "Ubicar el resto"
                        : "Ubicar o repartir"}
                    </button>
                  ) : null}
                  {Profilaxis(l)}
                </li>
              ))}
            </ul>
          </li>
        ))}
      </Bloque>

      {/* 2. Medicación */}
      <Bloque
        id="medicacion"
        titulo="2. Rutina de medicación"
        Icono={Syringe}
        vacio="Hoy no hay nada que medicar."
      >
        {dia.medicacion.map((a) => {
          const hecha = a.estado !== "pendiente";
          const atrasada = !hecha && a.fecha < dia.hoy;
          return (
            <li
              key={a.id}
              className={`flex flex-col gap-3 rounded-md border p-3 sm:flex-row sm:items-center sm:justify-between ${
                hecha
                  ? "border-borde bg-fondo-sutil"
                  : atrasada
                    ? "border-peligro bg-superficie"
                    : "border-borde bg-superficie"
              }`}
            >
              <div className="flex min-w-0 flex-col gap-1">
                <p className="text-xs text-texto-suave">
                  {a.tratamientoCodigo} · Día {a.dia}/{a.diasTotal}
                  {atrasada ? (
                    <span className="font-semibold text-peligro">
                      {" "}
                      · atrasada ({fechaCorta(a.fecha)})
                    </span>
                  ) : null}
                </p>
                <p className="text-lg font-semibold text-texto">
                  {a.acuarioCodigo}{" "}
                  <span className="font-normal">
                    ·{" "}
                    {a.accion === "medicar"
                      ? a.medicamentoNombre
                      : ACCIONES[a.accion]}
                    {a.accion === "cambio_agua" && a.porcentajeAgua
                      ? ` ${a.porcentajeAgua} %`
                      : ""}
                  </span>
                </p>
                {a.accion === "medicar" ? (
                  <p className="text-2xl font-bold tabular-nums text-texto">
                    {a.cantidadCalculada !== null ? (
                      `${num(a.cantidadCalculada)} ${unidad(a.unidad)}`
                    ) : (
                      <span className="text-base font-medium text-advertencia-texto">
                        Dosis sin calcular
                      </span>
                    )}
                  </p>
                ) : null}
                {a.accion === "medicar" && (a.kitColor || a.medidas) ? (
                  <p className="flex flex-wrap items-center gap-2 text-sm text-texto">
                    <InsigniaKit color={a.kitColor} />
                    {a.medidas ? <span>{a.medidas}</span> : null}
                  </p>
                ) : null}
                {a.nota ? (
                  <p className="text-sm text-texto-suave">{a.nota}</p>
                ) : null}
                {hecha ? (
                  <p className="flex items-center gap-1 text-sm text-texto-suave">
                    <CircleCheck
                      className="size-4 text-exito-texto"
                      aria-hidden
                    />
                    {a.estado === "aplicada" ? "Aplicado" : "No se aplicó"} por{" "}
                    {a.usuarioNombre ?? "—"} · {horaCorta(a.registradoEn)}
                  </p>
                ) : null}
              </div>
              {!hecha && operar ? (
                <div className="flex shrink-0 gap-2">
                  <button
                    type="button"
                    disabled={pendiente}
                    className={`${botonGrande} flex-1`}
                    onClick={() =>
                      correr(
                        () => aplicarAction(a.id, a.cantidadCalculada),
                        `${a.acuarioCodigo}: registrado.`,
                      )
                    }
                  >
                    {a.accion === "medicar" ? "Aplicado" : "Hecho"}
                  </button>
                  <button
                    type="button"
                    disabled={pendiente}
                    className={botonGrandeSecundario}
                    onClick={() => setOmitiendo(a)}
                  >
                    No se hizo
                  </button>
                </div>
              ) : null}
            </li>
          );
        })}
      </Bloque>

      {/* 3. Alimentación */}
      <Bloque
        id="alimentacion"
        titulo="3. Ronda de alimentación"
        Icono={Utensils}
        vacio="No hay acuarios con peces."
        resumen={rojos > 0 ? `${rojos} en ayuno obligatorio` : undefined}
      >
        {dia.alimentacion.map((r) => (
          <FilaRonda
            key={r.acuarioId}
            r={r}
            operar={operar}
            pendiente={pendiente}
            onAlimentar={(alimento, cantidad) =>
              correr(
                () => alimentarAction(r.acuarioId, alimento, cantidad),
                `${r.acuarioCodigo} alimentado.`,
              )
            }
          />
        ))}
      </Bloque>

      {/* 4. Fortalecimiento */}
      <Bloque
        id="fortalecimiento"
        titulo="4. Fortalecimiento"
        Icono={Sprout}
        vacio="Hoy no toca fortalecer ningún acuario."
      >
        {dia.fortalecimiento.map((f) => (
          <li
            key={`${f.acuarioId}-${f.planId}`}
            className={`flex flex-col gap-3 rounded-md border border-borde p-3 sm:flex-row sm:items-center sm:justify-between ${
              f.hecho || f.bloqueado ? "bg-fondo-sutil" : "bg-superficie"
            }`}
          >
            <div className="flex min-w-0 flex-col gap-1">
              <p className="text-xs text-texto-suave">
                {TIPOS_PRODUCTO[f.tipoProducto] ?? f.tipoProducto} · {f.para}
              </p>
              <p className="text-lg font-semibold text-texto">
                {f.acuarioCodigo}{" "}
                <span className="font-normal">· {f.medicamentoNombre}</span>
              </p>
              <p className="text-sm text-texto">
                {VIAS_FORTALECIMIENTO[f.via] ?? f.via}
                {f.dosis !== null
                  ? ` · ${num(f.dosis)} ${unidad(f.unidad)}`
                  : " · dosis pendiente del veterinario"}
              </p>
              {f.indicacion ? (
                <p className="text-sm text-texto-suave">{f.indicacion}</p>
              ) : null}
              {f.bloqueado ? (
                <p className="flex items-center gap-1 text-sm text-advertencia-texto">
                  <Ban className="size-4" aria-hidden /> En ayuno: hoy no va en
                  el alimento.
                </p>
              ) : null}
              {f.hecho ? (
                <p className="flex items-center gap-1 text-sm text-texto-suave">
                  <CircleCheck
                    className="size-4 text-exito-texto"
                    aria-hidden
                  />
                  Hecho por {f.usuarioNombre ?? "—"}
                </p>
              ) : null}
            </div>
            {!f.hecho && !f.bloqueado && operar ? (
              <button
                type="button"
                disabled={pendiente}
                className={botonGrande}
                onClick={() =>
                  correr(
                    () => registrarFortalecimientoAction(f.acuarioId, f.planId),
                    `${f.acuarioCodigo}: fortalecimiento registrado.`,
                  )
                }
              >
                Hecho
              </button>
            ) : null}
          </li>
        ))}
      </Bloque>

      {/* 5. Salidas */}
      <Bloque
        id="salidas"
        titulo="5. Salidas y despachos"
        Icono={Truck}
        vacio="No hay salidas reservadas para hoy ni mañana."
      >
        {dia.salidas.map((s) => (
          <li
            key={s.pedidoId}
            className="flex flex-col gap-2 rounded-md border border-borde bg-superficie p-3"
          >
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <p className="text-base font-semibold text-texto">
                {s.embarqueCodigo ?? s.pedidoCodigo}{" "}
                <span className="font-normal text-texto-suave">
                  {s.clienteNombre}
                </span>
              </p>
              <span className="flex items-center gap-1 text-sm text-texto">
                <PlaneTakeoff className="size-4" aria-hidden />{" "}
                {horaCorta(s.salida)}
              </span>
            </div>
            <ul className="flex flex-col gap-1 text-sm">
              {s.acuarios.map((a) => (
                <li
                  key={`${a.acuarioId}-${a.loteId}`}
                  className="flex justify-between gap-2 border-t border-borde pt-1"
                >
                  <span className="font-medium text-texto">
                    {a.acuarioCodigo}
                  </span>
                  <span className="text-texto-suave">{a.productoCodigo}</span>
                  <span className="tabular-nums text-texto">
                    {num(a.cantidad, 0)}
                  </span>
                </li>
              ))}
            </ul>
            <Link
              href={`/crm/pedidos?id=${s.pedidoId}`}
              className={`${botonSecundarioClass} h-12`}
            >
              Picking y despacho de {s.pedidoCodigo}
            </Link>
          </li>
        ))}
      </Bloque>

      <Dialogo
        titulo={
          repartiendo
            ? `Ubicar ${repartiendo.loteCodigo} · ${repartiendo.productoCodigo}`
            : "Ubicar"
        }
        abierto={repartiendo !== null}
        onCerrar={() => setRepartiendo(null)}
        ancho="max-w-lg"
      >
        {repartiendo ? (
          <RepartirLlegada
            key={repartiendo.loteId}
            llegada={repartiendo}
            acuarios={acuarios}
            pendiente={pendiente}
            onGuardar={(partes, muertos, causa) => {
              const l = repartiendo;
              iniciar(async () => {
                const r = await repartirLlegadaAction(
                  l.loteId,
                  partes,
                  muertos,
                  causa,
                );
                if (r.error) {
                  setMensaje({ tipo: "error", texto: r.error });
                  return;
                }
                setRepartiendo(null);
                setMensaje({ tipo: "ok", texto: `${l.loteCodigo} ubicado.` });
                router.refresh();
              });
            }}
          />
        ) : null}
      </Dialogo>

      <Dialogo
        titulo={`No se hizo: ${omitiendo?.acuarioCodigo ?? ""}`}
        abierto={omitiendo !== null}
        onCerrar={() => setOmitiendo(null)}
        ancho="max-w-md"
      >
        {omitiendo ? (
          <OmitirForm
            pendiente={pendiente}
            onEnviar={(nota) => {
              const a = omitiendo;
              setOmitiendo(null);
              correr(
                () => omitirAction(a.id, nota),
                `${a.acuarioCodigo}: registrado como no hecho.`,
              );
            }}
          />
        ) : null}
      </Dialogo>
    </div>
  );
}

function Bloque({
  id,
  titulo,
  Icono,
  vacio,
  resumen,
  children,
}: {
  id: string;
  titulo: string;
  Icono: typeof Syringe;
  vacio: string;
  resumen?: string;
  children: React.ReactNode[];
}) {
  return (
    <section
      id={id}
      aria-labelledby={`${id}-titulo`}
      className="flex scroll-mt-20 flex-col gap-3"
    >
      <div className="flex items-baseline justify-between gap-2">
        <h2
          id={`${id}-titulo`}
          className="flex items-center gap-2 text-base font-semibold text-texto"
        >
          <Icono className="size-5" aria-hidden /> {titulo}
        </h2>
        {resumen ? (
          <span className="text-sm font-medium text-peligro">{resumen}</span>
        ) : null}
      </div>
      {children.length === 0 ? (
        <p className="rounded-md border border-dashed border-borde px-3 py-6 text-center text-sm text-texto-suave">
          {vacio}
        </p>
      ) : (
        <ul className="flex flex-col gap-2">{children}</ul>
      )}
    </section>
  );
}

function FilaRonda({
  r,
  operar,
  pendiente,
  onAlimentar,
}: {
  r: Ronda;
  operar: boolean;
  pendiente: boolean;
  onAlimentar: (alimento: string | null, cantidad: number | null) => void;
}) {
  const vecesDia = Math.max(0, ...r.raciones.map((x) => x.vecesDia));
  const primera = r.raciones[0];
  return (
    <li
      className={`flex flex-col gap-2 rounded-md border-2 p-3 sm:flex-row sm:items-center sm:justify-between ${
        r.alimentar
          ? "border-exito-texto/40 bg-exito-fondo/40"
          : "border-peligro bg-peligro/10"
      }`}
    >
      <div className="flex min-w-0 items-start gap-3">
        {r.alimentar ? (
          <CircleCheck
            className="mt-0.5 size-7 shrink-0 text-exito-texto"
            aria-label="Alimentar"
          />
        ) : (
          <Ban
            className="mt-0.5 size-7 shrink-0 text-peligro"
            aria-label="No alimentar"
          />
        )}
        <div className="flex min-w-0 flex-col gap-1">
          <p className="text-lg font-semibold text-texto">
            {r.acuarioCodigo}{" "}
            <span className="text-sm font-normal text-texto-suave">
              · {num(r.peces, 0)} peces
            </span>
          </p>
          {r.alimentar ? (
            <>
              {r.raciones.map((x) => (
                <p
                  key={`${x.productoCodigo}-${x.alimento}`}
                  className="text-sm text-texto"
                >
                  <span className="font-semibold tabular-nums">
                    {num(x.cantidadToma)} {unidad(x.unidad)}
                  </span>{" "}
                  {x.alimento} · {x.vecesDia} vez{x.vecesDia === 1 ? "" : "es"}{" "}
                  al día{" "}
                  <span className="text-texto-suave">({x.productoCodigo})</span>
                </p>
              ))}
              {r.alimentoMedicado ? (
                <p className="text-sm font-medium text-advertencia-texto">
                  Usar alimento medicado
                </p>
              ) : null}
              {r.sinDieta ? (
                <p className="text-sm text-texto-suave">
                  Sin dieta definida para alguna especie: revisa Alimentos y
                  dietas.
                </p>
              ) : null}
              {r.tomasHoy > 0 ? (
                <p className="text-xs text-texto-suave">
                  <Droplets className="mr-1 inline size-3" aria-hidden />
                  Hoy: {r.tomasHoy}
                  {vecesDia ? ` de ${vecesDia}` : ""} · última{" "}
                  {horaCorta(r.ultimaToma)}
                </p>
              ) : null}
            </>
          ) : (
            <>
              <p className="text-base font-bold tracking-wide text-peligro">
                NO ALIMENTAR
              </p>
              <p className="text-sm text-texto">
                {r.motivos.map((m) => MOTIVOS_AYUNO[m] ?? m).join(" · ")}
              </p>
              {r.detalleMotivo ? (
                <p className="text-xs text-texto-suave">{r.detalleMotivo}</p>
              ) : null}
            </>
          )}
        </div>
      </div>
      {r.alimentar && operar ? (
        <button
          type="button"
          disabled={pendiente}
          className={botonGrande}
          onClick={() =>
            onAlimentar(
              primera?.alimentoId ?? null,
              primera ? primera.cantidadToma : null,
            )
          }
        >
          Alimentado
        </button>
      ) : null}
    </li>
  );
}

type Parte = {
  clave: number;
  acuarioId: string;
  cantidad: string;
  condicion: "sano" | "enfermo";
};

/**
 * Reparte lo sano por ubicar de un lote: varios acuarios (sanos o enfermos, p. ej. a un acuario hospital) y los muertos
 * con su causa. Lo que no se reparte sigue por ubicar.
 */
function RepartirLlegada({
  llegada,
  acuarios,
  pendiente,
  onGuardar,
}: {
  llegada: Llegada;
  acuarios: AcuarioOpcion[];
  pendiente: boolean;
  onGuardar: (
    partes: {
      acuarioId: string;
      cantidad: number;
      condicion: "sano" | "enfermo";
    }[],
    muertos: number,
    causa: string,
  ) => void;
}) {
  const total = llegada.sanosPorUbicar;
  const [partes, setPartes] = useState<Parte[]>([
    { clave: 0, acuarioId: "", cantidad: String(total), condicion: "sano" },
  ]);
  const [muertos, setMuertos] = useState("");
  const [causa, setCausa] = useState("");
  const [error, setError] = useState<string | null>(null);

  const entero = (v: string) =>
    /^\d+$/.test(v.trim()) ? Number(v.trim()) : NaN;
  const usados =
    partes.reduce((s, p) => s + (entero(p.cantidad) || 0), 0) +
    (entero(muertos) || 0);
  const quedan = total - usados;
  const opciones = acuarios.map((a) => ({
    id: a.id,
    nombre: a.litros ? `${a.codigo} · ${num(a.litros, 0)} L` : a.codigo,
  }));
  const cambiar = (clave: number, cambio: Partial<Parte>) =>
    setPartes((ps) =>
      ps.map((p) => (p.clave === clave ? { ...p, ...cambio } : p)),
    );

  const guardar = () => {
    const llenas = partes.filter((p) => p.acuarioId || p.cantidad.trim());
    for (const p of llenas) {
      if (!p.acuarioId)
        return setError("Elige el acuario de cada fila (o borra la fila).");
      const n = entero(p.cantidad);
      if (!(n > 0))
        return setError("Cada acuario lleva una cantidad mayor que cero.");
    }
    const m = muertos.trim() ? entero(muertos) : 0;
    if (Number.isNaN(m) || m < 0)
      return setError("Los muertos deben ser un número entero.");
    if (llenas.length === 0 && m === 0)
      return setError("Indica al menos un acuario o los muertos.");
    if (quedan < 0) return setError(`Solo hay ${num(total, 0)} por ubicar.`);
    setError(null);
    onGuardar(
      llenas.map((p) => ({
        acuarioId: p.acuarioId,
        cantidad: entero(p.cantidad),
        condicion: p.condicion,
      })),
      m,
      causa,
    );
  };

  return (
    <form
      className="flex flex-col gap-6"
      onSubmit={(e) => {
        e.preventDefault();
        guardar();
      }}
    >
      <p className="text-sm text-texto-suave">
        {llegada.productoNombre} ·{" "}
        <strong className="text-texto">{num(total, 0)}</strong> sanos por
        ubicar. Reparte en uno o varios acuarios; lo que no repartas sigue por
        ubicar.
      </p>

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-2 text-sm font-semibold text-texto">
          Acuarios
        </legend>
        {partes.map((p, i) => (
          <div
            key={p.clave}
            className="flex flex-col gap-2 rounded-md border border-borde p-3"
          >
            <SelectorBuscable
              etiqueta={`Acuario ${i + 1}`}
              opciones={opciones}
              valor={p.acuarioId}
              onChange={(v) => cambiar(p.clave, { acuarioId: v })}
              placeholder="Escribe para buscar…"
            />
            <div className="flex flex-wrap items-center gap-2">
              <input
                type="text"
                inputMode="numeric"
                aria-label={`Cantidad del acuario ${i + 1}`}
                className={`${inputClass} h-12 w-28 tabular-nums`}
                value={p.cantidad}
                onChange={(e) => cambiar(p.clave, { cantidad: e.target.value })}
                placeholder="Cantidad"
              />
              <div
                role="radiogroup"
                aria-label={`Condición del acuario ${i + 1}`}
                className="flex overflow-hidden rounded-md border border-borde"
              >
                {(["sano", "enfermo"] as const).map((c) => (
                  <button
                    key={c}
                    type="button"
                    role="radio"
                    aria-checked={p.condicion === c}
                    onClick={() => cambiar(p.clave, { condicion: c })}
                    className={`h-12 px-3 text-sm ${
                      p.condicion === c
                        ? c === "enfermo"
                          ? "bg-peligro text-peligro-texto"
                          : "bg-acento text-acento-texto"
                        : "bg-superficie text-texto-suave"
                    }`}
                  >
                    {c === "sano" ? "Sanos" : "Enfermos"}
                  </button>
                ))}
              </div>
              {partes.length > 1 ? (
                <button
                  type="button"
                  className={`${botonSecundarioClass} h-12`}
                  aria-label={`Quitar el acuario ${i + 1}`}
                  onClick={() =>
                    setPartes((ps) => ps.filter((x) => x.clave !== p.clave))
                  }
                >
                  Quitar
                </button>
              ) : null}
            </div>
          </div>
        ))}
        <button
          type="button"
          className={`${botonSecundarioClass} h-12 self-start`}
          onClick={() =>
            setPartes((ps) => [
              ...ps,
              {
                clave: Math.max(...ps.map((x) => x.clave)) + 1,
                acuarioId: "",
                cantidad: quedan > 0 ? String(quedan) : "",
                condicion: "sano",
              },
            ])
          }
        >
          + Otro acuario
        </button>
      </fieldset>

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-2 text-sm font-semibold text-texto">
          Muertos
        </legend>
        <Campo label="Cantidad" htmlFor="muertos-llegada">
          <input
            id="muertos-llegada"
            type="text"
            inputMode="numeric"
            className={`${inputClass} h-12 w-28 tabular-nums`}
            value={muertos}
            onChange={(e) => setMuertos(e.target.value)}
            placeholder="0"
          />
        </Campo>
        {entero(muertos) > 0 ? (
          <Campo label="Causa" htmlFor="causa-llegada">
            <SelectorMaestro
              id="causa-llegada"
              clave="causas-mortalidad"
              valor={causa}
              onChange={setCausa}
              vacio="Sin causa identificada"
              placeholder="Escribe la causa…"
            />
          </Campo>
        ) : null}
      </fieldset>

      <p
        role="status"
        className={`rounded-md px-3 py-2 text-sm tabular-nums ${
          quedan < 0
            ? "bg-peligro/15 text-peligro"
            : "bg-fondo-sutil text-texto"
        }`}
      >
        {quedan < 0
          ? `Te pasaste por ${num(-quedan, 0)}: solo hay ${num(total, 0)} por ubicar.`
          : quedan === 0
            ? "Todo el lote queda repartido."
            : `Quedan ${num(quedan, 0)} por ubicar.`}
      </p>
      {error ? (
        <p role="alert" className="text-sm text-peligro">
          {error}
        </p>
      ) : null}
      <button
        type="submit"
        disabled={pendiente || quedan < 0}
        className={botonGrande}
      >
        Guardar
      </button>
    </form>
  );
}

function OmitirForm({
  pendiente,
  onEnviar,
}: {
  pendiente: boolean;
  onEnviar: (nota: string) => void;
}) {
  const [nota, setNota] = useState("");
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        if (nota.trim()) onEnviar(nota.trim());
      }}
    >
      <Campo label="¿Por qué no se hizo?" htmlFor="nota-omitir">
        <textarea
          id="nota-omitir"
          className={textareaClass}
          value={nota}
          onChange={(e) => setNota(e.target.value)}
          maxLength={500}
          required
        />
      </Campo>
      <button
        type="submit"
        disabled={pendiente || !nota.trim()}
        className={botonPrimarioClass}
      >
        Registrar
      </button>
    </form>
  );
}
