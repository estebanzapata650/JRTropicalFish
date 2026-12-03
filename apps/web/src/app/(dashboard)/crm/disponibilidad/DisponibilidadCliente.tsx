"use client";

import { useRouter } from "next/navigation";
import { useMemo, useState, useTransition } from "react";
import { Download, FileText, Mail, Search } from "lucide-react";
import { Dialogo } from "@/components/Dialogo";
import { Campo, EncabezadoTabla, TablaResponsive } from "@/components/campos";
import { PageHeader } from "@/components/PageHeader";
import { SelectorBuscable, coincide } from "@/components/SelectorBuscable";
import { ETAPAS, type Comercial, type ListadoDisponibilidad } from "@/lib/crm";
import { botonPrimarioClass, botonSecundarioClass, casillaClass, inputClass, selectClass, textareaClass } from "@/lib/estilos";
import { enviarDisponibilidadAction, guardarCotizacionAction } from "../actions";
import { SelectorModo } from "../cotizaciones/CotizacionesCliente";
import {
  CamposNuevaOportunidad,
  NUEVA_OPORTUNIDAD_VACIA,
  nuevaOportunidadApi,
  nuevaOportunidadLista,
  type DatosNuevaOportunidad,
} from "../cotizaciones/NuevaOportunidad";

/** Para crear la oportunidad junto con la cotización. */
type AsignacionComercial = { comerciales: Comercial[]; puedeAsignar: boolean; comercialObligatorio: boolean };

type ClienteOpcion = { id: string; nombre: string; email: string | null };
type OportunidadOpcion = { id: string; codigo: string; clienteId: string; moneda: string; etapa: string };

const entero = (n: number) => (n > 0 ? n.toLocaleString("es-CO") : "—");

/**
 * Listado de disponibilidad: lo que se le puede ofrecer al cliente (bodega libre + proveedores por confirmar) con los
 * precios de su lista. Se envía por correo (PDF y Excel) y con las especies marcadas se arma la cotización.
 */
