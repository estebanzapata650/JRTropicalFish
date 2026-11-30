using System.Text.Json;
using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Domain.Crm;
using JRTropicalFish.Infrastructure.Persistence;

namespace JRTropicalFish.Infrastructure.Repositories;

public class CotizacionRepository(PostgresConnectionFactory conexiones) : RepositorioInventario(conexiones), ICotizacionRepository
{
    public Task<IReadOnlyList<CotizacionFila>> ListarAsync(Guid? comercialId, Guid? oportunidadId, CancellationToken ct = default) =>
        ListarAsync<CotizacionFila>("SELECT * FROM fn_cotizaciones_listar(@Comercial::uuid, @Oportunidad::uuid)",
            new { Comercial = comercialId, Oportunidad = oportunidadId }, ct);

    public Task<CotizacionFila?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        UnoAsync<CotizacionFila>("SELECT * FROM fn_cotizacion_por_id(@Id::uuid)", new { Id = id }, ct);

    public Task<CotizacionFila?> AprobadaDeVentaAsync(Guid ventaId, CancellationToken ct = default) =>
        UnoAsync<CotizacionFila>("SELECT * FROM fn_cotizacion_por_venta(@Id::uuid)", new { Id = ventaId }, ct);

    public Task<IReadOnlyList<CotizacionLineaFila>> LineasAsync(Guid id, CancellationToken ct = default) =>
        ListarAsync<CotizacionLineaFila>("SELECT * FROM fn_cotizacion_lineas(@Id::uuid)", new { Id = id }, ct);

    public Task<int> SiguienteVersionAsync(Guid oportunidadId, CancellationToken ct = default) =>
        EscalarAsync<int>("SELECT fn_cotizacion_siguiente_version(@Id::uuid)", new { Id = oportunidadId }, ct);

    public Task<FallaBaseDatos?> GuardarAsync(Cotizacion c, bool esNueva, IReadOnlyList<CotizacionLinea> lineas, DateTime fecha, CancellationToken ct = default) =>
        EjecutarConFallaAsync(
            """
            CALL sp_cotizacion_guardar(@Id::uuid, @EsNueva::boolean, @Codigo::text, @OportunidadId::uuid, @Version::integer, @FechaCot::date,
                @ValidaHasta::date, @Moneda::text, @ListaPreciosId::uuid, @Notas::text, @Lineas::jsonb, @Fecha::timestamptz)
            """,
            new
            {
                c.Id, EsNueva = esNueva, c.Codigo, c.OportunidadId, c.Version, FechaCot = c.Fecha, c.ValidaHasta, c.Moneda, c.ListaPreciosId, c.Notas,
                Lineas = JsonSerializer.Serialize(lineas.Select(l => new { id = l.Id, orden = l.Orden, producto = l.ProductoId, cantidad = l.Cantidad, precio = l.Precio, nota = l.Nota })),
                Fecha = fecha,
            },
            ct);

    public Task<FallaBaseDatos?> CambiarEstadoAsync(Guid id, string esperado, string nuevo, Guid? ventaId, DateTime fecha, CancellationToken ct = default) =>
        EjecutarConFallaAsync("CALL sp_cotizacion_estado(@Id::uuid, @Esperado::text, @Nuevo::text, @Venta::uuid, @Fecha::timestamptz)",
            new { Id = id, Esperado = esperado, Nuevo = nuevo, Venta = ventaId, Fecha = fecha }, ct);

    public Task<FallaBaseDatos?> EliminarAsync(Guid id, CancellationToken ct = default) =>
        EjecutarConFallaAsync("CALL sp_cotizacion_eliminar(@Id::uuid)", new { Id = id }, ct);

    public Task<IReadOnlyList<DisponibilidadFila>> DisponibilidadAsync(Guid listaPreciosId, CancellationToken ct = default) =>
        ListarAsync<DisponibilidadFila>("SELECT * FROM fn_disponibilidad(@Lista::uuid)", new { Lista = listaPreciosId }, ct);
}
