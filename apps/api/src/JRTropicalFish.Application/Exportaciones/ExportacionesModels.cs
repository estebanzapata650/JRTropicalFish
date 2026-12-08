namespace JRTropicalFish.Application.Exportaciones;

// Los *Fila / *Info se construyen por posición desde las funciones de la migración FuncionesExportaciones:
// el orden de los parámetros = el orden de columnas de su RETURNS TABLE.

// --- Configuración ---

public sealed record DatosEmpresaInfo(
    string RazonSocial,
    string? Nit,
    string? Direccion,
    string? CiudadPais,
    string? Telefono,
    string? Email,
    string? SitioWeb,
    string? Banco,
    string? Swift,
    string? CuentaBancaria,
    string? Beneficiario,
    string? DireccionBanco,
    string? FirmanteNombre,
    string? FirmanteCargo,
    string? FirmanteTelefono,
    string? LogoClave,
    DateTime? ActualizadoEn);

public sealed record GuardarDatosEmpresaRequest(
    string? RazonSocial,
    string? Nit,
    string? Direccion,
    string? CiudadPais,
    string? Telefono,
    string? Email,
    string? SitioWeb,
    string? Banco,
    string? Swift,
    string? CuentaBancaria,
    string? Beneficiario,
    string? DireccionBanco,
    string? FirmanteNombre,
    string? FirmanteCargo,
    string? FirmanteTelefono);

/// <summary>Tarifas de flete (USD). También es la copia que guarda cada embarque.</summary>
public sealed record TarifasFleteInfo(
    decimal TarifaKgJr,
    decimal TarifaKgCliente,
    decimal FuelKg,
    decimal JpFeeKg,
    decimal VscKg,
    decimal VscMinimo,
    decimal DbcPorcentaje,
    decimal DbcMinimo,
    decimal DfPorcentaje,
    decimal DfMinimo,
    decimal DueAgentJr,
    decimal DueAgentCliente,
    decimal DueCarrier);

public sealed record TipoCajaFila(
    Guid Id, string Nombre, string DescripcionFactura, decimal CostoCop, decimal PrecioUsd, decimal KgPorCaja, int Pisos, int Orden, bool Activo);

public sealed record TipoBolsaFila(Guid Id, string Nombre, string? Tamano, decimal Porcion, decimal CostoCop, int Orden, bool Activo);

public sealed record CargoFila(string Codigo, string Nombre, decimal PrecioUsd, int Orden);

public sealed record ConfiguracionExportacion(
    DatosEmpresaInfo Empresa,
    TarifasFleteInfo Tarifas,
    IReadOnlyList<TipoCajaFila> Cajas,
    IReadOnlyList<TipoBolsaFila> Bolsas,
    IReadOnlyList<CargoFila> Cargos);

/// <param name="Id">Nulo para crear uno nuevo.</param>
public sealed record GuardarTipoCaja(
    Guid? Id, string? Nombre, string? DescripcionFactura, decimal CostoCop, decimal PrecioUsd, decimal KgPorCaja, int Pisos, bool Activo);

public sealed record GuardarTipoBolsa(Guid? Id, string? Nombre, string? Tamano, decimal Porcion, decimal CostoCop, bool Activo);

public sealed record GuardarCargo(string? Codigo, string? Nombre, decimal PrecioUsd);

public sealed record ClienteExportacionInfo(
    Guid ClienteId, string? Direccion, string? Eori, string FormatoFactura, Guid? ListaPreciosId, decimal DescuentoPeces);

public sealed record GuardarClienteExportacionRequest(
    string? Direccion, string? Eori, string? FormatoFactura, Guid? ListaPreciosId, decimal DescuentoPeces);

// --- Embarque ---

public sealed record CajaCantidad(Guid TipoCajaId, int Cantidad);

/// <summary>Cargo del embarque (copia editable del catálogo): cantidad y precio propios.</summary>
public sealed record CargoEmbarque(string Codigo, string Nombre, int Cantidad, decimal Precio);

public sealed record EmbarqueFila(
    Guid Id,
    string Codigo,
    Guid VentaId,
    string VentaCodigo,
    Guid? PedidoClienteId,
    string? PedidoCodigo,
    Guid ClienteId,
    string ClienteNombre,
    Guid ComercialId,
    string ComercialNombre,
    string Estado,
    Guid? ListaPreciosId,
    string? ListaNombre,
    decimal DescuentoPeces,
    string? Aerolinea,
    string? Ruta,
    string? Awb,
    string? Destino,
    DateTime? SalidaVuelo,
    DateTime? LlegadaVuelo,
    DateOnly? FechaDespacho,
    string? PreinvoiceNumero,
    DateOnly? PreinvoiceFecha,
    string FormatoFactura,
    int? FacturaNumero,
    DateOnly? FacturaFecha,
    DateOnly? NotaCreditoFecha,
    decimal? AwbValor,
    decimal AnticipoRecibido,
    string Tarifas,
    string Cargos,
    string CajasEstimadas,
    string CajasReales,
    string? Notas,
    int Lineas,
    int Unidades,
    int CajasEmpacadas,
    DateTime CreadoEn);

