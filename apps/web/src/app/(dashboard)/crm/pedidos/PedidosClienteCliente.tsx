"use client";

import { useMemo, useState, useTransition } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { FileCheck, History, Lock, Plus, Search, Truck } from "lucide-react";
import { DialogoMotivo } from "@/components/DialogoMotivo";
import { Dialogo } from "@/components/Dialogo";
import { HistorialRemoto } from "@/components/HistorialCambios";
import { SelectorBuscable } from "@/components/SelectorBuscable";
import { PageHeader } from "@/components/PageHeader";
import {
  Campo,
  CampoAncho,
  EncabezadoTabla,
  Etiqueta,
  RejillaCampos,
  TablaResponsive,
} from "@/components/campos";
import {
  ACCIONES_PEDIDO_CLIENTE,
  ESTADOS_PEDIDO_CLIENTE,
  pct,
  piezas,
  tonoPedidoCliente,
  type Existencia,
  type PedidoCliente,
  type PedidoClienteDetalle,
  type ProductoOpcion,
} from "@/lib/inventario";
import {
  botonPrimarioClass,
  botonSecundarioClass,
  inputClass,
  selectClass,
  textareaClass,
} from "@/lib/estilos";
import { dinero, fecha } from "@/lib/formato";
import {
  EditorLineas,
  aNumero,
  nuevaLinea,
  type LineaEditable,
} from "../../inventario/comun";
import {
  cambiarEstadoPedidoClienteAction,
  despacharPedidoAction,
  guardarPedidoClienteAction,
} from "../../inventario/actions";
import { useDetalle } from "../../compras/useDetalle";
import { fijarReservaAction } from "../../sanidad/actions";
import type { Reserva } from "@/lib/sanidad";
import type { CotizacionDetalle } from "@/lib/crm";
import type { AdicionEmbarque } from "@/lib/exportaciones";

type Opcion = { id: string; nombre: string };
type ListaRef = { id: string; nombre: string; moneda: string };
/** `moneda`: la de sus pedidos sueltos (Colombia = COP, los demás = USD), igual que en la base. */
type OpcionCliente = Opcion & { moneda: string };
export type VentaOrigen = {
  id: string;
  codigo: string;
  clienteNombre: string;
  comercialNombre: string;
  ciudad: string | null;
  moneda: string;
};
type Vista =
  | { tipo: "detalle"; id: string }
  | { tipo: "editar"; detalle: PedidoClienteDetalle | null }
  | { tipo: "despachar"; detalle: PedidoClienteDetalle }
  | { tipo: "historial"; pedido: PedidoCliente };

const ETIQUETAS_HISTORIAL: Record<string, string> = {
  Cliente: "Cliente",
  Comercial: "Comercial",
  Venta: "Venta",
  Fecha: "Fecha",
  Ciudad: "Ciudad",
  Estado: "Estado",
  Observaciones: "Observaciones",
  Lineas: "Especies",
};

