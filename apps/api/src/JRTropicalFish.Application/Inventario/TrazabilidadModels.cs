namespace JRTropicalFish.Application.Inventario;

// Certificado de trazabilidad de un pedido de cliente. Los *Fila se construyen por posición desde las funciones de la
// migración CertificadoTrazabilidad (orden y nombre de columnas = parámetros del record).

/// <summary>
/// Un lote despachado en el pedido: de dónde vino, cuándo entró, cuándo salió y cuánto estuvo en aclimatación y cuarentena
/// (medido del kardex hasta el despacho).
/// </summary>
public sealed record TrazabilidadLoteFila(
    Guid LoteId,
    string LoteCodigo,
    Guid ProductoId,
    string ProductoCodigo,
    string NombreCientifico,
    string? NombreComun,
    string? Talla,
    string? CentroNombre,
    string? CuencaNombre,
    string? Procedencia,
    DateOnly FechaIngreso,
    DateTime DespachadoEn,
    int Cantidad,
    decimal DiasAclimatacion,
    decimal DiasCuarentena);

/// <summary>
/// Un registro de sanidad o alimentación que toca al lote: lo aplicado en los acuarios donde estuvo mientras estuvo allí
/// (<see cref="ClasesTrazabilidad"/>), o una línea de su dieta.
/// </summary>
public sealed record TrazabilidadSanidadFila(
    Guid LoteId,
    string Clase,
    DateOnly? Fecha,
    DateTime? Momento,
    string? Categoria,
    string Nombre,
    string? Detalle,
    int? Veces,
    decimal? Cantidad);

public static class ClasesTrazabilidad
{
    /// <summary>Medicamento aplicado en un tratamiento (preventivo o curativo). Categoría = tipo del protocolo.</summary>
    public const string Medicacion = "medicacion";

    /// <summary>Plan de fortalecimiento (vitaminas, minerales, probióticos) registrado en Mi día.</summary>
    public const string Fortalecimiento = "fortalecimiento";

    /// <summary>Ronda de alimentación registrada. Categoría = tipo de alimento.</summary>
    public const string Alimentacion = "alimentacion";

    /// <summary>Línea de la dieta de la especie (la del producto reemplaza la del grupo).</summary>
    public const string Dieta = "dieta";
}