public sealed record EmbarqueLineaFila(
    Guid Id,
    int Orden,
    Guid ProductoId,
    string ProductoCodigo,
    string NombreCientifico,
    string? NombreComun,
    string? NombreEspanol,
    string? Talla,
    int Cantidad,
    decimal Precio,
    decimal FraccionCaja,
    string? Empaque,
    string? Nota)
{
    public decimal Total => Math.Round(Cantidad * Precio, 2);
}

public sealed record EmbarqueEmpaqueFila(
    Guid Id,
    int NumeroCaja,
    int Orden,
    Guid ProductoId,
    string ProductoCodigo,
    string NombreCientifico,
    string? NombreComun,
    string? NombreFactura,
    Guid? TipoBolsaId,
    string? TipoBolsaNombre,
    decimal? TipoBolsaPorcion,
    decimal? TipoBolsaCosto,
    int Bolsas,
    int PecesPorBolsa,
    decimal Precio,
    int Doa,
    int DoaAdicional,
    int DoaFinal,
    string? Nota)
{
    public int Cantidad => Bolsas * PecesPorBolsa;

    public decimal Total => Math.Round(Cantidad * Precio, 2);

    /// <summary>Muertos reportados por el cliente (DOA + ADD + FINAL de la factura JRCH).</summary>
    public int Muertos => Doa + DoaAdicional + DoaFinal;

    /// <summary>"2 (Expo) * 45", como en la lista de empaque del Excel.</summary>
    public string EmpaqueTexto => ReglasEmbarque.TextoEmpaque(Bolsas, TipoBolsaNombre, PecesPorBolsa);

    /// <summary>Fracción de caja que ocupa (box sum de la factura V2).</summary>
    public decimal FraccionCaja => (TipoBolsaPorcion ?? 0) * Bolsas;
}

public sealed record DocumentoEmbarqueFila(Guid Id, string Tipo, string Numero, string ArchivoClave, string? GeneradoPor, DateTime CreadoEn);

public sealed record EnvioDocumentoFila(
    Guid Id, string TipoDocumento, string Para, string Asunto, string Proveedor, bool Exitoso, bool LlegoAlDestinatario,
    string? Error, string? EnviadoPor, DateTime CreadoEn);

public sealed record EmbarqueDetalle(
    EmbarqueFila Embarque,
    TarifasFleteInfo Tarifas,
    IReadOnlyList<CargoEmbarque> Cargos,
    IReadOnlyList<CajaCantidad> CajasEstimadas,
    IReadOnlyList<CajaCantidad> CajasReales,
    IReadOnlyList<EmbarqueLineaFila> Lineas,
    IReadOnlyList<EmbarqueEmpaqueFila> Empaque,
    IReadOnlyList<DocumentoEmbarqueFila> Documentos,
    IReadOnlyList<EnvioDocumentoFila> Envios,
    CalculosEmbarque Calculos,
    string? ClienteEmail,
    string? ClienteWhatsapp,
    IReadOnlyList<EmbarqueAdicionFila> Adiciones,
    PedidoDelEmbarque? Pedido,
    JRTropicalFish.Application.Crm.PagoVentaResumen? Pago = null,
    IReadOnlyDictionary<Guid, string>? CodigosAunap = null,
    OrdenCargue? Cargue = null,
    IReadOnlyList<EmbarqueReclamoFila>? Reclamos = null,
    IReadOnlyList<JRTropicalFish.Application.Crm.PagoVentaFila>? Abonos = null,
    IReadOnlyList<JRTropicalFish.Application.Crm.CreditoVentaFila>? Creditos = null,
    IReadOnlyList<JRTropicalFish.Application.Crm.CreditoDisponible>? CreditosDisponibles = null);

/// <summary>El pedido de cliente del embarque visto desde exportaciones: cuánto despachó bodega (total y por especie).</summary>
public sealed record PedidoDelEmbarque(
    Guid Id, string Codigo, string Estado, int Unidades, int Despachadas, IReadOnlyList<DespachadoEspecie> PorEspecie);