/** Pedidos de clientes: los arma el comercial (desde su venta o suelto) y bodega los despacha. */
export function PedidosClienteCliente({
  pedidos,
  productos,
  listas,
  clientes,
  comerciales,
  abrirId,
  ventaOrigen,
  puedeGestionar,
  puedeDespachar,
  puedeAsignar,
}: {
  pedidos: PedidoCliente[];
  productos: ProductoOpcion[];
  listas: ListaRef[];
  clientes: OpcionCliente[];
  comerciales: Opcion[];
  abrirId: string | null;
  ventaOrigen: VentaOrigen | null;
  puedeGestionar: boolean;
  puedeDespachar: boolean;
  puedeAsignar: boolean;
}) {
  const router = useRouter();
  const [busqueda, setBusqueda] = useState("");
  const [estado, setEstado] = useState("activos");
  const [vista, setVista] = useState<Vista | null>(
    abrirId
      ? { tipo: "detalle", id: abrirId }
      : ventaOrigen && puedeGestionar
        ? { tipo: "editar", detalle: null }
        : null,
  );
  const [desdeVenta, setDesdeVenta] = useState<VentaOrigen | null>(ventaOrigen);
  const [version, setVersion] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [procesando, iniciar] = useTransition();

  const visibles = useMemo(() => {
    const t = busqueda.trim().toLowerCase();
    return pedidos.filter(
      (p) =>
        (estado === "todos" ||
          (estado === "activos"
            ? !["despachado", "cancelado"].includes(p.estado)
            : p.estado === estado)) &&
        (!t ||
          [p.codigo, p.clienteNombre, p.comercialNombre, p.ventaCodigo].some(
            (v) => v?.toLowerCase().includes(t),
          )),
    );
  }, [pedidos, busqueda, estado]);

  const cerrar = () => {
    setVista(null);
    setDesdeVenta(null);
    setError(null);
  };

  const ejecutar = (fn: () => Promise<{ error?: string }>, idTras: string) =>
    iniciar(async () => {
      const r = await fn();
      if (r.error) {
        setError(r.error);
        return;
      }
      setError(null);
      setVersion((v) => v + 1);
      setVista({ tipo: "detalle", id: idTras });
      router.refresh();
    });

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        titulo="Pedidos de clientes"
        descripcion="Lo que cada cliente pidió, lo despachado desde bodega y lo pendiente."
        acciones={
          puedeGestionar ? (
            <button
              type="button"
              onClick={() => setVista({ tipo: "editar", detalle: null })}
              className={`${botonPrimarioClass} gap-2`}
            >
              <Plus className="size-4" aria-hidden /> Pedido suelto
            </button>
          ) : null
        }
      />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-[1fr_auto]">
        <label className="relative">
          <span className="sr-only">Buscar pedido</span>
          <Search
            className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-texto-tenue"
            aria-hidden
          />
          <input
            value={busqueda}
            onChange={(e) => setBusqueda(e.target.value)}
            placeholder="Código, cliente, comercial o venta…"
            className={`${inputClass} pl-9`}
          />
        </label>
        <select
          aria-label="Estado"
          value={estado}
          onChange={(e) => setEstado(e.target.value)}
          className={`${selectClass} sm:w-52`}
        >
          <option value="activos">Sin despachar</option>
          <option value="todos">Todos</option>
          {Object.entries(ESTADOS_PEDIDO_CLIENTE).map(([v, t]) => (
            <option key={v} value={v}>
              {t}
            </option>
          ))}
        </select>
      </div>

      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr className="text-texto-suave">
            <th className="px-4 py-3 font-medium">Pedido</th>
            <th className="hidden px-4 py-3 font-medium md:table-cell">
              Fecha · comercial
            </th>
            <th className="px-4 py-3 text-right font-medium">Despachado</th>
            <th className="px-4 py-3 font-medium">Estado</th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {visibles.map((p) => (
            <tr
              key={p.id}
              onClick={(ev) => {
                if (!(ev.target as HTMLElement).closest("a,button")) setVista({ tipo: "detalle", id: p.id });
              }}
              className="cursor-pointer border-b border-borde last:border-0 hover:bg-acento-suave"
            >
              <td className="px-4 py-3">
                <button
                  type="button"
                  onClick={() => setVista({ tipo: "detalle", id: p.id })}
                  className="text-left font-medium whitespace-nowrap text-acento hover:underline"
                >
                  {p.codigo}
                </button>
                <p className="text-sm text-texto">{p.clienteNombre}</p>
                {p.ventaCodigo ? (
                  <p className="text-xs text-texto-suave">
                    Venta {p.ventaCodigo}
                  </p>
                ) : null}
              </td>
              <td className="hidden px-4 py-3 whitespace-nowrap text-texto md:table-cell">
                {fecha(p.fecha)}
                <p className="text-xs text-texto-suave">{p.comercialNombre}</p>
              </td>
              <td className="px-4 py-3 text-right whitespace-nowrap tabular-nums text-texto">
                {piezas(p.despachadas)} / {piezas(p.unidades)}
                <p className="text-xs text-texto-suave">
                  {pct(p.cumplimiento)}
                </p>
              </td>
              <td className="px-4 py-3">
                <Etiqueta
                  texto={ESTADOS_PEDIDO_CLIENTE[p.estado]}
                  tono={tonoPedidoCliente(p.estado)}
                />
              </td>
            </tr>
          ))}
          {visibles.length === 0 ? (
            <tr>
              <td
                colSpan={4}
                className="px-4 py-8 text-center text-texto-suave"
              >
                {pedidos.length === 0
                  ? "Aún no hay pedidos de clientes. Se crean desde la venta o como pedido suelto."
                  : "Ningún pedido con ese filtro."}
              </td>
            </tr>
          ) : null}
        </tbody>
      </TablaResponsive>

      <Dialogo
        titulo="Pedido de cliente"
        abierto={vista?.tipo === "detalle"}
        onCerrar={cerrar}
        ancho="max-w-4xl"
      >
        {vista?.tipo === "detalle" ? (
          <DetallePedido
            ruta={`/api/pedidos/${vista.id}`}
            version={version}
            puedeGestionar={puedeGestionar}
            puedeDespachar={puedeDespachar}
            procesando={procesando}
            error={error}
            onEstado={(d, nuevo, motivo) =>
              ejecutar(
                () =>
                  cambiarEstadoPedidoClienteAction(
                    d.pedido.id,
                    d.pedido.estado,
                    nuevo,
                    motivo,
                  ),
                d.pedido.id,
              )
            }
            onEditar={(d) => setVista({ tipo: "editar", detalle: d })}
            onHistorial={(d) =>
              setVista({ tipo: "historial", pedido: d.pedido })
            }
            onDespachar={(d) => {
              setError(null);
              setVista({ tipo: "despachar", detalle: d });
            }}
          />
        ) : null}
      </Dialogo>

      <Dialogo
        titulo={
          vista?.tipo === "editar" && vista.detalle
            ? `Editar ${vista.detalle.pedido.codigo}`
            : desdeVenta
              ? `Pedido de la venta ${desdeVenta.codigo}`
              : "Pedido suelto"
        }
        abierto={vista?.tipo === "editar"}
        onCerrar={cerrar}
        ancho="max-w-5xl"
      >
        {vista?.tipo === "editar" ? (
          <FormularioPedido
            detalle={vista.detalle}
            desdeVenta={vista.detalle ? null : desdeVenta}
            productos={productos}
            listas={listas}
            clientes={clientes}
            comerciales={comerciales}
            puedeAsignar={puedeAsignar}
            guardando={procesando}
            error={error}
            onCancelar={cerrar}
            onGuardar={(datos) =>
              iniciar(async () => {
                const r = await guardarPedidoClienteAction(
                  vista.detalle?.pedido.id ?? null,
                  datos,
                );
                if (r.error) {
                  setError(r.error);
                  return;
                }
                setError(null);
                setDesdeVenta(null);
                setVersion((v) => v + 1);
                const id =
                  vista.detalle?.pedido.id ??
                  (r.datos as { id: string } | undefined)?.id;
                setVista(id ? { tipo: "detalle", id } : null);
                router.refresh();
              })
            }
          />
        ) : null}
      </Dialogo>

      <Dialogo
        titulo={
          vista?.tipo === "despachar"
            ? `Despachar ${vista.detalle.pedido.codigo}`
            : ""
        }
        abierto={vista?.tipo === "despachar"}
        onCerrar={cerrar}
        ancho="max-w-5xl"
      >
        {vista?.tipo === "despachar" ? (
          <FormularioDespacho
            detalle={vista.detalle}
            guardando={procesando}
            error={error}
            onCancelar={() =>
              setVista({ tipo: "detalle", id: vista.detalle.pedido.id })
            }
            onDespachar={(salidas) =>
              ejecutar(
                () => despacharPedidoAction(vista.detalle.pedido.id, salidas),
                vista.detalle.pedido.id,
              )
            }
          />
        ) : null}
      </Dialogo>

      <Dialogo
        titulo={
          vista?.tipo === "historial"
            ? `Historial de ${vista.pedido.codigo}`
            : ""
        }
        abierto={vista?.tipo === "historial"}
        onCerrar={cerrar}
      >
        {vista?.tipo === "historial" ? (
          <HistorialRemoto
            ruta={`/api/pedidos/${vista.pedido.id}/historial`}
            etiquetas={ETIQUETAS_HISTORIAL}
          />
        ) : null}
      </Dialogo>
    </div>
  );
}

