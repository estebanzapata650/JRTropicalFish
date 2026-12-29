using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Archivos;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Application.Exportaciones;

/// <summary>
/// Certificado de trazabilidad de un pedido de cliente (ver <see cref="CertificadoTrazabilidad"/>). En exportación va con
/// los documentos del embarque (PDF, Excel y correo); en una venta nacional se descarga desde el pedido.
/// </summary>
public class CertificadoTrazabilidadService(
    IPedidoClienteRepository pedidos,
    ITablerosInventarioRepository tableros,
    IClienteRepository clientes,
    IEmbarqueRepository embarques,
    IConfiguracionExportacionRepository configuracion,
    ConfiguracionExportacionService servicioConfiguracion,
    IGeneradorInformePdf generadorPdf,
    IUsuarioActual usuario,
    IReloj reloj)
{
    public const string Nombre = "Traceability certificate";

    /// <summary>PDF del certificado de un pedido (venta nacional o de exportación). El comercial sin <c>crm:ver-todo</c>, solo de los suyos.</summary>
    public async Task<Resultado<InformePdf>> PdfAsync(Guid pedidoId, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await pedidos.ObtenerAsync(pedidoId, ct) is not { } pedido || !alcance.PuedeVer(pedido.ComercialId))
        {
            return Error.NoEncontrado("El pedido no existe.");
        }

        var embarque = pedido.VentaId is { } ventaId && await embarques.IdPorVentaAsync(ventaId, ct) is { } embarqueId
            ? await embarques.ObtenerAsync(embarqueId, ct)
            : null;
        var modelo = await ModeloAsync(pedido.Id, embarque, ct);
        return modelo.Exitoso
            ? new InformePdf(generadorPdf.Generar(modelo.Valor), NombreArchivo(pedido.Codigo, pedido.ClienteNombre))
            : modelo.Error!;
    }

    /// <summary>El modelo del certificado. Sin despachos no hay certificado: sale solo de lo despachado.</summary>
    public async Task<Resultado<InformeModelo>> ModeloAsync(Guid pedidoId, EmbarqueFila? embarque, CancellationToken ct = default)
    {
        if (await pedidos.ObtenerAsync(pedidoId, ct) is not { } pedido)
        {
            return Error.NoEncontrado("El pedido no existe.");
        }

        var lotes = await tableros.TrazabilidadLotesAsync(pedidoId, ct);
        if (lotes.Count == 0)
        {
            return Error.Validacion("El pedido aún no tiene despachos: el certificado de trazabilidad sale de lo despachado (picking).");
        }

        return CertificadoTrazabilidad.Construir(new DatosCertificadoTrazabilidad(
            pedido,
            await clientes.ObtenerAsync(pedido.ClienteId, ct),
            embarque,
            lotes,
            await tableros.TrazabilidadSanidadAsync(pedidoId, ct),
            await configuracion.DatosEmpresaAsync(ct),
            await servicioConfiguracion.LogoAsync(ct),
            usuario.Nombre ?? "",
            reloj.AhoraUtc));
    }

    public static string NombreArchivo(string numero, string cliente, string extension = ".pdf") =>
        DetectorTipoArchivo.SanearNombre($"{Nombre} {numero} {cliente}{extension}");
}
