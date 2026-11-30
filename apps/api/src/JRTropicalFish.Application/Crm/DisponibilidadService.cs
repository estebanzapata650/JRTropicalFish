using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Catalogos;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Application.Crm;

/// <summary>
/// Listado de especies disponibles que se le envía al cliente: lo libre en bodega (sano menos lo comprometido en pedidos
/// activos) más lo que ofrecen los proveedores (por confirmar), con el precio de su lista. Enviarlo dentro de una
/// oportunidad la avanza a «stocklist».
/// </summary>
public class DisponibilidadService(
    ICotizacionRepository repositorio,
    IClienteRepository clientes,
    IPrecioRepository precios,
    OportunidadService oportunidades,
    IConfiguracionExportacionRepository configuracion,
    ConfiguracionExportacionService servicioConfiguracion,
    IGeneradorInformePdf generadorPdf,
    IGeneradorTablaExcel generadorExcel,
    IServicioCorreo correo,
    IUsuarioActual usuario,
    IReloj reloj,
    ServicioAuditoria auditoria)
{
    public const string EntidadEnvio = "EnvioDisponibilidad";

    public async Task<Resultado<ListadoDisponibilidad>> ListadoAsync(Guid? listaId, Guid? clienteId, CancellationToken ct = default)
    {
        ClienteFila? cliente = null;
        if (clienteId is { } idCliente && (cliente = await clientes.ObtenerAsync(idCliente, ct)) is null)
        {
            return Error.NoEncontrado("El cliente no existe.");
        }

        var listas = await precios.ListarListasAsync(ct);
        ListaPreciosFila? lista;
        if (listaId is { } id)
        {
            lista = listas.FirstOrDefault(l => l.Id == id && !l.EsCosto && l.Activo);
            if (lista is null)
            {
                return Error.Validacion("La lista de precios no existe o no está activa.");
            }
        }
        else
        {
            var delCliente = cliente is null ? null : (await configuracion.ClienteAsync(cliente.Id, ct))?.ListaPreciosId;
            var codigo = cliente is not null && !DocumentosComerciales.EnIngles(cliente.Pais) ? "MAYORISTA_NACIONAL" : "STANDARD";
            lista = listas.FirstOrDefault(l => l.Id == delCliente && !l.EsCosto && l.Activo) ?? listas.FirstOrDefault(l => l.Codigo == codigo && l.Activo);
            if (lista is null)
            {
                return Error.Validacion("No hay una lista de precios activa para el listado.");
            }
        }

        return new ListadoDisponibilidad(lista.Id, lista.Nombre, lista.Moneda, cliente?.Id, cliente?.NombreEmpresa,
            await repositorio.DisponibilidadAsync(lista.Id, ct));
    }

    public async Task<Resultado<ArchivoDescarga>> PdfAsync(Guid? listaId, Guid? clienteId, CancellationToken ct = default)
    {
        var listado = await ListadoAsync(listaId, clienteId, ct);
        if (!listado.Exitoso)
        {
            return listado.Error!;
        }

        var pais = await PaisAsync(clienteId, ct);
        var bytes = generadorPdf.Generar(DocumentosComerciales.Disponibilidad(listado.Valor, pais, await MembreteAsync(ct)));
        return new ArchivoDescarga(bytes, Nombre(listado.Valor, pais, "pdf"), "application/pdf");
    }

    public async Task<Resultado<ArchivoDescarga>> ExcelAsync(Guid? listaId, Guid? clienteId, CancellationToken ct = default)
    {
        var listado = await ListadoAsync(listaId, clienteId, ct);
        if (!listado.Exitoso)
        {
            return listado.Error!;
        }

        var pais = await PaisAsync(clienteId, ct);
        var en = DocumentosComerciales.EnIngles(pais);
        var empresa = await configuracion.DatosEmpresaAsync(ct);
        var l = listado.Valor;
        var bytes = generadorExcel.Generar(
            en ? "Stock list" : "Disponibilidad",
            $"{empresa.RazonSocial} · {(en ? "Stock list" : "Listado de disponibilidad")}",
            [
                .. new[]
                {
                    l.ClienteNombre is { } c ? $"{(en ? "Client" : "Cliente")}: {c}" : null,
                    $"{(en ? "Date" : "Fecha")}: {reloj.Hoy:dd/MM/yyyy}",
                    $"{(en ? "Prices" : "Precios")}: {l.ListaNombre} ({l.Moneda})",
                }.Where(x => x is not null).Select(x => x!),
            ],
            DocumentosComerciales.ColumnasExcel(en),
            DocumentosComerciales.FilasExcel(l, en));
        return new ArchivoDescarga(bytes, Nombre(l, pais, "xlsx"), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    /// <summary>Por correo al cliente con el PDF y el Excel. Si va dentro de una oportunidad, esta avanza a «stocklist».</summary>
    public async Task<Resultado<string>> EnviarAsync(EnviarDisponibilidadRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await clientes.ObtenerAsync(r.ClienteId, ct) is not { } cliente)
        {
            return Error.NoEncontrado("El cliente no existe.");
        }

        OportunidadFila? oportunidad = null;
        if (r.OportunidadId is { } idOportunidad)
        {
            var o = await oportunidades.ObtenerAsync(idOportunidad, alcance, ct);
            if (!o.Exitoso)
            {
                return o.Error!;
            }

            if (o.Valor.ClienteId != cliente.Id)
            {
                return Error.Validacion("La oportunidad es de otro cliente.");
            }

            oportunidad = o.Valor;
        }

        var para = string.IsNullOrWhiteSpace(r.Para) ? cliente.Email : r.Para.Trim();
        if (string.IsNullOrWhiteSpace(para) || !para.Contains('@'))
        {
            return Error.Validacion("El cliente no tiene correo: escríbelo para enviar el listado.");
        }

        var pdf = await PdfAsync(r.ListaPreciosId, cliente.Id, ct);
        var excel = await ExcelAsync(r.ListaPreciosId, cliente.Id, ct);
        if (!pdf.Exitoso || !excel.Exitoso)
        {
            return (pdf.Error ?? excel.Error)!;
        }

        var en = DocumentosComerciales.EnIngles(cliente.Pais);
        var cuerpo = string.IsNullOrWhiteSpace(r.Mensaje)
            ? en
                ? $"Dear {cliente.NombreEmpresa},\n\nPlease find attached our current stock list (PDF and Excel). Let us know which species you are interested in and we will send you the quotation.\n\nBest regards,\n{usuario.Nombre}"
                : $"Hola,\n\nAdjuntamos el listado de especies disponibles (PDF y Excel). Cuéntanos qué te interesa y te enviamos la cotización.\n\nCordialmente,\n{usuario.Nombre}"
            : r.Mensaje.Trim();
        var resultado = await correo.EnviarAsync(
            new MensajeCorreo(para, cliente.NombreEmpresa, en ? "JR Tropical Fish · Stock list" : "JR Tropical Fish · Disponibilidad", cuerpo,
                Adjuntos:
                [
                    new AdjuntoCorreo(pdf.Valor.Nombre, pdf.Valor.TipoContenido, pdf.Valor.Contenido),
                    new AdjuntoCorreo(excel.Valor.Nombre, excel.Valor.TipoContenido, excel.Valor.Contenido),
                ]),
            ct);
        if (!resultado.Exitoso)
        {
            return Error.Validacion($"No se pudo enviar el correo: {resultado.Error}");
        }

        await auditoria.CreacionAsync(EntidadEnvio, cliente.Id,
            new { Para = para, Oportunidad = oportunidad?.Codigo, Proveedor = correo.Proveedor, Fecha = reloj.AhoraUtc }, ct: ct);
        if (oportunidad is not null && ReglasPipeline.Siguientes(oportunidad.Etapa).Contains(EtapasPipeline.Stocklist))
        {
            await oportunidades.CambiarEtapaAsync(oportunidad.Id, new CambiarEtapaRequest(oportunidad.Etapa, EtapasPipeline.Stocklist, null), alcance, ct);
        }

        return resultado.LlegoAlDestinatario
            ? $"Listado enviado a {para}."
            : $"El correo quedó registrado ({correo.Proveedor}), pero no salió hacia {para}: revisa la configuración de correo.";
    }

    private async Task<string?> PaisAsync(Guid? clienteId, CancellationToken ct) =>
        clienteId is { } id ? (await clientes.ObtenerAsync(id, ct))?.Pais : null;

    private async Task<DocumentosComerciales.Membrete> MembreteAsync(CancellationToken ct) =>
        new(await configuracion.DatosEmpresaAsync(ct), await servicioConfiguracion.LogoAsync(ct), usuario.Nombre ?? "", reloj.AhoraUtc);

    private string Nombre(ListadoDisponibilidad l, string? pais, string extension) =>
        Archivos.DetectorTipoArchivo.SanearNombre(
            $"{(DocumentosComerciales.EnIngles(pais) ? "Stock list" : "Disponibilidad")} JR {reloj.Hoy:yyyy-MM-dd}{(l.ClienteNombre is { } c ? $" {c.TrimEnd('.', ' ')}" : "")}.{extension}");
}