function DetallePedido({
  ruta,
  version,
  puedeGestionar,
  puedeDespachar,
  procesando,
  error,
  onEstado,
  onEditar,
  onHistorial,
  onDespachar,
}: {
  ruta: string;
  version: number;
  puedeGestionar: boolean;
  puedeDespachar: boolean;
  procesando: boolean;
  error: string | null;
  onEstado: (d: PedidoClienteDetalle, nuevo: string, motivo?: string) => void;
  onEditar: (d: PedidoClienteDetalle) => void;
  onHistorial: (d: PedidoClienteDetalle) => void;
  onDespachar: (d: PedidoClienteDetalle) => void;
}) {
  const {
    cargando,
    datos: d,
    error: errorCarga,
  } = useDetalle<PedidoClienteDetalle>(ruta, version);
  // Con embarque, las especies se corrigen allá (el embarque sincroniza el pedido): aquí no se reabre.
  const ventaId = d?.pedido.ventaId ?? null;
  const embarque = useDetalle<{ id: string } | null>(ventaId ? `/api/exportaciones/embarques/por-venta/${ventaId}` : null);
  const [reabriendo, setReabriendo] = useState(false);
  const adiciones = useDetalle<AdicionEmbarque[]>(embarque.datos?.id ? `/api/exportaciones/embarques/${embarque.datos.id}/adiciones` : null);
  const adicionDe = (productoId: string) =>
    (adiciones.datos ?? []).filter((a) => a.productoId === productoId).reduce((s, a) => s + a.cantidad, 0);
  if (cargando) return <p className="text-sm text-texto-suave">Cargando…</p>;
  if (errorCarga || !d)
    return (
      <p className="text-sm text-peligro">
        {errorCarga ?? "No se encontró el pedido."}
      </p>
    );
  const p = d.pedido;
  // Confirmado = aprobado: no se edita; se reabre con motivo (vuelve a borrador).
  const editable = puedeGestionar && p.estado === "borrador";
  const embarqueId = embarque.datos?.id ?? null;
  const acciones = (ACCIONES_PEDIDO_CLIENTE[p.estado] ?? []).filter((a) => !(a.estado === "borrador" && embarqueId));
  const despachable =
    puedeDespachar &&
    ["confirmado", "en_preparacion"].includes(p.estado) &&
    d.lineas.some((l) => l.pendiente > 0);

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <p className="text-lg font-semibold text-texto">
            {p.codigo} · {p.clienteNombre}
          </p>
          <p className="text-sm text-texto-suave">
            {fecha(p.fecha)} · {p.comercialNombre}
            {p.ciudad ? ` · ${p.ciudad}` : ""}
            {p.ventaCodigo ? null : " · pedido suelto"}
          </p>
          {p.ventaId && p.ventaCodigo ? <EnlacesPedido ventaId={p.ventaId} ventaCodigo={p.ventaCodigo} /> : null}
        </div>
        <Etiqueta
          texto={ESTADOS_PEDIDO_CLIENTE[p.estado]}
          tono={tonoPedidoCliente(p.estado)}
        />
      </div>
      {p.observaciones ? (
        <p className="text-sm whitespace-pre-line text-texto">
          {p.observaciones}
        </p>
      ) : null}

      <TablaResponsive compactaEnMovil>
        <EncabezadoTabla>
          <tr className="text-texto-suave">
            <th className="px-3 py-2 font-medium">Especie</th>
            <th className="px-3 py-2 text-right font-medium">Pedido</th>
            <th className="px-3 py-2 text-right font-medium">Despachado</th>
            <th className="hidden px-3 py-2 text-right font-medium sm:table-cell">
              Precio u.
            </th>
          </tr>
        </EncabezadoTabla>
        <tbody>
          {d.lineas.map((l) => (
            <tr key={l.id} className="border-b border-borde last:border-0">
              <td className="px-3 py-2">
                <span className="mr-1 font-mono text-xs text-texto-suave">
                  {l.productoCodigo}
                </span>
                <span className="text-texto">
                  {l.nombreEspanol ?? l.nombreCientifico}
                </span>
                {l.talla ? (
                  <span className="ml-2 text-xs whitespace-nowrap text-texto-suave">
                    {l.talla}
                  </span>
                ) : null}
                {l.nombreEspanol ? (
                  <p className="text-xs text-texto-suave italic">
                    {l.nombreCientifico}
                  </p>
                ) : null}
                {l.observacion ? (
                  <p className="text-xs text-texto-suave">{l.observacion}</p>
                ) : null}
                {adicionDe(l.productoId) > 0 ? (
                  <span className="block text-xs font-medium text-advertencia-texto">Incluye adición +{adicionDe(l.productoId).toLocaleString("es-CO")}</span>
                ) : null}
              </td>
              <td className="px-3 py-2 text-right tabular-nums text-texto">
                {piezas(l.cantidad)}
              </td>
              <td
                className={`px-3 py-2 text-right tabular-nums ${l.pendiente > 0 ? "text-advertencia-texto" : "text-exito-texto"}`}
              >
                {piezas(l.despachada)}
              </td>
              <td className="hidden px-3 py-2 text-right tabular-nums text-texto sm:table-cell">
                {l.precioUnitario != null
                  ? dinero(l.precioUnitario, p.moneda ?? "COP")
                  : "—"}
              </td>
            </tr>
          ))}
        </tbody>
      </TablaResponsive>
      {p.total != null ? (
        <p className="text-right text-sm text-texto-suave">
          Total:{" "}
          <strong className="text-texto tabular-nums">
            {dinero(p.total, p.moneda ?? "COP")}
          </strong>
        </p>
      ) : null}

      {p.estado !== "borrador" && p.estado !== "cancelado" ? (
        <p className="flex items-start gap-2 rounded-md border border-borde bg-superficie-alterna px-3 py-2 text-sm text-texto">
          <Lock className="mt-0.5 size-4 shrink-0 text-texto-suave" aria-hidden />
          <span>
            {p.estado === "confirmado"
              ? embarqueId
                ? "Pedido aprobado: las especies salen del embarque. Lo que cambie en el despacho real se registra en el Empaque del embarque; para corregir lo aprobado, «Reabrir preinvoice» en el embarque."
                : "Pedido aprobado: no se edita. Para corregirlo, «Reabrir para corregir» con el motivo."
              : "El pedido ya está en preparación o cerrado: lo que sale de verdad se registra en el picking y despacho."}
          </span>
        </p>
      ) : null}
      {error ? <p className="text-sm text-peligro">{error}</p> : null}
      <DialogoMotivo
        abierto={reabriendo}
        titulo={`Reabrir ${p.codigo}`}
        explicacion="El pedido aprobado vuelve a borrador para corregir especies, cantidades o precios. Después hay que confirmarlo de nuevo. Queda en el historial."
        textoConfirmar="Reabrir para corregir"
        procesando={procesando}
        error={error}
        onConfirmar={(motivo) => {
          setReabriendo(false);
          onEstado(d, "borrador", motivo);
        }}
        onCerrar={() => setReabriendo(false)}
      />
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:flex-wrap sm:justify-end">
        <button
          type="button"
          onClick={() => onHistorial(d)}
          className={`${botonSecundarioClass} gap-2`}
        >
          <History className="size-4" aria-hidden /> Historial
        </button>
        {p.despachadas > 0 ? (
          <a
            href={`/archivos/pedidos/${p.id}/trazabilidad`}
            target="_blank"
            rel="noopener"
            className={`${botonSecundarioClass} gap-2`}
            aria-label={`Certificado de trazabilidad del pedido ${p.codigo}`}
          >
            <FileCheck className="size-4" aria-hidden /> Certificado de trazabilidad
          </a>
        ) : null}
        {puedeGestionar
          ? acciones.map((a) => (
              <button
                key={a.estado}
                type="button"
                disabled={procesando}
                onClick={() => (p.estado === "confirmado" && a.estado === "borrador" ? setReabriendo(true) : onEstado(d, a.estado))}
                className={botonSecundarioClass}
              >
                {a.texto}
              </button>
            ))
          : null}
        {editable ? (
          <button
            type="button"
            onClick={() => onEditar(d)}
            className={botonSecundarioClass}
          >
            Editar
          </button>
        ) : null}
        {despachable ? (
          <button
            type="button"
            onClick={() => onDespachar(d)}
            className={`${botonPrimarioClass} gap-2`}
          >
            <Truck className="size-4" aria-hidden /> Picking y despacho
          </button>
        ) : null}
      </div>
    </div>
  );
}