public sealed record DespachadoEspecie(Guid ProductoId, int Pedida, int Despachada);

/// <summary>Adición después de aprobada la preinvoice (no cambia la preinvoice; va al pedido y, por el empaque, a la factura).</summary>
public sealed record EmbarqueAdicionFila(
    Guid Id,
    Guid ProductoId,
    string ProductoCodigo,
    string NombreCientifico,
    string? NombreComun,
    string? Talla,
    int Cantidad,
    decimal Precio,
    string Motivo,
    string? RegistradaPor,
    DateTime CreadoEn)
{
    public decimal Total => Math.Round(Cantidad * Precio, 2);
}

/// <param name="Precio">Vacío = el de la preinvoice para esa especie o, si no estaba, el de la lista del embarque.</param>
public sealed record AgregarAdicionRequest(Guid ProductoId, int Cantidad, decimal? Precio, string? Motivo);

/// <summary>Especie, cantidad, precio y nota: lo mínimo para armar las líneas del pedido de cliente.</summary>
public sealed record LineaCantidadPrecio(Guid ProductoId, int Cantidad, decimal Precio, string? Nota);

// --- Requests ---

public sealed record CrearEmbarqueRequest(Guid VentaId);

public sealed record GuardarEmbarqueRequest(
    Guid? ListaPreciosId,
    decimal DescuentoPeces,
    string? Aerolinea,
    string? Ruta,
    string? Awb,
    string? Destino,
    DateTime? SalidaVuelo,
    DateTime? LlegadaVuelo,
    DateOnly? FechaDespacho,
    string? FormatoFactura,
    decimal? AwbValor,
    decimal AnticipoRecibido,
    TarifasFleteInfo? Tarifas,
    IReadOnlyList<CargoEmbarque>? Cargos,
    IReadOnlyList<CajaCantidad>? CajasEstimadas,
    IReadOnlyList<CajaCantidad>? CajasReales,
    string? Notas);

public sealed record LineaEmbarqueRequest(Guid ProductoId, int Cantidad, decimal? Precio, decimal FraccionCaja, string? Empaque, string? Nota);

public sealed record GuardarLineasRequest(IReadOnlyList<LineaEmbarqueRequest>? Lineas);

public sealed record FilaEmpaqueRequest(
    int NumeroCaja, Guid ProductoId, string? NombreFactura, Guid? TipoBolsaId, int Bolsas, int PecesPorBolsa, decimal? Precio, string? Nota);

public sealed record GuardarEmpaqueRequest(IReadOnlyList<FilaEmpaqueRequest>? Filas);

public sealed record DoaFilaRequest(Guid Id, int Doa, int DoaAdicional, int DoaFinal);

public sealed record GuardarDoaRequest(IReadOnlyList<DoaFilaRequest>? Filas);

/// <summary>Cambio de estado manual. <c>Motivo</c> es obligatorio al reabrir (volver a un paso anterior).</summary>
public sealed record CambiarEstadoEmbarqueRequest(string? EstadoActual, string? Estado, string? Motivo = null);

/// <summary>
/// Envío de un documento al cliente. <c>Canal</c> «correo» (por defecto) lo manda con el PDF adjunto; «whatsapp» solo deja
/// el registro: el PDF se descarga y se adjunta a mano en el chat (WhatsApp no recibe adjuntos por enlace).
/// </summary>
public sealed record EnviarDocumentoRequest(string? Para, string? Mensaje, string? Canal = null);

// --- Cálculos (ReglasEmbarque) ---

public sealed record LineaCargo(string Descripcion, decimal Cantidad, decimal Precio)
{
    public decimal Total => Math.Round(Cantidad * Precio, 2);
}

public sealed record CalculoPreinvoice(
    int Unidades,
    decimal SubtotalPeces,
    decimal Descuento,
    IReadOnlyList<LineaCargo> Cargos,
    decimal AwbEstimado,
    decimal Total,
    decimal CajasSugeridas,
    decimal AnticipoPeces,
    decimal AnticipoAwb)
{
    /// <summary>Saldo a favor de un pedido anterior del cliente ya aplicado a esta venta: se descuenta del anticipo.</summary>
    public decimal CreditoAplicado { get; init; }

    public decimal Anticipo => Math.Max(0, AnticipoPeces + AnticipoAwb - CreditoAplicado);
}

public sealed record PesoCajas(string Descripcion, int Cajas, decimal KgPorCaja)
{
    public decimal Kg => Cajas * KgPorCaja;
}

