using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Application.Crm;

/// <summary>Cotizaciones y listado de disponibilidad (migración FuncionesCotizaciones).</summary>
public interface ICotizacionRepository
{
    Task<IReadOnlyList<CotizacionFila>> ListarAsync(Guid? comercialId, Guid? oportunidadId, CancellationToken ct = default);

    Task<CotizacionFila?> ObtenerAsync(Guid id, CancellationToken ct = default);

    Task<CotizacionFila?> AprobadaDeVentaAsync(Guid ventaId, CancellationToken ct = default);

    Task<IReadOnlyList<CotizacionLineaFila>> LineasAsync(Guid id, CancellationToken ct = default);

    Task<int> SiguienteVersionAsync(Guid oportunidadId, CancellationToken ct = default);

    /// <summary>Crea o reemplaza (solo en borrador; si no, JR001).</summary>
    Task<FallaBaseDatos?> GuardarAsync(Cotizacion cotizacion, bool esNueva, IReadOnlyList<CotizacionLinea> lineas, DateTime fecha, CancellationToken ct = default);

    /// <summary>Comparar y escribir (JR001 si cambió). Al pasar a enviada, la enviada anterior queda reemplazada.</summary>
    Task<FallaBaseDatos?> CambiarEstadoAsync(Guid id, string esperado, string nuevo, Guid? ventaId, DateTime fecha, CancellationToken ct = default);

    Task<FallaBaseDatos?> EliminarAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<DisponibilidadFila>> DisponibilidadAsync(Guid listaPreciosId, CancellationToken ct = default);
}