function FormularioPedido({
  detalle,
  desdeVenta,
  productos,
  listas,
  clientes,
  comerciales,
  puedeAsignar,
  guardando,
  error,
  onGuardar,
  onCancelar,
}: {
  detalle: PedidoClienteDetalle | null;
  desdeVenta: VentaOrigen | null;
  productos: ProductoOpcion[];
  listas: ListaRef[];
  clientes: OpcionCliente[];
  comerciales: Opcion[];
  puedeAsignar: boolean;
  guardando: boolean;
  error: string | null;
  onGuardar: (datos: Record<string, unknown>) => void;
  onCancelar: () => void;
}) {
  const p = detalle?.pedido;
  const [clienteId, setClienteId] = useState(p?.clienteId ?? "");
  const [comercialId, setComercialId] = useState(p?.comercialId ?? "");
  const [fechaPedido, setFechaPedido] = useState(p?.fecha ?? "");
  const [ciudad, setCiudad] = useState(p?.ciudad ?? desdeVenta?.ciudad ?? "");
  const [observaciones, setObservaciones] = useState(p?.observaciones ?? "");
  const [lineas, setLineas] = useState<LineaEditable[]>(() =>
    detalle?.lineas.length
      ? detalle.lineas.map((l) =>
          nuevaLinea({
            id: l.id,
            productoId: l.productoId,
            cantidad: String(l.cantidad),
            valor: l.precioUnitario != null ? String(l.precioUnitario) : "",
            observacion: l.observacion ?? "",
            minimo: l.despachada,
          }),
        )
      : [nuevaLinea()],
  );
  const enlazado = !!desdeVenta || !!p?.ventaId;
  const moneda =
    desdeVenta?.moneda ??
    p?.moneda ??
    clientes.find((c) => c.id === clienteId)?.moneda ??
    null;

  const elegirCliente = (id: string) => setClienteId(id);

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        onGuardar({
          ventaId: desdeVenta?.id ?? null,
          clienteId: enlazado ? null : clienteId || null,
          comercialId: enlazado ? null : comercialId || null,
          fecha: fechaPedido || null,
          ciudad,
          observaciones,
          lineas: lineas
            .filter((l) => l.productoId)
            .map((l) => ({
              id: l.id ?? null,
              productoId: l.productoId,
              cantidad: aNumero(l.cantidad) ?? 0,
              precioUnitario: aNumero(l.valor),
              observacion: l.observacion,
            })),
        });
      }}
      className="flex flex-col gap-6"
    >
      <RejillaCampos>
        {enlazado ? (
          <CampoAncho>
            <p className="rounded-md bg-acento-suave px-3 py-2 text-sm text-texto">
              {desdeVenta
                ? `Enlazado a la venta ${desdeVenta.codigo}: cliente ${desdeVenta.clienteNombre}, comercial ${desdeVenta.comercialNombre}.`
                : `Enlazado a la venta ${p?.ventaCodigo}: cliente ${p?.clienteNombre}, comercial ${p?.comercialNombre}.`}
            </p>
          </CampoAncho>
        ) : (
          <>
            <Campo label="Cliente" htmlFor="clientePedido">
              <SelectorBuscable
                id="clientePedido"
                opciones={
                  p && !clientes.some((c) => c.id === p.clienteId)
                    ? [
                        ...clientes,
                        { id: p.clienteId, nombre: p.clienteNombre },
                      ]
                    : clientes
                }
                valor={clienteId}
                onChange={elegirCliente}
                disabled={!!p}
                placeholder="Escribe el nombre o las iniciales…"
              />
            </Campo>
            {puedeAsignar && !p ? (
              <Campo
                label="Comercial"
                htmlFor="comercialPedido"
                hint="Vacío = tú."
              >
                <SelectorBuscable
                  id="comercialPedido"
                  opciones={comerciales.map((c) => ({
                    id: c.id,
                    nombre: c.nombre,
                  }))}
                  valor={comercialId}
                  onChange={(v) => setComercialId(v)}
                  vacio="Yo"
                />
              </Campo>
            ) : null}
          </>
        )}
        <Campo label="Fecha" htmlFor="fechaPedidoCliente" hint="Vacío = hoy.">
          <input
            id="fechaPedidoCliente"
            type="date"
            value={fechaPedido}
            onChange={(e) => setFechaPedido(e.target.value)}
            className={inputClass}
          />
        </Campo>
        <Campo label="Ciudad (opcional)" htmlFor="ciudadPedido">
          <input
            id="ciudadPedido"
            value={ciudad}
            onChange={(e) => setCiudad(e.target.value)}
            maxLength={120}
            className={inputClass}
          />
        </Campo>
        <CampoAncho>
          <Campo label="Observaciones (opcional)" htmlFor="obsPedidoCliente">
            <textarea
              id="obsPedidoCliente"
              value={observaciones}
              onChange={(e) => setObservaciones(e.target.value)}
              maxLength={2000}
              className={textareaClass}
            />
          </Campo>
        </CampoAncho>
      </RejillaCampos>
      <fieldset className="flex flex-col gap-3">
        <legend className="mb-2 text-sm font-semibold text-texto">
          Especies
        </legend>
        <LlenarPrecios
          ventaId={desdeVenta?.id ?? p?.ventaId ?? null}
          moneda={moneda}
          listas={listas}
          productos={productos}
          lineas={lineas}
          onChange={setLineas}
        />
        <EditorLineas
          lineas={lineas}
          onChange={setLineas}
          productos={productos}
          etiquetaValor={moneda ? `Precio ${moneda}` : "Precio u."}
          moneda={moneda}
        />
      </fieldset>
      {error ? <p className="text-sm text-peligro">{error}</p> : null}
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button
          type="button"
          onClick={onCancelar}
          className={botonSecundarioClass}
        >
          Cancelar
        </button>
        <button
          type="submit"
          disabled={guardando}
          className={botonPrimarioClass}
        >
          {guardando ? "Guardando…" : "Guardar pedido"}
        </button>
      </div>
    </form>
  );
}

