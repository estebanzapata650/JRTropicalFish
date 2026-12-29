/**
 * Tipos y etiquetas de exportaciones (documentos comerciales del despacho). Los valores son los de
 * `apps/api/src/JRTropicalFish.Domain/Exportaciones/EnumsExportaciones.cs`; los cálculos los hace la API
 * (`ReglasEmbarque`) y llegan en `calculos`: la pantalla nunca los recalcula.
 */
import type { TonoEtiqueta } from "@/components/campos";

export const ESTADOS_EMBARQUE: Record<string, string> = {
  borrador: "Borrador",
  preinvoice_enviada: "Preinvoice enviada",
  confirmado: "Confirmado",
  empacado: "Empacado",
  facturado: "Facturado",
  cerrado: "Cerrado",
  cancelado: "Cancelado",
};

export const tonoEmbarque = (e: string): TonoEtiqueta =>
  e === "cerrado" ? "exito" : e === "facturado" ? "info" : e === "cancelado" ? "neutro" : e === "borrador" ? "neutro" : "advertencia";

export const EDITABLES = ["borrador", "preinvoice_enviada", "confirmado", "empacado"];

/** Desde que el cliente confirma, la preinvoice (especies, cantidades, precios, lista, descuento) no cambia. */
export const preinvoiceAprobada = (estado: string) => ["confirmado", "empacado", "facturado", "cerrado"].includes(estado);

/** Volver a un paso anterior es reabrir: pide el motivo (espejo de ReglasEmbarque.EsReapertura). */
export const esReapertura = (actual: string, nuevo: string) =>
  (actual === "confirmado" && nuevo === "preinvoice_enviada") ||
  (actual === "empacado" && nuevo === "confirmado") ||
  (actual === "preinvoice_enviada" && nuevo === "borrador");

/** Siguiente paso manual (los otros los pone el sistema: facturado al emitir). */
export const ACCIONES_EMBARQUE: Record<string, { estado: string; texto: string }[]> = {
  borrador: [{ estado: "preinvoice_enviada", texto: "Marcar preinvoice enviada" }],
  preinvoice_enviada: [
    { estado: "confirmado", texto: "Cliente confirmó" },
    { estado: "borrador", texto: "Volver a borrador" },
  ],
  confirmado: [
    { estado: "empacado", texto: "Empaque terminado" },
    { estado: "preinvoice_enviada", texto: "Reabrir preinvoice" },
  ],
  empacado: [{ estado: "confirmado", texto: "Reabrir empaque" }],
  facturado: [{ estado: "cerrado", texto: "Cerrar embarque" }],
};

export const FORMATOS_FACTURA: Record<string, string> = {
  jrch: "JRCH (por caja, con empaque)",
  v2: "V2 (por caja, con fracción)",
};

export const DOCUMENTOS: { tipo: string; nombre: string; paraCliente: boolean }[] = [
  { tipo: "preinvoice", nombre: "Preinvoice", paraCliente: true },
  { tipo: "flete", nombre: "Flete estimado", paraCliente: true },
  { tipo: "orden_cargue", nombre: "Orden de cargue", paraCliente: false },
  { tipo: "empaque", nombre: "Lista de empaque", paraCliente: true },
  { tipo: "factura", nombre: "Factura", paraCliente: true },
  { tipo: "nota_credito", nombre: "Nota crédito", paraCliente: true },
  { tipo: "balance", nombre: "Balance", paraCliente: true },
  { tipo: "solicitud_aunap", nombre: "Proforma", paraCliente: false },
  { tipo: "packing_aduana", nombre: "Packing list de aduana", paraCliente: false },
  { tipo: "factura_aduana", nombre: "Custom invoice", paraCliente: false },
  { tipo: "trazabilidad", nombre: "Certificado de trazabilidad", paraCliente: true },
];

export const nombreDocumento = (tipo: string) => DOCUMENTOS.find((d) => d.tipo === tipo)?.nombre ?? tipo;

