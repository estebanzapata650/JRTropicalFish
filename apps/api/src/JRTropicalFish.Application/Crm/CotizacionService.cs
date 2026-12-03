using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Catalogos;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Application.Inventario;
using JRTropicalFish.Domain.Crm;
using JRTropicalFish.Domain.Exportaciones;
using JRTropicalFish.Domain.Inventario;

namespace JRTropicalFish.Application.Crm;

/// <summary>
/// Cotizaciones de una oportunidad (proceso comercial: listado de disponibilidad → cotización → aprobación → venta).
/// Enviar la cotización avanza la oportunidad a «pre-invoice»; aprobarla la gana (crea la venta y el tracking), crea el
/// pedido confirmado con las mismas especies y precios y, en exportación, el embarque.
/// </summary>
public class CotizacionService(
    ICotizacionRepository cotizaciones,
    OportunidadService oportunidades,
    IClienteRepository clientes,
    IProductoRepository productos,
    IPrecioRepository precios,
    IConsecutivoRepository consecutivos,
    PedidoClienteService pedidos,
    EmbarqueService embarques,
    IConfiguracionExportacionRepository configuracion,
    ConfiguracionExportacionService servicioConfiguracion,
    IGeneradorInformePdf generadorPdf,
    IServicioCorreo correo,
    IUsuarioActual usuario,
    IReloj reloj,
    ServicioAuditoria auditoria)
{
    public const string Entidad = "Cotizacion";
    public const string Prefijo = "COT";

    /// <summary>Días de validez por defecto.</summary>
    public const int DiasValidez = 15;

    public Task<IReadOnlyList<CotizacionFila>> ListarAsync(AlcanceCrm alcance, Guid? oportunidadId, CancellationToken ct = default) =>
        cotizaciones.ListarAsync(alcance.FiltroComercial, oportunidadId, ct);

    public async Task<Resultado<CotizacionDetalle>> ObtenerAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default) =>
        await Visible(id, alcance, ct) is { } c ? new CotizacionDetalle(c, await cotizaciones.LineasAsync(id, ct)) : NoExiste();

    /// <summary>La cotización aprobada de una venta, con sus líneas (para llenar los precios del pedido o del embarque).</summary>
    public async Task<CotizacionDetalle?> AprobadaDeVentaAsync(Guid ventaId, AlcanceCrm alcance, CancellationToken ct = default) =>
        await cotizaciones.AprobadaDeVentaAsync(ventaId, ct) is { } c && alcance.PuedeVer(c.ComercialId)
            ? new CotizacionDetalle(c, await cotizaciones.LineasAsync(c.Id, ct))
            : null;

    public async Task<Resultado<Creado>> CrearAsync(GuardarCotizacionRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (r.NuevaOportunidad is { } nueva)
        {
            return await CrearConOportunidadAsync(r, nueva, alcance, ct);
        }

        var o = await oportunidades.ObtenerAsync(r.OportunidadId, alcance, ct);
        if (!o.Exitoso)
        {
            return o.Error!;
        }

        if (EtapasPipeline.EsTerminal(o.Valor.Etapa))
        {
            return Error.Conflicto("La oportunidad ya está cerrada (ganada o perdida): no se cotiza.");
        }

        return await CrearEnAsync(r, o.Valor, ct);
    }

    /// <summary>
    /// Cotización a un cliente sin oportunidad abierta: valida la lista y las líneas con el cliente y la moneda, y solo entonces
    /// crea la oportunidad (en Pre-invoice, con el monto de la cotización) y la cotización.
    /// </summary>
    private async Task<Resultado<Creado>> CrearConOportunidadAsync(
        GuardarCotizacionRequest r, NuevaOportunidadRequest nueva, AlcanceCrm alcance, CancellationToken ct)
    {
        if (await clientes.ObtenerAsync(nueva.ClienteId, ct) is null)
        {
            return Error.Validacion("Elige un cliente existente.");
        }

        if (nueva.Moneda is not (Monedas.Usd or Monedas.Cop))
        {
            return Error.Validacion("Elige la moneda (USD o COP).");
        }

        if (Limpiar(r.Notas) is { Length: > 2000 })
        {
            return Error.Validacion("Las notas van hasta 2.000 caracteres.");
        }

        var lista = await ListaAsync(r.ListaPreciosId, nueva.ClienteId, nueva.Moneda, ct);
        if (!lista.Exitoso)
        {
            return lista.Error!;
        }

        var lineas = await LineasAsync(r.Lineas, lista.Valor, ct);
        if (!lineas.Exitoso)
        {
            return lineas.Error!;
        }

        var creada = await oportunidades.CrearAsync(
            new GuardarOportunidadRequest(
                nueva.ClienteId, nueva.TipoVenta, nueva.ComercialId, reloj.Hoy, EtapasPipeline.PreInvoice, nueva.Moneda,
                lineas.Valor.Sum(l => l.Cantidad * l.Precio), 0, null),
            alcance, ct);
        if (!creada.Exitoso)
        {
            return creada.Error!;
        }

        var o = await oportunidades.ObtenerAsync(creada.Valor.Id, alcance, ct);
        return o.Exitoso ? await CrearEnAsync(r, o.Valor, ct) : o.Error!;
    }

    private async Task<Resultado<Creado>> CrearEnAsync(GuardarCotizacionRequest r, OportunidadFila o, CancellationToken ct)
    {
        var lista = await ListaAsync(r.ListaPreciosId, o.ClienteId, o.Moneda, ct);
        if (!lista.Exitoso)
        {
            return lista.Error!;
        }

        var lineas = await LineasAsync(r.Lineas, lista.Valor, ct);
        if (!lineas.Exitoso)
        {
            return lineas.Error!;
        }

        var notas = Limpiar(r.Notas);
        if (notas is { Length: > 2000 })
        {
            return Error.Validacion("Las notas van hasta 2.000 caracteres.");
        }

        var cotizacion = new Cotizacion
        {
            Codigo = await consecutivos.SiguienteAsync(Prefijo, ct),
            OportunidadId = o.Id,
            Version = await cotizaciones.SiguienteVersionAsync(o.Id, ct),
            Fecha = reloj.Hoy,
            ValidaHasta = r.ValidaHasta ?? reloj.Hoy.AddDays(DiasValidez),
            Moneda = o.Moneda,
            ListaPreciosId = lista.Valor?.Id,
            Estado = EstadosCotizacion.Borrador,
            Notas = notas,
        };
        if (await cotizaciones.GuardarAsync(cotizacion, true, Entidades(cotizacion.Id, lineas.Valor), reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.CreacionAsync(Entidad, cotizacion.Id,
            new { cotizacion.Codigo, Oportunidad = o.Codigo, cotizacion.Version, Especies = lineas.Valor.Count }, ct: ct);
        return new Creado(cotizacion.Id, cotizacion.Codigo);
    }

    /// <summary>Solo en borrador. Una vez enviada, los cambios van en una versión nueva.</summary>
    public async Task<Resultado<Guid>> ActualizarAsync(Guid id, GuardarCotizacionRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        if (!ReglasCotizacion.Editable(c.Estado))
        {
            return Error.Conflicto("La cotización ya se envió: crea una versión nueva para cambiarla.");
        }

        var o = await oportunidades.ObtenerAsync(c.OportunidadId, alcance, ct);
        var lista = await ListaAsync(r.ListaPreciosId, o.Valor.ClienteId, o.Valor.Moneda, ct);
        if (!lista.Exitoso)
        {
            return lista.Error!;
        }

        var lineas = await LineasAsync(r.Lineas, lista.Valor, ct);
        if (!lineas.Exitoso)
        {
            return lineas.Error!;
        }

        var notas = Limpiar(r.Notas);
        if (notas is { Length: > 2000 })
        {
            return Error.Validacion("Las notas van hasta 2.000 caracteres.");
        }

        var antes = await cotizaciones.LineasAsync(id, ct);
        var cotizacion = new Cotizacion
        {
            Id = id,
            Codigo = c.Codigo,
            OportunidadId = c.OportunidadId,
            Version = c.Version,
            Fecha = c.Fecha,
            ValidaHasta = r.ValidaHasta ?? c.ValidaHasta,
            Moneda = c.Moneda,
            ListaPreciosId = lista.Valor?.Id,
            Estado = c.Estado,
            Notas = notas,
        };
        if (await cotizaciones.GuardarAsync(cotizacion, false, Entidades(id, lineas.Valor), reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.CambiosAsync(Entidad, id,
        [
            .. Cambio("Válida hasta", c.ValidaHasta?.ToString("yyyy-MM-dd"), cotizacion.ValidaHasta?.ToString("yyyy-MM-dd")),
            .. Cambio("Lista de precios", c.ListaNombre, lista.Valor?.Nombre),
            .. Cambio("Notas", c.Notas, notas),
            .. Cambio("Especies", Resumen(antes.Select(l => (l.ProductoCodigo, l.Cantidad, l.Precio))),
                Resumen(await ResumenAsync(lineas.Valor, ct))),
        ], ct);
        return id;
    }

    /// <summary>Copia la cotización en un borrador nuevo (versión siguiente) para cambiarla después de enviada.</summary>
    public async Task<Resultado<Creado>> NuevaVersionAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        var lineas = await cotizaciones.LineasAsync(id, ct);
        return await CrearAsync(
            new GuardarCotizacionRequest(c.OportunidadId, c.ListaPreciosId, null, c.Notas,
                [.. lineas.Select(l => new LineaCotizacionRequest(l.ProductoId, l.Cantidad, l.Precio, l.Nota))]),
            alcance, ct);
    }

    /// <summary>
    /// La marca como enviada (y por correo con el PDF, si se pide). La oportunidad avanza a «pre-invoice» si estaba antes.
    /// </summary>
    public async Task<Resultado<string>> EnviarAsync(Guid id, EnviarCotizacionRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        // La aprobada no cambia, pero se puede volver a mandar al cliente (solo por correo: ya no hay nada que marcar).
        var reenvioAprobada = c.Estado == EstadosCotizacion.Aprobada;
        if (reenvioAprobada && !r.EnviarCorreo)
        {
            return Error.Validacion("La cotización ya está aprobada: solo se puede reenviar por correo (o descargar el PDF).");
        }

        if (!reenvioAprobada && !ReglasCotizacion.TransicionValida(c.Estado, EstadosCotizacion.Enviada))
        {
            return Error.Conflicto("Esta cotización ya no se puede enviar.");
        }

        var lineas = await cotizaciones.LineasAsync(id, ct);
        if (ReglasCotizacion.ValidarParaEnviar(lineas) is { } error)
        {
            return Error.Validacion(error);
        }

        var mensaje = "Marcada como enviada.";
        if (r.EnviarCorreo)
        {
            var para = Limpiar(r.Para) ?? c.ClienteEmail;
            if (string.IsNullOrWhiteSpace(para) || !para.Contains('@'))
            {
                return Error.Validacion("El cliente no tiene correo: escríbelo o márcala como enviada sin correo.");
            }

            var pdf = await PdfAsync(c, lineas, ct);
            var cliente = await clientes.ObtenerAsync(c.ClienteId, ct);
            var en = DocumentosComerciales.EnIngles(cliente?.Pais);
            var cuerpo = Limpiar(r.Mensaje) ?? (en
                ? $"Dear {c.ClienteNombre},\n\nPlease find attached our quotation {c.Codigo}. It is valid until {c.ValidaHasta:dd/MM/yyyy}.\n\nBest regards,\n{usuario.Nombre}"
                : $"Hola,\n\nAdjuntamos la cotización {c.Codigo}, válida hasta el {c.ValidaHasta:dd/MM/yyyy}.\n\nCordialmente,\n{usuario.Nombre}");
            var resultado = await correo.EnviarAsync(
                new MensajeCorreo(para, c.ClienteNombre, en ? $"Quotation {c.Codigo}" : $"Cotización {c.Codigo}", cuerpo,
                    Adjuntos: [new AdjuntoCorreo(pdf.Nombre, "application/pdf", pdf.Contenido)]),
                ct);
            if (!resultado.Exitoso)
            {
                return Error.Validacion($"No se pudo enviar el correo: {resultado.Error}");
            }

            mensaje = resultado.LlegoAlDestinatario
                ? $"Enviada a {para}."
                : $"El correo quedó registrado ({correo.Proveedor}), pero no salió hacia {para}: revisa la configuración de correo.";
        }

        if (reenvioAprobada)
        {
            await auditoria.CambiosAsync(Entidad, id, [new CambioAuditado("Reenvío", null, Limpiar(r.Para) ?? c.ClienteEmail)], ct);
            return mensaje;
        }

        if (c.Estado != EstadosCotizacion.Enviada
            && await cotizaciones.CambiarEstadoAsync(id, c.Estado, EstadosCotizacion.Enviada, null, reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.CambiosAsync(Entidad, id, [new CambioAuditado("Estado", c.Estado, EstadosCotizacion.Enviada)], ct);
        await AvanzarOportunidadAsync(c.OportunidadId, EtapasPipeline.PreInvoice, alcance, ct);
        return mensaje;
    }

    /// <summary>
    /// El cliente aprobó: gana la oportunidad con el total de la cotización (crea la venta y, en exportación, el tracking),
    /// crea el pedido confirmado con las especies y precios, y en exportación el embarque confirmado.
    /// </summary>
    public async Task<Resultado<CotizacionAprobada>> AprobarAsync(Guid id, AprobarCotizacionRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        if (!ReglasCotizacion.TransicionValida(c.Estado, EstadosCotizacion.Aprobada))
        {
            return Error.Conflicto("Esta cotización ya no se puede aprobar.");
        }

        var lineas = await cotizaciones.LineasAsync(id, ct);
        if (ReglasCotizacion.ValidarParaEnviar(lineas) is { } error)
        {
            return Error.Validacion(error);
        }

        var o = await oportunidades.ObtenerAsync(c.OportunidadId, alcance, ct);
        if (!o.Exitoso)
        {
            return o.Error!;
        }

        // La venta toma el monto de la oportunidad: primero se deja en el total de la cotización.
        var op = o.Valor;
        var total = ReglasCotizacion.Total(lineas);
        if (op.MontoEstimado != total)
        {
            var actualizada = await oportunidades.ActualizarAsync(op.Id,
                new GuardarOportunidadRequest(op.ClienteId, op.TipoVenta, op.ComercialId, op.FechaContactoInicial, null, op.Moneda, total,
                    op.CajasEstimadas, op.NotasSeguimiento),
                alcance, ct);
            if (!actualizada.Exitoso)
            {
                return actualizada.Error!;
            }
        }

        var ganada = await oportunidades.GanarAsync(op.Id,
            new GanarOportunidadRequest(op.Etapa, r.FechaPagoConfirmado, r.OrigenCanal, r.Trm, r.EstadoPago), alcance, ct);
        if (!ganada.Exitoso)
        {
            return ganada.Error!;
        }

        var venta = ganada.Valor;
        if (await cotizaciones.CambiarEstadoAsync(id, c.Estado, EstadosCotizacion.Aprobada, venta.VentaId, reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.CambiosAsync(Entidad, id,
            [new CambioAuditado("Estado", c.Estado, EstadosCotizacion.Aprobada), new CambioAuditado("Venta", null, venta.VentaCodigo)], ct);

        // Pedido confirmado con las especies y precios aprobados. Si algo falla aquí la venta ya existe: se avisa.
        var avisos = new List<string>();
        var pedido = await pedidos.CrearAsync(
            new GuardarPedidoClienteRequest(venta.VentaId, null, null, null, null, $"Cotización {c.Codigo}",
                [.. lineas.Select(l => new LineaPedidoCliente(null, l.ProductoId, l.Cantidad, l.Precio, l.Nota))]),
            alcance, ct);
        Creado? creadoPedido = null;
        if (pedido.Exitoso)
        {
            creadoPedido = pedido.Valor;
            var confirmado = await pedidos.CambiarEstadoAsync(pedido.Valor.Id,
                new CambiarEstadoRequest(EstadosPedidoCliente.Borrador, EstadosPedidoCliente.Confirmado), alcance, ct);
            if (!confirmado.Exitoso)
            {
                avisos.Add($"El pedido {pedido.Valor.Codigo} quedó en borrador: {confirmado.Error!.Mensaje}");
            }
        }
        else
        {
            avisos.Add($"No se creó el pedido: {pedido.Error!.Mensaje}");
        }

        Creado? creadoEmbarque = null;
        if (op.TipoVenta == TiposVenta.Exportacion)
        {
            var embarque = await embarques.CrearAsync(new CrearEmbarqueRequest(venta.VentaId), alcance, ct);
            if (embarque.Exitoso)
            {
                creadoEmbarque = embarque.Valor;
                // La cotización es la preinvoice que el cliente ya aprobó.
                foreach (var (actual, nuevo) in new[]
                         {
                             (EstadosEmbarque.Borrador, EstadosEmbarque.PreinvoiceEnviada),
                             (EstadosEmbarque.PreinvoiceEnviada, EstadosEmbarque.Confirmado),
                         })
                {
                    var cambio = await embarques.CambiarEstadoAsync(embarque.Valor.Id, new CambiarEstadoEmbarqueRequest(actual, nuevo), alcance, ct);
                    if (!cambio.Exitoso)
                    {
                        avisos.Add($"El embarque {embarque.Valor.Codigo} no quedó confirmado: {cambio.Error!.Mensaje}");
                        break;
                    }
                }
            }
            else
            {
                avisos.Add($"No se creó el embarque: {embarque.Error!.Mensaje}");
            }
        }

        return new CotizacionAprobada(venta.VentaId, venta.VentaCodigo, creadoPedido?.Id, creadoPedido?.Codigo, creadoEmbarque?.Id, creadoEmbarque?.Codigo, avisos);
    }

    public async Task<Resultado> RechazarAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        if (!ReglasCotizacion.TransicionValida(c.Estado, EstadosCotizacion.Rechazada))
        {
            return Error.Conflicto("Esta cotización ya no se puede rechazar.");
        }

        if (await cotizaciones.CambiarEstadoAsync(id, c.Estado, EstadosCotizacion.Rechazada, null, reloj.AhoraUtc, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.CambiosAsync(Entidad, id, [new CambioAuditado("Estado", c.Estado, EstadosCotizacion.Rechazada)], ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> EliminarAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (await Visible(id, alcance, ct) is not { } c)
        {
            return NoExiste();
        }

        if (await cotizaciones.EliminarAsync(id, ct) is { } falla)
        {
            return Error.Conflicto(falla.Mensaje);
        }

        await auditoria.EliminacionAsync(Entidad, id, new { c.Codigo, c.Version, c.Estado }, ct);
        return Resultado.Ok();
    }

    public async Task<Resultado<ArchivoDescarga>> DocumentoAsync(Guid id, AlcanceCrm alcance, CancellationToken ct = default) =>
        await Visible(id, alcance, ct) is { } c ? await PdfAsync(c, await cotizaciones.LineasAsync(id, ct), ct) : NoExiste();

    public Task<IReadOnlyList<RegistroAuditoriaLectura>> HistorialAsync(Guid id, CancellationToken ct = default) =>
        auditoria.HistorialAsync(Entidad, id, ct);

    private async Task<ArchivoDescarga> PdfAsync(CotizacionFila c, IReadOnlyList<CotizacionLineaFila> lineas, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerAsync(c.ClienteId, ct);
        var membrete = new DocumentosComerciales.Membrete(
            await configuracion.DatosEmpresaAsync(ct), await servicioConfiguracion.LogoAsync(ct), usuario.Nombre ?? "", reloj.AhoraUtc);
        var bytes = generadorPdf.Generar(DocumentosComerciales.Cotizacion(new CotizacionDetalle(c, lineas), cliente?.Pais, cliente?.Ciudad, membrete));
        var nombre = DetectorNombre($"{(DocumentosComerciales.EnIngles(cliente?.Pais) ? "Quotation" : "Cotizacion")} {c.Codigo} {c.ClienteNombre.TrimEnd('.', ' ')}.pdf");
        return new ArchivoDescarga(bytes, nombre, "application/pdf");
    }

    private static string DetectorNombre(string nombre) => Archivos.DetectorTipoArchivo.SanearNombre(nombre);

    /// <summary>La lista pedida o la del cliente; si no tiene, STANDARD (USD) o Mayorista nacional (COP) según la moneda.</summary>
    private async Task<Resultado<ListaPreciosFila?>> ListaAsync(Guid? listaId, Guid clienteId, string moneda, CancellationToken ct)
    {
        var listas = await precios.ListarListasAsync(ct);
        if (listaId is { } id)
        {
            return listas.FirstOrDefault(l => l.Id == id) is { EsCosto: false, Activo: true } l
                ? l.Moneda == moneda
                    ? Resultado<ListaPreciosFila?>.Ok(l)
                    : Error.Validacion($"La lista {l.Nombre} está en {l.Moneda} y la oportunidad en {moneda}.")
                : Error.Validacion("La lista de precios no existe o no está activa.");
        }

        var delCliente = (await configuracion.ClienteAsync(clienteId, ct))?.ListaPreciosId;
        var elegida = listas.FirstOrDefault(l => l.Id == delCliente && l.Moneda == moneda && l.Activo)
            ?? listas.FirstOrDefault(l => l.Activo && l.Codigo == (moneda == Monedas.Usd ? "STANDARD" : "MAYORISTA_NACIONAL"));
        return Resultado<ListaPreciosFila?>.Ok(elegida);
    }

    private async Task<Resultado<IReadOnlyList<(Guid ProductoId, int Cantidad, decimal Precio, string? Nota)>>> LineasAsync(
        IReadOnlyList<LineaCotizacionRequest>? lineas, ListaPreciosFila? lista, CancellationToken ct)
    {
        var activos = (await productos.ListarAsync(ct)).Where(p => p.Activo).Select(p => p.Id).ToHashSet();
        var preciosLista = lista is null
            ? new Dictionary<Guid, decimal>()
            : (await precios.PreciosAsync(null, lista.Id, ct)).ToDictionary(p => p.ProductoId, p => p.Precio);
        var (limpias, error) = ReglasCotizacion.Lineas(lineas, activos, preciosLista);
        return error is null
            ? Resultado<IReadOnlyList<(Guid, int, decimal, string?)>>.Ok(limpias)
            : Error.Validacion(error);
    }

    private static List<CotizacionLinea> Entidades(Guid cotizacionId, IReadOnlyList<(Guid ProductoId, int Cantidad, decimal Precio, string? Nota)> lineas) =>
        [.. lineas.Select((l, i) => new CotizacionLinea
        {
            CotizacionId = cotizacionId, Orden = i + 1, ProductoId = l.ProductoId, Cantidad = l.Cantidad, Precio = l.Precio, Nota = l.Nota,
        })];

    private async Task<IEnumerable<(string, int, decimal)>> ResumenAsync(IReadOnlyList<(Guid ProductoId, int Cantidad, decimal Precio, string? Nota)> lineas, CancellationToken ct)
    {
        var codigos = (await productos.ListarAsync(ct)).ToDictionary(p => p.Id, p => p.Codigo);
        return lineas.Select(l => (codigos.GetValueOrDefault(l.ProductoId) ?? "?", l.Cantidad, l.Precio));
    }

    private static string Resumen(IEnumerable<(string Codigo, int Cantidad, decimal Precio)> lineas) =>
        string.Join(", ", lineas.Select(l => $"{l.Codigo} × {l.Cantidad} @ {l.Precio:0.##}"));

    private static IEnumerable<CambioAuditado> Cambio(string campo, string? antes, string? despues) =>
        antes == despues ? [] : [new CambioAuditado(campo, antes, despues)];

    /// <summary>Avanza la oportunidad si está antes de esa etapa (el pipeline solo avanza). Si no se puede, no pasa nada.</summary>
    private async Task AvanzarOportunidadAsync(Guid oportunidadId, string etapa, AlcanceCrm alcance, CancellationToken ct)
    {
        var o = await oportunidades.ObtenerAsync(oportunidadId, alcance, ct);
        if (o.Exitoso && ReglasPipeline.Siguientes(o.Valor.Etapa).Contains(etapa))
        {
            await oportunidades.CambiarEtapaAsync(oportunidadId, new CambiarEtapaRequest(o.Valor.Etapa, etapa, null), alcance, ct);
        }
    }

    private async Task<CotizacionFila?> Visible(Guid id, AlcanceCrm alcance, CancellationToken ct) =>
        await cotizaciones.ObtenerAsync(id, ct) is { } c && alcance.PuedeVer(c.ComercialId) ? c : null;

    private static Error NoExiste() => Error.NoEncontrado("La cotización no existe.");

    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