/**
 * Picking: por cada especie pendiente se listan sus existencias **sanas y ubicadas** (lote × acuario) y se
 * escribe cuánto sale de cada una. Lo enfermo y lo que sigue en aclimatación nunca se despacha. La base valida de nuevo
 * con la fila bloqueada, así que dos despachos a la vez no pueden dejar stock negativo.
 */
function FormularioDespacho({
  detalle,
  guardando,
  error,
  onDespachar,
  onCancelar,
}: {
  detalle: PedidoClienteDetalle;
  guardando: boolean;
  error: string | null;
  onDespachar: (salidas: Record<string, unknown>[]) => void;
  onCancelar: () => void;
}) {
  const router = useRouter();
  const pendientes = detalle.lineas.filter((l) => l.pendiente > 0);
  const [cantidades, setCantidades] = useState<Record<string, string>>({});
  const [avisoLocal, setAvisoLocal] = useState<string | null>(null);
  const [okReserva, setOkReserva] = useState<string | null>(null);
  const [versionReservas, setVersionReservas] = useState(0);
  const [reservando, iniciarReserva] = useTransition();
  const reservas = useDetalle<Reserva[]>(
    `/api/sanidad/reservas/pedido/${detalle.pedido.id}`,
    versionReservas,
  );

  /** Lo reservado de una línea en un lote y acuario (0 si nada). */
  const reservado = (lineaId: string, e: Existencia) =>
    reservas.datos?.find(
      (r) =>
        r.lineaId === lineaId &&
        r.loteId === e.loteId &&
        r.acuarioId === e.acuarioId,
    )?.cantidad ?? 0;
  /** Lo escrito, o lo reservado mientras no se escriba nada: el picking parte de la reserva. */
  const valor = (lineaId: string, e: Existencia) =>
    cantidades[`${lineaId}|${e.id}`] ??
    (reservado(lineaId, e) ? String(reservado(lineaId, e)) : "");

  /** Fija las reservas que cambiaron (0 = quitar). Reservar es lo que pone el acuario en ayuno antes del vuelo. */
  const reservar = (stock: Record<string, Existencia[]>) =>
    iniciarReserva(async () => {
      setAvisoLocal(null);
      setOkReserva(null);
      const errores: string[] = [];
      let cambios = 0;
      for (const l of pendientes) {
        for (const e of stock[l.productoId] ?? []) {
          const n = aNumero(valor(l.id, e)) ?? 0;
          if (n === reservado(l.id, e) || !e.acuarioId) continue;
          cambios++;
          const r = await fijarReservaAction(l.id, e.loteId, e.acuarioId, n);
          if (r.error) errores.push(`${e.acuarioCodigo}: ${r.error}`);
        }
      }
      if (cambios === 0) setAvisoLocal("No hay cambios en las reservas.");
      else if (errores.length) setAvisoLocal(errores.join(" "));
      else
        setOkReserva(
          "Reservas guardadas. Si el pedido sale en un vuelo, esos acuarios entran en ayuno 48 h antes.",
        );
      setCantidades({});
      setVersionReservas((v) => v + 1);
      router.refresh();
    });

  const enviar = (stock: Record<string, Existencia[]>) => {
    const salidas: Record<string, unknown>[] = [];
    for (const l of pendientes) {
      let suma = 0;
      for (const e of stock[l.productoId] ?? []) {
        const n = aNumero(valor(l.id, e)) ?? 0;
        if (n <= 0) continue;
        suma += n;
        salidas.push({
          lineaId: l.id,
          loteId: e.loteId,
          acuarioId: e.acuarioId,
          cantidad: n,
        });
      }
      if (suma > l.pendiente) {
        setAvisoLocal(
          `${l.nombreCientifico}: ${piezas(suma)} supera lo pendiente (${piezas(l.pendiente)}).`,
        );
        return;
      }
    }
    if (salidas.length === 0) {
      setAvisoLocal("Escribe cuánto sale de al menos un acuario.");
      return;
    }
    setAvisoLocal(null);
    onDespachar(salidas);
  };

  return (
    <StockPorProducto
      productos={[...new Set(pendientes.map((l) => l.productoId))]}
    >
      {(stock, cargando) => (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            enviar(stock);
          }}
          className="flex flex-col gap-5"
        >
          {detalle.pago && detalle.pago.estadoPago !== "pagado" ? (
            // Aviso, no bloqueo: hay clientes de confianza que pagan después; gerencia decide.
            <p role="status" className="rounded-md bg-advertencia-fondo px-3 py-2 text-sm text-advertencia-texto">
              <strong>Pago {detalle.pago.estadoPago === "anticipo" ? "parcial" : "pendiente"}:</strong> el cliente ha pagado{" "}
              {detalle.pago.moneda} {detalle.pago.recibido.toLocaleString("es-CO", { maximumFractionDigits: 2 })} de{" "}
              {detalle.pago.neto.toLocaleString("es-CO", { maximumFractionDigits: 2 })}. Confirma con gerencia antes de despachar.
            </p>
          ) : null}
          <p className="text-sm text-texto-suave">
            Solo aparece el stock sano y ubicado en acuario. Escribe cuántos
            salen de cada lote y acuario. <strong>Reservar</strong> aparta esos
            peces para el pedido (bodega los ve en Mi día y, si salen en un
            vuelo, el acuario entra en ayuno); <strong>Despachar</strong> los
            descuenta.
          </p>
          {pendientes.map((l) => {
            const opciones = stock[l.productoId] ?? [];
            const suma = opciones.reduce(
              (s, e) => s + (aNumero(valor(l.id, e)) ?? 0),
              0,
            );
            return (
              <fieldset
                key={l.id}
                className="flex flex-col gap-2 rounded-md border border-borde p-3"
              >
                <legend className="px-1 text-sm text-texto">
                  <span className="mr-1 font-mono text-xs text-texto-suave">
                    {l.productoCodigo}
                  </span>
                  <span>{l.nombreEspanol ?? l.nombreCientifico}</span>
                  {l.talla ? (
                    <span className="ml-2 text-xs whitespace-nowrap text-texto-suave">
                      {l.talla}
                    </span>
                  ) : null}
                </legend>
                <p
                  className={`text-xs ${suma > l.pendiente ? "text-peligro" : "text-texto-suave"}`}
                >
                  Pendiente {piezas(l.pendiente)} · seleccionado {piezas(suma)}
                </p>
                {cargando ? (
                  <p className="text-sm text-texto-suave">Cargando stock…</p>
                ) : opciones.length === 0 ? (
                  <p className="text-sm text-advertencia-texto">
                    Sin stock sano ubicado para esta especie.
                  </p>
                ) : (
                  <ul className="flex flex-col gap-2">
                    {opciones.map((e) => (
                      <li
                        key={e.id}
                        className="grid grid-cols-[1fr_7rem] items-center gap-3"
                      >
                        <span className="text-sm text-texto">
                          <span className="font-mono">{e.acuarioCodigo}</span> ·{" "}
                          {e.loteCodigo}
                          <span className="block text-xs text-texto-suave">
                            {piezas(e.cantidad)} disponibles · {e.diasEnBodega}{" "}
                            días
                            {reservado(l.id, e) ? (
                              <span className="font-medium text-info-texto">
                                {" "}
                                · {piezas(reservado(l.id, e))} reservados
                              </span>
                            ) : null}
                          </span>
                        </span>
                        <input
                          aria-label={`Cantidad a despachar de ${e.acuarioCodigo}, lote ${e.loteCodigo}`}
                          type="number"
                          inputMode="numeric"
                          min={0}
                          max={e.cantidad}
                          value={valor(l.id, e)}
                          onChange={(ev) =>
                            setCantidades((c) => ({
                              ...c,
                              [`${l.id}|${e.id}`]: ev.target.value,
                            }))
                          }
                          className={inputClass}
                        />
                      </li>
                    ))}
                  </ul>
                )}
              </fieldset>
            );
          })}
          {avisoLocal || error ? (
            <p className="text-sm text-peligro">{avisoLocal ?? error}</p>
          ) : null}
          {okReserva ? (
            <p className="rounded-md bg-exito-fondo px-3 py-2 text-sm text-exito-texto">
              {okReserva}
            </p>
          ) : null}
          <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
            <button
              type="button"
              onClick={onCancelar}
              className={botonSecundarioClass}
            >
              Volver
            </button>
            <button
              type="button"
              disabled={reservando || cargando || reservas.cargando}
              onClick={() => reservar(stock)}
              className={botonSecundarioClass}
            >
              {reservando ? "Reservando…" : "Reservar acuarios"}
            </button>
            <button
              type="submit"
              disabled={guardando || cargando}
              className={`${botonPrimarioClass} gap-2`}
            >
              <Truck className="size-4" aria-hidden />{" "}
              {guardando ? "Despachando…" : "Despachar"}
            </button>
          </div>
        </form>
      )}
    </StockPorProducto>
  );
}