export const usd = (v: number | null | undefined) =>
  v == null ? "—" : `USD ${v.toLocaleString("es-CO", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

export const cifra = (v: number, decimales = 2) => v.toLocaleString("es-CO", { maximumFractionDigits: decimales });

// --- Configuración ---

export type DatosEmpresa = {
  razonSocial: string;
  nit: string | null;
  direccion: string | null;
  ciudadPais: string | null;
  telefono: string | null;
  email: string | null;
  sitioWeb: string | null;
  banco: string | null;
  swift: string | null;
  cuentaBancaria: string | null;
  beneficiario: string | null;
  direccionBanco: string | null;
  firmanteNombre: string | null;
  firmanteCargo: string | null;
  firmanteTelefono: string | null;
  logoClave: string | null;
  actualizadoEn: string | null;
};

export type Tarifas = {
  tarifaKgJr: number;
  tarifaKgCliente: number;
  fuelKg: number;
  jpFeeKg: number;
  vscKg: number;
  vscMinimo: number;
  dbcPorcentaje: number;
  dbcMinimo: number;
  dfPorcentaje: number;
  dfMinimo: number;
  dueAgentJr: number;
  dueAgentCliente: number;
  dueCarrier: number;
};

export type TipoCaja = {
  id: string;
  nombre: string;
  descripcionFactura: string;
  costoCop: number;
  precioUsd: number;
  kgPorCaja: number;
  pisos: number;
  orden: number;
  activo: boolean;
};

export type TipoBolsa = { id: string; nombre: string; tamano: string | null; porcion: number; costoCop: number; orden: number; activo: boolean };

export type Cargo = { codigo: string; nombre: string; precioUsd: number; orden: number };

export type Configuracion = { empresa: DatosEmpresa; tarifas: Tarifas; cajas: TipoCaja[]; bolsas: TipoBolsa[]; cargos: Cargo[] };

export type ClienteExportacion = {
  clienteId: string;
  direccion: string | null;
  eori: string | null;
  formatoFactura: string;
  listaPreciosId: string | null;
  descuentoPeces: number;
};

// --- Embarque ---

export type CajaCantidad = { tipoCajaId: string; cantidad: number };
export type CargoEmbarque = { codigo: string; nombre: string; cantidad: number; precio: number };

export type Embarque = {
  id: string;
  codigo: string;
  ventaId: string;
  ventaCodigo: string;
  pedidoClienteId: string | null;
  pedidoCodigo: string | null;
  clienteId: string;
  clienteNombre: string;
  comercialId: string;
  comercialNombre: string;
  estado: string;
  listaPreciosId: string | null;
  listaNombre: string | null;
  descuentoPeces: number;
  aerolinea: string | null;
  ruta: string | null;
  awb: string | null;
  destino: string | null;
  salidaVuelo: string | null;
  llegadaVuelo: string | null;
  fechaDespacho: string | null;
  preinvoiceNumero: string | null;
  preinvoiceFecha: string | null;
  formatoFactura: string;
  facturaNumero: number | null;
  facturaFecha: string | null;
  notaCreditoFecha: string | null;
  awbValor: number | null;
  anticipoRecibido: number;
  notas: string | null;
  lineas: number;
  unidades: number;
  cajasEmpacadas: number;
  creadoEn: string;
};

export type LineaEmbarque = {
  id: string;
  orden: number;
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  nombreEspanol: string | null;
  talla: string | null;
  cantidad: number;
  precio: number;
  fraccionCaja: number;
  empaque: string | null;
  nota: string | null;
  total: number;
};

export type FilaEmpaque = {
  id: string;
  numeroCaja: number;
  orden: number;
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  nombreFactura: string | null;
  tipoBolsaId: string | null;
  tipoBolsaNombre: string | null;
  bolsas: number;
  pecesPorBolsa: number;
  precio: number;
  doa: number;
  doaAdicional: number;
  doaFinal: number;
  nota: string | null;
  cantidad: number;
  total: number;
  muertos: number;
  empaqueTexto: string;
};

export type LineaCargo = { descripcion: string; cantidad: number; precio: number; total: number };

export type Calculos = {
  preinvoice: {
    unidades: number;
    subtotalPeces: number;
    descuento: number;
    cargos: LineaCargo[];
    awbEstimado: number;
    total: number;
    cajasSugeridas: number;
    anticipoPeces: number;
    anticipoAwb: number;
    /** Saldo a favor de un pedido anterior aplicado a esta venta: se descuenta del anticipo. */
    creditoAplicado: number;
    anticipo: number;
  };
  flete: {
    pesos: { descripcion: string; cajas: number; kgPorCaja: number; kg: number }[];
    kg: number;
    cargoTarifa: number;
    cargoFuel: number;
    cargoJp: number;
    vsc: number;
    dbc: number;
    df: number;
    dueAgent: number;
    dueCarrier: number;
    total: number;
    cargoPeso: number;
  };
  ordenCargue: { orden: number; productoCodigo: string; especie: string; cantidad: number; empaque: string | null; nota: string | null; cajas: string }[];
  factura: { unidades: number; cajas: number; subtotalPeces: number; descuento: number; cargos: LineaCargo[]; awb: number; awbEstimado: boolean; total: number; costoBolsasCop: number };
  notaCredito: {
    lineas: { productoCodigo: string; nombreCientifico: string; nombreComun: string | null; muertos: number; precio: number; total: number }[];
    muertos: number;
    reclamos: ReclamoEmbarque[];
    subtotalDoa: number;
    subtotalReclamos: number;
    subtotal: number;
    descuento: number;
    total: number;
  };
  /** Factura − nota crédito − lo recibido (abonos + crédito traído − crédito llevado), como en el CRM. */
  balance: { factura: number; notaCredito: number; abonos: number; creditoRecibido: number; creditoTrasladado: number; recibido: number; saldo: number };
};

export type Envio = {
  id: string;
  tipoDocumento: string;
  para: string;
  asunto: string;
  proveedor: string;
  exitoso: boolean;
  llegoAlDestinatario: boolean;
  error: string | null;
  enviadoPor: string | null;
  creadoEn: string;
};

export type PedidoDelEmbarque = {
  id: string;
  codigo: string;
  estado: string;
  unidades: number;
  despachadas: number;
  porEspecie: { productoId: string; pedida: number; despachada: number }[];
};

/** Fila propuesta de empaque: caja, especie, bolsa, bolsas y peces por bolsa. */
export type PropuestaEmpaque = { caja: string; productoId: string; tipoBolsaId: string; bolsas: number; peces: number };

/**
 * Empaque propuesto desde lo que despachó bodega: por especie, bolsas con los peces por bolsa del estándar de empaque (o,
 * sin estándar, los del catálogo) y una bolsa más con el resto. Sin dato de peces por bolsa, todo en una bolsa. La caja
 * sale de la orden de cargue cuando la especie está ahí; si no, la 1. Bodega ajusta lo que haga falta.
 */
export function empaqueDesdeDespacho(
  despachado: { productoId: string; cantidad: number }[],
  estandares: Pick<EstandarEmpaque, "productoId" | "tieneEstandar" | "tipoBolsaId" | "pecesMin" | "pecesMax" | "bolsaMin" | "bolsaMax">[],
  cajaDe: (productoId: string) => string | null,
  bolsaPorDefecto: string,
): PropuestaEmpaque[] {
  const filas: PropuestaEmpaque[] = [];
  for (const { productoId, cantidad } of despachado) {
    if (cantidad <= 0) continue;
    const est = estandares.find((x) => x.productoId === productoId);
    const porBolsa = (est?.tieneEstandar ? (est.pecesMax ?? est.pecesMin) : (est?.bolsaMax ?? est?.bolsaMin)) ?? cantidad;
    const base = { caja: cajaDe(productoId) ?? "1", productoId, tipoBolsaId: (est?.tieneEstandar ? est.tipoBolsaId : null) ?? bolsaPorDefecto };
    if (porBolsa <= 0 || porBolsa >= cantidad) {
      filas.push({ ...base, bolsas: 1, peces: cantidad });
      continue;
    }
    const llenas = Math.floor(cantidad / porBolsa);
    filas.push({ ...base, bolsas: llenas, peces: porBolsa });
    if (cantidad % porBolsa > 0) filas.push({ ...base, bolsas: 1, peces: cantidad % porBolsa });
  }
  return filas;
}

/** Primera caja de lo que escribió bodega en la orden de cargue ("4 - 7" → "4"); null si no hay número. */
export const primeraCaja = (caja: string | null) => caja?.match(/\d+/)?.[0] ?? null;

/** Peces por bolsa de la orden de cargue: "25" → 25; un rango "500 - 600" → el mayor (600); texto → null. */
export function pecesPorBolsaDeCargue(texto: string | null): number | null {
  const numeros = (texto ?? "").match(/\d+/g)?.map(Number).filter((n) => n > 0) ?? [];
  return numeros.length === 0 || numeros.length > 2 ? null : Math.max(...numeros);
}

/**
 * Empaque propuesto desde la orden de cargue que armó bodega: por especie, en su orden, la primera caja, la bolsa elegida
 * (o la por defecto) y los peces por bolsa (bolsas llenas + una con el resto; sin dato, todo en una bolsa). Lo de la
 * preinvoice va con su precio y cada adición con el suyo. Bodega ajusta lo que haga falta antes de guardar.
 */
export function empaqueDesdeCargue(
  cargue: FilaCargue[],
  lineas: Pick<LineaEmbarque, "productoId" | "precio">[],
  adiciones: Pick<AdicionEmbarque, "productoId" | "cantidad" | "precio">[],
  bolsaPorDefecto: string,
): (PropuestaEmpaque & { precio: number | null })[] {
  const filas: (PropuestaEmpaque & { precio: number | null })[] = [];
  let cajaAnterior = "1";
  for (const f of cargue) {
    const caja = primeraCaja(f.caja) ?? cajaAnterior;
    cajaAnterior = caja;
    const precioPreinvoice = lineas.find((l) => l.productoId === f.productoId)?.precio ?? null;
    const tramos: { cantidad: number; precio: number | null }[] = [];
    const sumar = (cantidad: number, precio: number | null) => {
      if (cantidad <= 0) return;
      const igual = tramos.find((t) => t.precio === precio);
      if (igual) igual.cantidad += cantidad;
      else tramos.push({ cantidad, precio });
    };
    sumar(f.cantidadPreinvoice, precioPreinvoice);
    for (const a of adiciones.filter((x) => x.productoId === f.productoId)) sumar(a.cantidad, a.precio);

    const porBolsa = pecesPorBolsaDeCargue(f.cantidadBolsa);
    const base = { caja, productoId: f.productoId, tipoBolsaId: f.tipoBolsaId ?? bolsaPorDefecto };
    for (const { cantidad, precio } of tramos) {
      if (!porBolsa || porBolsa >= cantidad) {
        filas.push({ ...base, bolsas: 1, peces: cantidad, precio });
        continue;
      }
      filas.push({ ...base, bolsas: Math.floor(cantidad / porBolsa), peces: porBolsa, precio });
      if (cantidad % porBolsa > 0) filas.push({ ...base, bolsas: 1, peces: cantidad % porBolsa, precio });
    }
  }
  return filas;
}

/** Adición después de aprobada la preinvoice (va al pedido de cliente y, por el empaque, a la factura). */
export type AdicionEmbarque = {
  id: string;
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  talla: string | null;
  cantidad: number;
  precio: number;
  motivo: string;
  registradaPor: string | null;
  creadoEn: string;
  total: number;
};

export type EmbarqueDetalle = {
  embarque: Embarque;
  tarifas: Tarifas;
  cargos: CargoEmbarque[];
  cajasEstimadas: CajaCantidad[];
  cajasReales: CajaCantidad[];
  lineas: LineaEmbarque[];
  empaque: FilaEmpaque[];
  documentos: { id: string; tipo: string; numero: string; generadoPor: string | null; creadoEn: string }[];
  envios: Envio[];
  calculos: Calculos;
  clienteEmail: string | null;
  clienteWhatsapp: string | null;
  adiciones: AdicionEmbarque[];
  /** Pedido de cliente del embarque con lo que despachó bodega (null si la venta aún no tiene pedido). */
  pedido: PedidoDelEmbarque | null;
  /** Lo pagado de la venta frente a su total (aprobar no es pagar). */
  pago: import("./crm").PagoVentaResumen | null;
  /** Código AUNAP por producto (id → código) de las especies del embarque; falta la clave si el producto no lo tiene. */
  codigosAunap: Record<string, string> | null;
  /** Orden de cargue armada por bodega (pedido + adiciones). */
  cargue: OrdenCargue | null;
  reclamos: ReclamoEmbarque[] | null;
  abonos: import("./crm").PagoVenta[] | null;
  creditos: import("./crm").CreditoVenta[] | null;
  creditosDisponibles: import("./crm").CreditoDisponible[] | null;
};

export type FilaCargue = {
  productoId: string;
  productoCodigo: string;
  especie: string;
  nombreCientifico: string;
  talla: string | null;
  cantidadPreinvoice: number;
  cantidadAdicion: number;
  cantidad: number;
  caja: string | null;
  cajas: number | null;
  tipoBolsaId: string | null;
  tipoBolsa: string | null;
  cantidadBolsa: string | null;
  /** Lo reservado para el pedido (reservas de despacho). */
  reservado: number;
  /** Acuarios de las reservas: "A-12: 30 · A-14: 20". */
  acuarios: string | null;
  nota: string | null;
};

/** Ajuste de precio por reclamo del cliente (va a la nota crédito): crédito = peces × (facturado − acordado). */
export type ReclamoEmbarque = {
  id: string;
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  motivoId: string;
  motivo: string;
  peces: number;
  precioFacturado: number;
  precioNuevo: number;
  nota: string | null;
  registradoPor: string | null;
  creadoEn: string;
  credito: number;
};

export type OrdenCargue = { filas: FilaCargue[]; actualizadoPor: string | null; actualizadoEn: string | null; totalCajas: number };

/** Existencia de una especie del pedido en un lote y acuario (acuarioId nulo = por ubicar; liberacion = en tratamiento). */
export type AcuarioCargue = {
  productoId: string;
  lineaId: string;
  loteId: string;
  loteCodigo: string;
  acuarioId: string | null;
  acuarioCodigo: string | null;
  condicion: string;
  cantidad: number;
  diasEnBodega: number;
  reservadoEste: number;
  reservadoOtros: number;
  liberacion: string | null;
  /** Hasta cuánto puede reservar esta línea aquí. */
  reservable: number;
};

export type EnCaminoCargue = {
  productoId: string;
  pedidoCodigo: string;
  proveedorNombre: string;
  fechaEstimadaLlegada: string | null;
  estado: string;
  pendiente: number;
};

export type EstadoCargue = "reservado" | "parcial" | "disponible" | "en_camino" | "por_ubicar" | "no_disponible" | "sin_stock";

export type DisponibilidadEspecieCargue = {
  productoId: string;
  lineaId: string | null;
  cantidad: number;
  reservado: number;
  libre: number;
  porUbicar: number;
  noDisponible: number;
  enCamino: number;
  estado: EstadoCargue;
  acuarios: AcuarioCargue[];
  pedidos: EnCaminoCargue[];
};

export type DisponibilidadCargue = { puedeReservar: boolean; motivo: string | null; especies: DisponibilidadEspecieCargue[] };

export const ESTADOS_CARGUE: Record<EstadoCargue, string> = {
  reservado: "Reservado",
  parcial: "Reserva parcial",
  disponible: "Disponible",
  en_camino: "En camino",
  por_ubicar: "Por ubicar",
  no_disponible: "Enfermo o en tratamiento",
  sin_stock: "Sin stock",
};

// --- AUNAP ---

export type EspecieAunap = {
  id: string;
  codigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  amazonia: boolean;
  orinoquia: boolean;
  magdalena: boolean;
  pacifico: boolean;
  caribe: boolean;
  orden: string | null;
  familia: string | null;
  activo: boolean;
  productos: number;
};

export type ProductoAunap = {
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  grupoNombre: string | null;
  activo: boolean;
  especieAunapId: string | null;
  aunapCodigo: string | null;
  aunapNombreCientifico: string | null;
  aunapNombreComun: string | null;
  aunapFamilia: string | null;
};

export type FilaAunap = {
  especieAunapId: string;
  codigo: string;
  nombreCientifico: string;
  nombreComun: string | null;
  familia: string | null;
  productos: string[];
  solicitado: number;
  autorizado: number | null;
  empacado: number;
  estado: "sin_permiso" | "no_autorizada" | "excede" | "ok";
};

/** Trámites del embarque: proforma, VUCE (numero = TM, fecha = aprobación), DEX, factura DIAN y CITES. */
export type Tramites = {
  numero: string | null;
  fecha: string | null;
  notas: string | null;
  actualizadoEn: string;
  vuceFechaSolicitud: string | null;
  proformaNumero: string | null;
  proformaFecha: string | null;
  dexNumero: string | null;
  facturaDian: string | null;
  citesNumero: string | null;
  citesFecha: string | null;
};

export type ResumenAunap = {
  permiso: Tramites | null;
  filas: FilaAunap[];
  sinCodigo: { productoId: string; productoCodigo: string; nombreCientifico: string; cantidad: number }[];
  hayEmpaque: boolean;
  avisos: string[];
  /** Lo que llevará la proforma: especies con código, agrupadas por especie AUNAP, con el valor real del pedido. */
  proforma: LineaProforma[] | null;
};

export type LineaProforma = {
  codigo: string;
  familia: string;
  nombreCientifico: string;
  nombreComun: string;
  cantidad: number;
  total: number;
  precioPromedio: number;
};

const genero = (nombre: string) => nombre.trim().split(/\s+/)[0]?.toLowerCase() ?? "";
/** Entrada genérica de la resolución: «Panaque sp.», «Crenicichla sp. 1». */
const esGenerica = (nombre: string) => /\ssp\.?(\s|$)/i.test(nombre);
/** Producto aún sin describir: «Panaque Sp. L191», «Leporacanthicus Cf. Galaxias», «Ancistrus L-213». */
const sinDescribir = (nombre: string) => /\s(sp|cf|aff)\.?(\s|$)|\bL-?\d+\b/i.test(nombre);
/** Género y especie normalizados; tolera la terminación -i/-ii (agassizi = agassizii). */
const binomio = (nombre: string) =>
  nombre.trim().toLowerCase().split(/\s+/).slice(0, 2).map((p) => p.replace(/ii$/, "i")).join(" ");

/**
 * Códigos AUNAP que pueden ser legítimamente los del producto: la misma especie (con tolerancia de ortografía) o, si el
 * producto aún no está descrito (sp., cf., número L), la entrada genérica de su género («Panaque sp.»). Nunca otra especie
 * ya descrita del mismo género. Son sugerencias: la persona confirma.
 */
export function sugerenciasAunap(nombreCientifico: string, especies: EspecieAunap[], maximo = 6): EspecieAunap[] {
  const g = genero(nombreCientifico);
  if (!g) return [];
  const propio = binomio(nombreCientifico);
  const generico = sinDescribir(nombreCientifico);
  return especies
    .filter(
      (e) =>
        e.activo &&
        genero(e.nombreCientifico) === g &&
        ((!generico && binomio(e.nombreCientifico) === propio) || (generico && esGenerica(e.nombreCientifico))),
    )
    .sort((a, b) => a.nombreCientifico.localeCompare(b.nombreCientifico, "es"))
    .slice(0, maximo);
}

export const ESTADOS_AUNAP: Record<FilaAunap["estado"], string> = {
  sin_permiso: "Sin VUCE",
  no_autorizada: "No autorizada",
  excede: "Excede",
  ok: "Dentro",
};

/** Cuencas en las que la resolución autoriza la especie. */
export const cuencasAunap = (e: Pick<EspecieAunap, "amazonia" | "orinoquia" | "magdalena" | "pacifico" | "caribe">) =>
  [e.amazonia && "Amazonía", e.orinoquia && "Orinoquía", e.magdalena && "Magdalena", e.pacifico && "Pacífico", e.caribe && "Caribe"].filter(Boolean).join(", ");

// --- Informe mensual AUNAP ---

export type MunicipioAunap = { id: number; departamento: string; municipio: string; cuenca: string };

export type CentroAunap = {
  centroAcopioId: string;
  centroNombre: string;
  cuencaInterna: string;
  municipioAunapId: number | null;
  departamento: string | null;
  municipio: string | null;
  cuenca: string | null;
  /** No se reporta (criadero). */
  excluir: boolean;
};

export type ParametrosAunap = {
  representanteLegal: string | null;
  resolucion: string | null;
  vigenciaDesde: string | null;
  vigenciaHasta: string | null;
  direccion: string | null;
  correo: string | null;
  telefono: string | null;
  actualizadoEn: string | null;
};

export type FilaInformeAunap = {
  embarqueId: string;
  embarqueCodigo: string;
  codigo: string;
  familia: string | null;
  nombreCientifico: string;
  nombreComun: string | null;
  departamento: string | null;
  municipio: string | null;
  cuenca: string | null;
  unidades: number;
  ciudad: string | null;
  pais: string | null;
  fechaExportacion: string;
  dexNumero: string | null;
  vuceNumero: string | null;
  vuceFecha: string | null;
  facturaDian: string | null;
  citesNumero: string | null;
  citesFecha: string | null;
};

export type InformeAunap = {
  anio: number;
  mes: number;
  razonSocial: string;
  parametros: ParametrosAunap;
  filas: FilaInformeAunap[];
  avisos: { embarqueId: string; embarqueCodigo: string; texto: string }[];
  excluidosCriadero: number;
  embarques: number;
};

// --- Empaque ---

export type EstandarEmpaque = {
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreEspanol: string | null;
  talla: string | null;
  grupoNombre: string;
  /** Peces por bolsa del catálogo (lo que se usa sin estándar). */
  bolsaMin: number | null;
  bolsaMax: number | null;
  tieneEstandar: boolean;
  tipoBolsaId: string | null;
  tipoBolsaNombre: string | null;
  pecesMin: number | null;
  pecesMax: number | null;
  litrosAgua: number | null;
  notas: string | null;
  revisado: boolean;
  aditivos: string[];
  actualizadoEn: string | null;
};

export type BolsaEmpaque = {
  tipoBolsaId: string;
  nombre: string;
  tamano: string | null;
  porcion: number;
  costoCop: number;
  litrosAgua: number | null;
  activo: boolean;
};

export type AditivoEmpaque = {
  medicamentoId: string;
  codigo: string;
  nombre: string;
  unidad: string;
  dosisCantidad: number;
  dosisBase: number;
  costoCopUnidad: number | null;
  fuente: string | null;
};

export type CostosEmpaque = {
  parametros: { costoHeatPackCop: number | null; costoOxigenoBolsaCop: number | null; actualizadoEn: string | null };
  bolsas: BolsaEmpaque[];
  aditivos: AditivoEmpaque[];
};

export type CostoEmpaqueEmbarque = {
  conceptos: { concepto: string; cantidad: number; unidad: string; costoUnitario: number | null; total: number | null }[];
  total: number;
  faltantes: string[];
  fueraDeEstandar: { numeroCaja: number; productoCodigo: string; texto: string }[];
  peces: number;
  costoPorPez: number | null;
};

export type DoaEmpaque = {
  productoId: string;
  productoCodigo: string;
  nombreCientifico: string;
  nombreEspanol: string | null;
  talla: string | null;
  tipoBolsaId: string | null;
  tipoBolsaNombre: string | null;
  pecesPorBolsa: number;
  embarques: number;
  bolsas: number;
  peces: number;
  doa: number;
  porcentajeDoa: number;
};

export const pesos = (v: number | null | undefined) => (v == null ? "—" : `$${Math.round(v).toLocaleString("es-CO")}`);
