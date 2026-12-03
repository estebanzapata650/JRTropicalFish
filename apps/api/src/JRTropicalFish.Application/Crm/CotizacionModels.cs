namespace JRTropicalFish.Application.Crm;

// Cotizaciones y listado de disponibilidad. Dapper construye por posición y nombre: el orden y el nombre de cada record
// = las columnas del RETURNS TABLE en la migración FuncionesCotizaciones.

public sealed record CotizacionFila(
    Guid Id,
    string Codigo,
    Guid OportunidadId,
    string OportunidadCodigo,
    Guid ClienteId,
    string ClienteNombre,
    string? ClienteEmail,
    Guid ComercialId,
    string ComercialNombre,
    string TipoVenta,
    string Etapa,
    int Version,
    DateOnly Fecha,
    DateOnly? ValidaHasta,
    string Moneda,
    Guid? ListaPreciosId,
    string? ListaNombre,
    string Estado,
    string? Notas,
    DateTime? EnviadaEn,
    DateTime? RespondidaEn,
    Guid? VentaId,
    string? VentaCodigo,
    int Lineas,
    int Peces,
    decimal Total,
    DateTime CreadoEn);

public sealed record CotizacionLineaFila(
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
    string? Nota)
{
    public decimal Total => Math.Round(Cantidad * Precio, 2);
}

public sealed record CotizacionDetalle(CotizacionFila Cotizacion, IReadOnlyList<CotizacionLineaFila> Lineas);

/// <summary>Una especie del listado de disponibilidad: lo libre en bodega y lo que ofrecen los proveedores (por confirmar).</summary>
public sealed record DisponibilidadFila(
    Guid ProductoId,
    string ProductoCodigo,
    string GrupoNombre,
    string NombreCientifico,
    string? NombreComun,
    string? NombreEspanol,
    string? Talla,
    int? BolsaMin,
    int? BolsaMax,
    int EnBodega,
    int Comprometido,
    int Proveedores,
    decimal? Precio)
{
    /// <summary>Lo que se puede ofrecer de bodega: lo sano menos lo comprometido en pedidos activos.</summary>
    public int Libre => Math.Max(0, EnBodega - Comprometido);
}

public sealed record ListadoDisponibilidad(
    Guid ListaPreciosId, string ListaNombre, string Moneda, Guid? ClienteId, string? ClienteNombre, IReadOnlyList<DisponibilidadFila> Filas);

// --- Peticiones ---

/// <param name="Precio">Vacío = el de la lista de precios de la cotización.</param>
public sealed record LineaCotizacionRequest(Guid ProductoId, int Cantidad, decimal? Precio, string? Nota);

/// <param name="NuevaOportunidad">Al crear: si viene, se crea la oportunidad (en Pre-invoice) junto con la cotización y se
/// ignora <paramref name="OportunidadId"/>.</param>
public sealed record GuardarCotizacionRequest(
    Guid OportunidadId,
    Guid? ListaPreciosId,
    DateOnly? ValidaHasta,
    string? Notas,
    IReadOnlyList<LineaCotizacionRequest>? Lineas,
    NuevaOportunidadRequest? NuevaOportunidad = null);

/// <summary>Oportunidad que nace con la cotización: cliente, tipo de venta, moneda y (si quien cotiza asigna) el comercial.</summary>
public sealed record NuevaOportunidadRequest(Guid ClienteId, string? TipoVenta, string? Moneda, Guid? ComercialId);

/// <param name="Para">Correo del cliente; vacío = el de su ficha. <paramref name="EnviarCorreo"/> falso = solo se marca como enviada (WhatsApp…).</param>
public sealed record EnviarCotizacionRequest(bool EnviarCorreo, string? Para, string? Mensaje);

/// <summary>Lo que pide «Ganar» de la oportunidad: el cliente aprobó y se registra el pago.</summary>
public sealed record AprobarCotizacionRequest(DateOnly? FechaPagoConfirmado, string? OrigenCanal, decimal? Trm, string? EstadoPago);

public sealed record CotizacionAprobada(
    Guid VentaId, string VentaCodigo, Guid? PedidoId, string? PedidoCodigo, Guid? EmbarqueId, string? EmbarqueCodigo, IReadOnlyList<string> Avisos);

public sealed record EnviarDisponibilidadRequest(Guid ClienteId, Guid? ListaPreciosId, Guid? OportunidadId, string? Para, string? Mensaje);

public sealed record ArchivoDescarga(byte[] Contenido, string Nombre, string TipoContenido);