export function DisponibilidadCliente({
  listado,
  listas,
  clientes,
  oportunidades,
  puedeVender,
  asignacion,
}: {
  listado: ListadoDisponibilidad;
  listas: { id: string; nombre: string; moneda: string }[];
  clientes: ClienteOpcion[];
  oportunidades: OportunidadOpcion[];
  puedeVender: boolean;
  asignacion: AsignacionComercial;
}) {
  const router = useRouter();
  const [cargando, iniciar] = useTransition();
  const [busqueda, setBusqueda] = useState("");
  const [soloBodega, setSoloBodega] = useState(false);
  const [marcadas, setMarcadas] = useState<Set<string>>(new Set());
  const [dialogo, setDialogo] = useState<"enviar" | "cotizar" | null>(null);
  const filas = useMemo(
    () =>
      listado.filas.filter(
        (f) =>
          (!soloBodega || f.libre > 0) &&
          coincide({ id: f.productoId, nombre: `${f.productoCodigo} ${f.nombreEspanol ?? ""} ${f.nombreCientifico}`, detalle: `${f.nombreComun ?? ""} ${f.grupoNombre}` }, busqueda),
      ),
    [listado.filas, soloBodega, busqueda],
  );
  const ir = (cambio: { clienteId?: string; listaId?: string }) => {
    const p = new URLSearchParams();
    const clienteId = cambio.clienteId ?? listado.clienteId ?? "";
    const listaId = "listaId" in cambio ? cambio.listaId : cambio.clienteId !== undefined ? "" : listado.listaPreciosId;
    if (clienteId) p.set("clienteId", clienteId);
    if (listaId) p.set("listaId", listaId);
    iniciar(() => router.push(`/crm/disponibilidad${p.size ? `?${p}` : ""}`));
  };
  const consulta = new URLSearchParams({ ...(listado.clienteId ? { clienteId: listado.clienteId } : {}), listaId: listado.listaPreciosId }).toString();
  const todasMarcadas = filas.length > 0 && filas.every((f) => marcadas.has(f.productoId));

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Disponibilidad"
        descripcion="Lo que se le puede ofrecer al cliente: lo libre en bodega más lo que ofrecen los proveedores (por confirmar)."
        acciones={
          <div className="flex flex-wrap gap-2">
            <a href={`/archivos/crm/disponibilidad/pdf?${consulta}`} target="_blank" rel="noreferrer" className={`${botonSecundarioClass} gap-2`}>
              <FileText className="size-4" aria-hidden /> PDF
            </a>
            <a href={`/archivos/crm/disponibilidad/excel?${consulta}&descargar=1`} className={`${botonSecundarioClass} gap-2`}>
              <Download className="size-4" aria-hidden /> Excel
            </a>
            {puedeVender && listado.clienteId ? (
              <button type="button" onClick={() => setDialogo("enviar")} className={`${botonPrimarioClass} gap-2`}>
                <Mail className="size-4" aria-hidden /> Enviar al cliente
              </button>
            ) : null}
          </div>
        }
      />

      <div className="grid grid-cols-1 gap-3 md:grid-cols-3">
        <Campo label="Cliente" htmlFor="disp-cliente" hint="Con cliente, el listado sale en su idioma y con su lista de precios.">
          <SelectorBuscable
            id="disp-cliente"
            opciones={clientes}
            valor={listado.clienteId ?? ""}
            onChange={(id) => ir({ clienteId: id })}
            vacio="Sin cliente"
            disabled={cargando}
            placeholder="Escribe el nombre o las iniciales…"
          />
        </Campo>
        <Campo label="Lista de precios" htmlFor="disp-lista">
          <select id="disp-lista" value={listado.listaPreciosId} onChange={(e) => ir({ listaId: e.target.value })} disabled={cargando} className={selectClass}>
            {listas.map((l) => (
              <option key={l.id} value={l.id}>
                {l.nombre} ({l.moneda})
              </option>
            ))}
          </select>
        </Campo>
        <Campo label="Buscar" htmlFor="disp-buscar">
          <div className="relative">
            <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-texto-tenue" aria-hidden />
            <input id="disp-buscar" value={busqueda} onChange={(e) => setBusqueda(e.target.value)} placeholder="Código, nombre o grupo…" className={`${inputClass} pl-9`} />
          </div>
        </Campo>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <label className="flex min-h-11 items-center gap-2 text-sm text-texto">
          <input type="checkbox" className={casillaClass} checked={soloBodega} onChange={(e) => setSoloBodega(e.target.checked)} />
          Solo lo que hay en bodega
        </label>
        {puedeVender ? (
          <button
            type="button"
            disabled={marcadas.size === 0}
            onClick={() => setDialogo("cotizar")}
            className={`${botonPrimarioClass} w-full sm:w-auto`}
          >
            Cotizar las marcadas ({marcadas.size})
          </button>
        ) : null}
      </div>
      <p className="text-sm text-texto-suave">
        {filas.length} especies · precios de {listado.listaNombre} ({listado.moneda}). «En bodega» ya descuenta lo comprometido en pedidos confirmados.
      </p>

      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr className="text-texto-suave">
            {puedeVender ? (
              <th className="w-10 px-3 py-2">
                <input
                  type="checkbox"
                  aria-label="Marcar todas"
                  className={casillaClass}
                  checked={todasMarcadas}
                  onChange={(e) => setMarcadas(e.target.checked ? new Set(filas.map((f) => f.productoId)) : new Set())}
                />
              </th>
            ) : null}
            <th className="px-3 py-2 font-medium">Especie</th>
            <th className="px-3 py-2 text-right font-medium">En bodega</th>
            <th className="hidden px-3 py-2 text-right font-medium sm:table-cell">Por confirmar</th>
            <th className="px-3 py-2 text-right font-medium">Precio</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {filas.map((f) => (
            <tr key={f.productoId} className="border-b border-borde align-top last:border-0">
              {puedeVender ? (
                <td className="px-3 py-2">
                  <input
                    type="checkbox"
                    aria-label={`Marcar ${f.productoCodigo}`}
                    className={casillaClass}
                    checked={marcadas.has(f.productoId)}
                    onChange={(e) => {
                      const s = new Set(marcadas);
                      if (e.target.checked) s.add(f.productoId);
                      else s.delete(f.productoId);
                      setMarcadas(s);
                    }}
                  />
                </td>
              ) : null}
              <td className="px-3 py-2">
                <span className="mr-1 font-mono text-xs text-texto-suave">{f.productoCodigo}</span>
                <span className="text-texto">{f.nombreEspanol ?? f.nombreComun ?? f.nombreCientifico}</span>
                {f.talla ? <span className="ml-1 text-xs whitespace-nowrap text-texto-suave">{f.talla}</span> : null}
                <span className="block text-xs text-texto-suave italic">{f.nombreCientifico}</span>
                <span className="block text-xs text-texto-suave sm:hidden">Por confirmar: {entero(f.proveedores)}</span>
              </td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">{entero(f.libre)}</td>
              <td className="hidden px-3 py-2 text-right tabular-nums text-texto-suave sm:table-cell">{entero(f.proveedores)}</td>
              <td className="px-3 py-2 text-right whitespace-nowrap tabular-nums text-texto">
                {f.precio != null ? f.precio.toLocaleString("es-CO", { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : "—"}
              </td>
            </tr>
          ))}
          {filas.length === 0 ? (
            <tr>
              <td colSpan={5} className="px-3 py-8 text-center text-texto-suave">
                No hay especies disponibles con ese filtro.
              </td>
            </tr>
          ) : null}
        </tbody>
      </TablaResponsive>

      <Dialogo titulo="Enviar el listado al cliente" abierto={dialogo === "enviar"} onCerrar={() => setDialogo(null)}>
        {dialogo === "enviar" ? (
          <FormEnviar
            listado={listado}
            email={clientes.find((c) => c.id === listado.clienteId)?.email ?? ""}
            oportunidades={oportunidades.filter((o) => o.clienteId === listado.clienteId)}
            onListo={() => setDialogo(null)}
          />
        ) : null}
      </Dialogo>
      <Dialogo titulo={`Cotizar ${marcadas.size} especies`} abierto={dialogo === "cotizar"} onCerrar={() => setDialogo(null)}>
        {dialogo === "cotizar" ? (
          <FormCotizar
            listado={listado}
            marcadas={listado.filas.filter((f) => marcadas.has(f.productoId))}
            oportunidades={oportunidades.filter((o) => !listado.clienteId || o.clienteId === listado.clienteId)}
            clientes={clientes}
            asignacion={asignacion}
          />
        ) : null}
      </Dialogo>
    </div>
  );
}

function FormEnviar({
  listado,
  email,
  oportunidades,
  onListo,
}: {
  listado: ListadoDisponibilidad;
  email: string;
  oportunidades: OportunidadOpcion[];
  onListo: () => void;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [para, setPara] = useState(email);
  const [mensaje, setMensaje] = useState("");
  const [oportunidad, setOportunidad] = useState(oportunidades.length === 1 ? oportunidades[0].id : "");
  const [resultado, setResultado] = useState<{ texto: string; error: boolean } | null>(null);
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        iniciar(async () => {
          const r = await enviarDisponibilidadAction({
            clienteId: listado.clienteId,
            listaPreciosId: listado.listaPreciosId,
            oportunidadId: oportunidad || null,
            para,
            mensaje: mensaje || null,
          });
          setResultado(r.error ? { texto: r.error, error: true } : { texto: r.datos?.mensaje ?? "Enviado.", error: false });
          if (!r.error) router.refresh();
        });
      }}
    >
      <p className="text-sm text-texto-suave">Se envía el PDF y el Excel con la lista {listado.listaNombre}.</p>
      <Campo label="Correo" htmlFor="env-para">
        <input id="env-para" type="email" required value={para} onChange={(e) => setPara(e.target.value)} className={inputClass} />
      </Campo>
      {oportunidades.length > 0 ? (
        <Campo label="Oportunidad (opcional)" htmlFor="env-oportunidad" hint="Si estaba en prospección, avanza a «Stocklist».">
          <select id="env-oportunidad" value={oportunidad} onChange={(e) => setOportunidad(e.target.value)} className={selectClass}>
            <option value="">Ninguna</option>
            {oportunidades.map((o) => (
              <option key={o.id} value={o.id}>
                {o.codigo} · {ETAPAS[o.etapa]}
              </option>
            ))}
          </select>
        </Campo>
      ) : null}
      <Campo label="Mensaje (opcional)" htmlFor="env-mensaje" hint="Vacío = un texto de saludo en el idioma del cliente.">
        <textarea id="env-mensaje" value={mensaje} onChange={(e) => setMensaje(e.target.value)} maxLength={2000} className={textareaClass} />
      </Campo>
      {resultado ? (
        <p role="status" className={`rounded-md px-3 py-2 text-sm ${resultado.error ? "bg-peligro/15 text-peligro" : "bg-exito-fondo text-exito-texto"}`}>
          {resultado.texto}
        </p>
      ) : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" onClick={onListo} className={botonSecundarioClass}>
          Cerrar
        </button>
        <button type="submit" disabled={pendiente} className={botonPrimarioClass}>
          {pendiente ? "Enviando…" : "Enviar"}
        </button>
      </div>
    </form>
  );
}