public sealed record CalculoFlete(
    IReadOnlyList<PesoCajas> Pesos,
    decimal Kg,
    decimal CargoTarifa,
    decimal CargoFuel,
    decimal CargoJp,
    decimal Vsc,
    decimal Dbc,
    decimal Df,
    decimal DueAgent,
    decimal DueCarrier,
    decimal Total)
{
    public decimal CargoPeso => CargoTarifa + CargoFuel + CargoJp;

    public decimal OtrosVariables => Vsc + Dbc + Df;
}

public sealed record FilaOrdenCargue(
    int Orden, string ProductoCodigo, string Especie, int Cantidad, string? Empaque, string? Nota, decimal FraccionCaja,
    decimal Acumulado, int? CajaInicio, int? CajaFin)
{
    /// <summary>"13 - 14", "7" o "—" (sin fracción de caja asignada).</summary>
    public string Cajas => CajaInicio is null ? "—" : CajaInicio == CajaFin ? $"{CajaInicio}" : $"{CajaInicio} - {CajaFin}";
}

public sealed record CalculoFactura(
    int Unidades,
    int Cajas,
    decimal SubtotalPeces,
    decimal Descuento,
    IReadOnlyList<LineaCargo> Cargos,
    decimal Awb,
    bool AwbEstimado,
    decimal Total,
    decimal CostoBolsasCop);

public sealed record LineaNotaCredito(string ProductoCodigo, string NombreCientifico, string? NombreComun, int Muertos, decimal Precio)
{
    public decimal Total => Math.Round(Muertos * Precio, 2);
}

/// <summary>
/// Nota crédito: muertos (DOA) por su precio más los ajustes de precio por reclamo, menos el descuento de la factura.
/// </summary>
public sealed record CalculoNotaCredito(
    IReadOnlyList<LineaNotaCredito> Lineas,
    int Muertos,
    IReadOnlyList<EmbarqueReclamoFila> Reclamos,
    decimal SubtotalDoa,
    decimal SubtotalReclamos,
    decimal Subtotal,
    decimal Descuento,
    decimal Total);

/// <summary>Ajuste de precio por reclamo (fn_embarque_reclamos). Crédito = peces × (facturado − acordado).</summary>
public sealed record EmbarqueReclamoFila(
    Guid Id,
    Guid ProductoId,
    string ProductoCodigo,
    string NombreCientifico,
    string? NombreComun,
    Guid MotivoId,
    string Motivo,
    int Peces,
    decimal PrecioFacturado,
    decimal PrecioNuevo,
    string? Nota,
    string? RegistradoPor,
    DateTime CreadoEn)
{
    public decimal Credito => Math.Round(Peces * (PrecioFacturado - PrecioNuevo), 2);
}

/// <param name="PrecioFacturado">El precio de una fila del empaque de esa especie (con el que se facturó).</param>
public sealed record CrearReclamoRequest(Guid ProductoId, Guid MotivoId, int Peces, decimal PrecioFacturado, decimal PrecioNuevo, string? Nota);

/// <summary>
/// Balance con el cliente: factura − nota crédito − lo recibido. Lo recibido sale de la venta en el CRM: los abonos, más el
/// saldo a favor traído de pedidos anteriores, menos el que se llevó de esta venta a otros pedidos.
/// </summary>
public sealed record CalculoBalance(decimal Factura, decimal NotaCredito, decimal Abonos, decimal CreditoRecibido, decimal CreditoTrasladado)
{
    public decimal Recibido => Abonos + CreditoRecibido - CreditoTrasladado;

    /// <summary>Saldo a favor de JR (positivo) o del cliente (negativo).</summary>
    public decimal Saldo => Factura - NotaCredito - Recibido;
}

public sealed record CalculosEmbarque(
    CalculoPreinvoice Preinvoice,
    CalculoFlete Flete,
    IReadOnlyList<FilaOrdenCargue> OrdenCargue,
    CalculoFactura Factura,
    CalculoNotaCredito NotaCredito,
    CalculoBalance Balance);

// --- Auditoría ---

public sealed record EmbarqueAuditable(
    string Estado,
    string? Lista,
    decimal DescuentoPeces,
    string? Aerolinea,
    string? Ruta,
    string? Awb,
    string? Destino,
    DateTime? SalidaVuelo,
    DateTime? LlegadaVuelo,
    DateOnly? FechaDespacho,
    string FormatoFactura,
    decimal? AwbValor,
    decimal AnticipoRecibido,
    string Tarifas,
    string Cargos,
    string CajasEstimadas,
    string CajasReales,
    string? Notas);

// --- Orden de cargue (manual, la arma bodega) ---

