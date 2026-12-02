using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Comun;

namespace JRTropicalFish.Application.Crm;

/// <summary>Qué se va a eliminar con la venta: se muestra antes de confirmar.</summary>
public sealed record ResumenEliminacionVenta(
    string VentaCodigo,
    string? OportunidadCodigo,
    string? Cotizaciones,
    string? Pedidos,
    string? Embarques,
    int? FacturaNumero,
    int PecesDespachados,
    int Documentos)
{
    /// <summary>Con factura emitida no se elimina: el número de factura es un consecutivo legal.</summary>
    public bool SePuedeEliminar => FacturaNumero is null;
}

public sealed record EliminarVentaRequest(string? Motivo, string? Password);

/// <summary>
/// Eliminar una venta con lo que nació de ella: pedido de cliente, embarque y tracking. Lo despachado vuelve al lote y acuario
/// de origen; la cotización aprobada vuelve a «enviada» y la oportunidad a Pre-invoice, para rehacerla o darla por perdida.
/// Exige el permiso <c>ventas:eliminar</c>, un motivo y la contraseña de quien elimina; queda en el historial con el resumen.
/// Con factura emitida no se elimina.
/// </summary>
public class EliminacionVentaService(
    IEliminacionVentaRepository repositorio,
    IVentaRepository ventas,
    IUsuarioRepository usuarios,
    IPasswordHasher passwordHasher,
    IAlmacenArchivos archivos,
    IReloj reloj,
    ServicioAuditoria auditoria)
{
    public async Task<Resultado<ResumenEliminacionVenta>> ResumenAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await ventas.ObtenerAsync(id, ct) is not { } v || !alcance.PuedeVer(v.ComercialId))
        {
            return NoExiste();
        }

        return await repositorio.ResumenAsync(id, ct) is { } r ? r : NoExiste();
    }

    public async Task<Resultado<ResumenEliminacionVenta>> EliminarAsync(
        Guid id, EliminarVentaRequest request, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (ValidarMotivo(request.Motivo) is { } errorMotivo)
        {
            return errorMotivo;
        }

        var usuario = await usuarios.BuscarParaAccesoPorIdAsync(alcance.UsuarioId, ct);
        if (usuario is null || !usuario.Activo)
        {
            return Error.NoAutenticado("La sesión no es válida.");
        }

        if (!passwordHasher.Verify(request.Password ?? string.Empty, usuario.PasswordHash))
        {
            return Error.Validacion("La contraseña no es correcta.");
        }

        var resumen = await ResumenAsync(id, alcance, ct);
        if (!resumen.Exitoso)
        {
            return resumen.Error!;
        }

        var r = resumen.Valor;
        if (!r.SePuedeEliminar)
        {
            return Error.Conflicto($"La venta {r.VentaCodigo} tiene la factura n.º {r.FacturaNumero} emitida: no se puede eliminar.");
        }

        var claves = await repositorio.ArchivosAsync(id, ct);
        if (await repositorio.EliminarAsync(id, reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla);
        }

        // Los PDF guardados del embarque ya no tienen dueño. Si alguno falla, solo queda huérfano en el almacén.
        foreach (var clave in claves)
        {
            try
            {
                await archivos.EliminarAsync(clave, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
            }
        }

        await auditoria.EliminacionAsync(VentaService.Entidad, id, Auditable(r, request.Motivo!.Trim()), ct);
        return r;
    }

    /// <summary>Motivo de la eliminación: obligatorio, de 5 a 500 caracteres.</summary>
    public static Error? ValidarMotivo(string? motivo) =>
        (motivo?.Trim().Length ?? 0) switch
        {
            < 5 => Error.Validacion("Escribe el motivo de la eliminación (por qué se borra)."),
            > 500 => Error.Validacion("El motivo admite hasta 500 caracteres."),
            _ => null,
        };

    private static VentaEliminadaAuditable Auditable(ResumenEliminacionVenta r, string motivo) =>
        new(r.VentaCodigo, motivo, r.OportunidadCodigo, r.Cotizaciones, r.Pedidos, r.Embarques,
            r.PecesDespachados > 0 ? $"{r.PecesDespachados} peces devueltos a bodega" : null);

    private static Error NoExiste() => Error.NoEncontrado("La venta no existe.");

    private sealed record VentaEliminadaAuditable(
        string Venta, string Motivo, string? Oportunidad, string? Cotizacion, string? Pedido, string? Embarque, string? Bodega);
}