/**
 * Trae las existencias de las especies pendientes y deja solo las despachables: sanas, con acuario y
 * stock. Con una especie se filtra en la API; con varias se trae todo una vez y se filtra aquí.
 */
function StockPorProducto({
  productos,
  children,
}: {
  productos: string[];
  children: (
    stock: Record<string, Existencia[]>,
    cargando: boolean,
  ) => React.ReactNode;
}) {
  const ruta =
    productos.length === 0
      ? null
      : productos.length === 1
        ? `/api/inventario/existencias?productoId=${productos[0]}`
        : "/api/inventario/existencias";
  const { cargando, datos } = useDetalle<Existencia[]>(ruta);
  const stock: Record<string, Existencia[]> = {};
  for (const e of datos ?? []) {
    if (
      e.condicion !== "sano" ||
      !e.acuarioId ||
      e.cantidad <= 0 ||
      !productos.includes(e.productoId)
    )
      continue;
    (stock[e.productoId] ??= []).push(e);
  }
  // Primero lo que lleva más días en bodega.
  for (const k of Object.keys(stock))
    stock[k].sort((a, b) => b.diasEnBodega - a.diasEnBodega);
  return <>{children(stock, cargando)}</>;
}

/**
 * Llenar los precios del pedido desde la cotización que aprobó el cliente o desde una lista de precios (de la moneda del
 * pedido). «Solo los vacíos» respeta lo escrito a mano; «Reemplazar todos» lo pisa.
 */