/// <summary>Lo que bodega guardó para una especie (fn_embarque_cargue).</summary>
public sealed record EmbarqueCargueFila(
    Guid ProductoId,
    int Orden,
    string? Caja,
    decimal? Cajas,
    Guid? TipoBolsaId,
    string? TipoBolsa,
    string? CantidadBolsa,
    string? Nota,
    string? ActualizadoPor,
    DateTime ActualizadoEn);

/// <summary>Tipo de bolsa del estándar de empaque de un producto del embarque (fn_cargue_bolsas_estandar).</summary>
public sealed record BolsaEstandarFila(Guid ProductoId, Guid TipoBolsaId, string TipoBolsa);

/// <summary>Lo reservado de una especie en un acuario para el pedido del embarque.</summary>
public sealed record ReservaCargue(Guid ProductoId, string AcuarioCodigo, int Cantidad);

/// <summary>
/// Una especie del pedido (preinvoice + adiciones) con lo que bodega escribió para cargarla. Los acuarios salen de las
/// reservas de despacho del pedido: no se escriben a mano.
/// </summary>
public sealed record FilaCargue(
    Guid ProductoId,
    string ProductoCodigo,
    string Especie,
    string NombreCientifico,
    string? Talla,
    int CantidadPreinvoice,
    int CantidadAdicion,
    string? Caja,
    decimal? Cajas,
    Guid? TipoBolsaId,
    string? TipoBolsa,
    string? CantidadBolsa,
    int Reservado,
    string? Acuarios,
    string? Nota)
{
    public int Cantidad => CantidadPreinvoice + CantidadAdicion;
}

public sealed record OrdenCargue(IReadOnlyList<FilaCargue> Filas, string? ActualizadoPor, DateTime? ActualizadoEn)
{
    public decimal TotalCajas => Filas.Sum(f => f.Cajas ?? 0);
}

/// <param name="Filas">En el orden en que se cargan (el índice es la posición).</param>
public sealed record GuardarOrdenCargueRequest(IReadOnlyList<LineaCargueRequest>? Filas);

public sealed record LineaCargueRequest(
    Guid ProductoId, string? Caja, decimal? Cajas, Guid? TipoBolsaId, string? CantidadBolsa, string? Nota);

// --- Disponibilidad para la orden de cargue: qué hay, en qué acuario y qué viene en camino ---

/// <summary>
/// Existencia de una especie del pedido en un lote y acuario (fn_cargue_disponibilidad). <c>AcuarioId</c> nulo = por
/// ubicar. <c>Liberacion</c> no nula = acuario en tratamiento o en retiro: no se reserva.
/// </summary>
public sealed record AcuarioCargueFila(
    Guid ProductoId,
    Guid LineaId,
    Guid LoteId,
    string LoteCodigo,
    Guid? AcuarioId,
    string? AcuarioCodigo,
    string Condicion,
    int Cantidad,
    int DiasEnBodega,
    int ReservadoEste,
    int ReservadoOtros,
    DateOnly? Liberacion)
{
    /// <summary>Hasta cuánto puede reservar esta línea aquí: sano, en acuario sin tratamiento, menos lo reservado a otros.</summary>
    public int Reservable =>
        Condicion == "sano" && AcuarioId is not null && Liberacion is null ? Math.Max(0, Cantidad - ReservadoOtros) : 0;
}

/// <summary>Lo pendiente de llegar de una especie en pedidos a proveedor (fn_cargue_en_camino).</summary>
public sealed record EnCaminoCargueFila(
    Guid ProductoId, string PedidoCodigo, string ProveedorNombre, DateOnly? FechaEstimadaLlegada, string Estado, int Pendiente);

/// <summary>Estado de una especie para la orden de cargue, con sus acuarios y lo que viene en camino.</summary>
/// <param name="Libre">Sano en acuario sin tratamiento que nadie ha reservado.</param>
/// <param name="NoDisponible">Enfermo o en acuario en tratamiento/retiro.</param>
public sealed record DisponibilidadEspecieCargue(
    Guid ProductoId,
    Guid? LineaId,
    int Cantidad,
    int Reservado,
    int Libre,
    int PorUbicar,
    int NoDisponible,
    int EnCamino,
    string Estado,
    IReadOnlyList<AcuarioCargueFila> Acuarios,
    IReadOnlyList<EnCaminoCargueFila> Pedidos);

/// <param name="PuedeReservar">El pedido del cliente está confirmado o en preparación.</param>
/// <param name="Motivo">Por qué no se puede reservar (sin pedido, pedido en otro estado).</param>
public sealed record DisponibilidadCargue(bool PuedeReservar, string? Motivo, IReadOnlyList<DisponibilidadEspecieCargue> Especies);