function FormCotizar({
  listado,
  marcadas,
  oportunidades,
  clientes,
  asignacion,
}: {
  listado: ListadoDisponibilidad;
  marcadas: ListadoDisponibilidad["filas"];
  oportunidades: OportunidadOpcion[];
  clientes: ClienteOpcion[];
  asignacion: AsignacionComercial;
}) {
  const router = useRouter();
  const [pendiente, iniciar] = useTransition();
  const [modo, setModo] = useState<"abierta" | "nueva">(oportunidades.length > 0 ? "abierta" : "nueva");
  const [oportunidad, setOportunidad] = useState(oportunidades.length === 1 ? oportunidades[0].id : "");
  // La oportunidad nueva toma el cliente del listado y su moneda (USD = exportación).
  const [nueva, setNueva] = useState<DatosNuevaOportunidad>({
    ...NUEVA_OPORTUNIDAD_VACIA,
    clienteId: listado.clienteId ?? "",
    moneda: listado.moneda,
    tipoVenta: listado.moneda === "USD" ? "exportacion" : "nacional",
  });
  const [error, setError] = useState<string | null>(null);
  const elegida = modo === "abierta" ? oportunidades.find((o) => o.id === oportunidad) : { moneda: nueva.moneda };
  const listaOtraMoneda = elegida && elegida.moneda !== listado.moneda;
  const lista = modo === "abierta" ? !!oportunidad : nuevaOportunidadLista(nueva, asignacion.comercialObligatorio);
  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault();
        iniciar(async () => {
          const r = await guardarCotizacionAction(null, {
            oportunidadId: modo === "abierta" ? oportunidad : "00000000-0000-0000-0000-000000000000",
            nuevaOportunidad: modo === "nueva" ? nuevaOportunidadApi(nueva) : null,
            listaPreciosId: listaOtraMoneda ? null : listado.listaPreciosId,
            validaHasta: null,
            notas: null,
            // Cantidad inicial: una bolsa (lo que dice el catálogo); se ajusta en la cotización.
            lineas: marcadas.map((f) => ({ productoId: f.productoId, cantidad: f.bolsaMax ?? f.bolsaMin ?? 1, precio: null, nota: null })),
          });
          if (r.error) setError(r.error);
          else router.push(`/crm/cotizaciones/${(r.datos as { id: string }).id}`);
        });
      }}
    >
      <SelectorModo modo={modo} onChange={setModo} />
      {modo === "nueva" ? (
        <CamposNuevaOportunidad
          valor={nueva}
          onChange={setNueva}
          clientes={clientes.map((c) => ({ id: c.id, nombre: c.nombre }))}
          comerciales={asignacion.comerciales}
          puedeAsignar={asignacion.puedeAsignar}
          comercialObligatorio={asignacion.comercialObligatorio}
          abiertas={oportunidades}
          clienteFijo={!!listado.clienteId}
        />
      ) : oportunidades.length === 0 ? (
        <p className="text-sm text-texto-suave">
          {listado.clienteId ? "Este cliente no tiene oportunidades abiertas: usa «Nueva oportunidad»." : "No hay oportunidades abiertas: usa «Nueva oportunidad»."}
        </p>
      ) : (
        <Campo label="Oportunidad" htmlFor="cot-oportunidad">
          <select id="cot-oportunidad" required value={oportunidad} onChange={(e) => setOportunidad(e.target.value)} className={selectClass}>
            <option value="">Elige la oportunidad…</option>
            {oportunidades.map((o) => (
              <option key={o.id} value={o.id}>
                {o.codigo} · {ETAPAS[o.etapa]} · {o.moneda}
              </option>
            ))}
          </select>
        </Campo>
      )}
      <p className="text-sm text-texto-suave">
        Cada especie entra con una bolsa (los peces por bolsa del catálogo) y el precio de la lista
        {listaOtraMoneda ? ` de la moneda de la oportunidad (${elegida?.moneda})` : ` ${listado.listaNombre}`}. Ajusta cantidades y precios en la cotización.
      </p>
      {error ? <p className="rounded-md bg-peligro/15 px-3 py-2 text-sm text-peligro">{error}</p> : null}
      <button type="submit" disabled={pendiente || !lista} className={`${botonPrimarioClass} w-full sm:w-fit sm:self-end`}>
        {pendiente ? "Creando…" : "Crear cotización"}
      </button>
    </form>
  );
}