function LlenarPrecios({
  ventaId,
  moneda,
  listas,
  productos,
  lineas,
  onChange,
}: {
  ventaId: string | null;
  moneda: string | null;
  listas: ListaRef[];
  productos: ProductoOpcion[];
  lineas: LineaEditable[];
  onChange: (lineas: LineaEditable[]) => void;
}) {
  const cotizacion = useDetalle<CotizacionDetalle>(ventaId ? `/api/crm/cotizaciones/por-venta/${ventaId}` : null);
  const aprobada = cotizacion.datos?.cotizacion ? cotizacion.datos : null;
  const opciones = [
    ...(aprobada ? [{ id: "cotizacion", nombre: `Cotización aprobada ${aprobada.cotizacion.codigo}` }] : []),
    ...listas.filter((l) => !moneda || l.moneda === moneda).map((l) => ({ id: l.id, nombre: `Lista ${l.nombre}` })),
  ];
  const [fuente, setFuente] = useState("");
  const elegida = fuente || opciones[0]?.id || "";
  const [aviso, setAviso] = useState<string | null>(null);
  if (opciones.length === 0) return null;

  const precioDe = (productoId: string): number | undefined =>
    elegida === "cotizacion"
      ? aprobada?.lineas.find((l) => l.productoId === productoId)?.precio
      : productos.find((p) => p.id === productoId)?.preciosPorLista?.[elegida];
  const llenar = (todos: boolean) => {
    let n = 0;
    const nuevas = lineas.map((l) => {
      if (!l.productoId || (!todos && l.valor.trim() !== "")) return l;
      const precio = precioDe(l.productoId);
      if (precio == null) return l;
      n++;
      return { ...l, valor: String(precio) };
    });
    onChange(nuevas);
    setAviso(n ? `Se llenaron ${n} precios.` : "No había precios para llenar con esa fuente.");
  };

  return (
    <div className="flex flex-col gap-2 rounded-md border border-borde bg-superficie-alterna p-3 sm:flex-row sm:items-end">
      <label className="flex flex-1 flex-col gap-1.5">
        <span className="text-sm font-medium text-texto">Llenar precios desde</span>
        <select value={elegida} onChange={(e) => setFuente(e.target.value)} className={selectClass}>
          {opciones.map((o) => (
            <option key={o.id} value={o.id}>
              {o.nombre}
            </option>
          ))}
        </select>
      </label>
      <div className="flex flex-wrap gap-2">
        <button type="button" onClick={() => llenar(false)} className={botonSecundarioClass}>
          Solo los vacíos
        </button>
        <button type="button" onClick={() => llenar(true)} className={botonSecundarioClass}>
          Reemplazar todos
        </button>
      </div>
      {aviso ? <p className="text-xs text-texto-suave sm:basis-full">{aviso}</p> : null}
    </div>
  );
}

/** Venta, cotización aprobada y embarque del pedido, para ir y volver sin pasar por las listas. */
function EnlacesPedido({ ventaId, ventaCodigo }: { ventaId: string; ventaCodigo: string }) {
  const cotizacion = useDetalle<CotizacionDetalle>(`/api/crm/cotizaciones/por-venta/${ventaId}`);
  // 403 sin permiso de exportaciones o 204 en ventas nacionales: el enlace simplemente no aparece.
  const embarque = useDetalle<{ id: string } | null>(`/api/exportaciones/embarques/por-venta/${ventaId}`);
  const enlace = "text-acento hover:underline";
  return (
    <p className="mt-1 flex flex-wrap gap-x-3 gap-y-1 text-sm">
      <Link href={`/crm/ventas?q=${encodeURIComponent(ventaCodigo)}`} className={enlace}>
        Venta {ventaCodigo}
      </Link>
      {cotizacion.datos?.cotizacion ? (
        <Link href={`/crm/cotizaciones/${cotizacion.datos.cotizacion.id}`} className={enlace}>
          Cotización {cotizacion.datos.cotizacion.codigo}
        </Link>
      ) : null}
      {embarque.datos?.id ? (
        <Link href={`/exportaciones/${embarque.datos.id}`} className={enlace}>
          Embarque y documentos
        </Link>
      ) : null}
    </p>
  );
}
