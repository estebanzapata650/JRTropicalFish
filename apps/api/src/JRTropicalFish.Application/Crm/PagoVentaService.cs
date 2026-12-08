using System.Globalization;
using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Application.Crm;

public sealed record PagoVentaFila(
    Guid Id, DateOnly Fecha, decimal Monto, decimal? Trm, string? Referencia, string? Notas, string? RegistradoPor, DateTime CreadoEn);

/// <summary>
/// Lo recibido frente a lo que el cliente debe. <see cref="Total"/> es la factura (o la preinvoice); lo que debe es
/// <see cref="Neto"/> = total − nota crédito. Lo recibido son los abonos más el crédito traído de otras ventas del cliente,
/// menos el que se llevó a otras.
/// </summary>
public sealed record PagoVentaResumen(
    Guid VentaId,
    string VentaCodigo,
    string Moneda,
    Guid ClienteId,
    decimal Total,
    decimal NotaCredito,
    decimal Pagado,
    decimal CreditoRecibido,
    decimal CreditoTrasladado,
    string EstadoPago,
    int Abonos)
{
    public decimal Neto => Total - NotaCredito;

    public decimal Recibido => Pagado + CreditoRecibido - CreditoTrasladado;

    /// <summary>Lo que falta por pagar.</summary>
    public decimal Saldo => Math.Max(Neto - Recibido, 0);

    /// <summary>Lo pagado de más (por la nota crédito): queda como crédito para el próximo pedido del cliente.</summary>
    public decimal AFavor => Math.Max(Recibido - Neto, 0);
}

/// <summary>Crédito recibido de otra venta del cliente (<paramref name="Recibido"/>) o llevado a otra.</summary>
public sealed record CreditoVentaFila(
    Guid Id, DateOnly Fecha, decimal Monto, bool Recibido, Guid OtraVentaId, string OtraVentaCodigo, string? OtraFactura,
    string? RegistradoPor, DateTime CreadoEn);

/// <summary>Saldo a favor que el cliente tiene en otra venta, disponible para aplicar.</summary>
public sealed record CreditoDisponible(Guid VentaId, string VentaCodigo, string? Factura, string Moneda, decimal Disponible);

public sealed record PagosVenta(
    PagoVentaResumen Resumen,
    IReadOnlyList<PagoVentaFila> Pagos,
    IReadOnlyList<CreditoVentaFila> Creditos,
    IReadOnlyList<CreditoDisponible> Disponibles);

/// <summary>Lleva saldo a favor de la venta <paramref name="OrigenVentaId"/> a esta.</summary>
public sealed record AplicarCreditoRequest(Guid OrigenVentaId, decimal Monto, DateOnly? Fecha);

/// <param name="Trm">Obligatoria si la venta es en USD: la del día en que llegó el dinero.</param>
public sealed record RegistrarPagoRequest(DateOnly? Fecha, decimal Monto, decimal? Trm, string? Referencia, string? Notas);

/// <summary>Venta sin pagar del todo que bodega ya prepara o despachó, o cuyo vuelo sale pronto. Aviso, no bloquea.</summary>
public sealed record VentaPagoPendiente(
    Guid VentaId,
    string VentaCodigo,
    string ClienteNombre,
    Guid ComercialId,
    string Moneda,
    decimal Total,
    decimal Pagado,
    string EstadoPago,
    DateOnly? FechaSalida,
    string? PedidoEstado,
    Guid? EmbarqueId);

/// <summary>
/// Pagos del cliente a una venta. Aprobar la preinvoice no es recibir el dinero: la venta nace en «pendiente» y cada abono
/// (fecha, monto, TRM de ese día) se registra cuando llega. El estado (pendiente, anticipo, pagado) lo calcula la base con lo
/// recibido frente al total; si la factura cambia el total, se recalcula. Despachar sin pago se avisa, no se bloquea.
/// </summary>
public class PagoVentaService(
    IPagoVentaRepository pagos,
    IVentaRepository ventas,
    IUsuarioActual usuario,
    IReloj reloj,
    ServicioAuditoria auditoria)
{
    private static readonly CultureInfo Pesos = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>Días hacia adelante en que un vuelo sin pagar ya se avisa.</summary>
    public const int DiasAviso = 7;

    public async Task<Resultado<PagosVenta>> ListarAsync(Guid ventaId, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (!await VisibleAsync(ventaId, alcance, ct))
        {
            return NoExiste();
        }

        return await DatosAsync(ventaId, ct);
    }

    /// <summary>Todo lo de pagos de una venta: resumen, abonos, créditos y saldo a favor disponible en otras ventas del cliente.</summary>
    public async Task<PagosVenta> DatosAsync(Guid ventaId, CancellationToken ct = default) =>
        new((await pagos.ResumenAsync(ventaId, ct))!, await pagos.ListarAsync(ventaId, ct), await pagos.CreditosAsync(ventaId, ct),
            await pagos.CreditosDisponiblesAsync(ventaId, ct));

    /// <summary>
    /// Aplica a esta venta saldo a favor de otra venta del mismo cliente (la nota crédito dejó pagado de más). Cuenta como pago
    /// aquí y como devuelto allá; las dos recalculan su estado de pago y queda en el historial de ambas.
    /// </summary>
    public async Task<Resultado<PagosVenta>> AplicarCreditoAsync(Guid ventaId, AplicarCreditoRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (!await VisibleAsync(ventaId, alcance, ct) || await pagos.ResumenAsync(ventaId, ct) is not { } destino)
        {
            return NoExiste();
        }

        var disponible = (await pagos.CreditosDisponiblesAsync(ventaId, ct)).FirstOrDefault(d => d.VentaId == r.OrigenVentaId);
        var fecha = r.Fecha ?? reloj.Hoy;
        if (ValidarCredito(destino, disponible, r.Monto, fecha, reloj.Hoy) is { } error)
        {
            return error;
        }

        var origen = (await pagos.ResumenAsync(r.OrigenVentaId, ct))!;
        var falla = await pagos.AplicarCreditoAsync(
            new VentaCredito
            {
                VentaOrigenId = r.OrigenVentaId, VentaDestinoId = ventaId, Fecha = fecha, Monto = r.Monto,
                RegistradoPor = usuario.Nombre, CreadoEn = reloj.AhoraUtc,
            },
            ct);
        if (falla is not null)
        {
            return Error.Validacion(falla);
        }

        var texto = Dinero(destino.Moneda, r.Monto);
        await AuditarCreditoAsync(ventaId, destino, $"{texto} de {origen.VentaCodigo}", null, ct);
        await AuditarCreditoAsync(r.OrigenVentaId, origen, $"{texto} llevado a {destino.VentaCodigo}", null, ct);
        return await DatosAsync(ventaId, ct);
    }

    public async Task<Resultado<PagosVenta>> QuitarCreditoAsync(Guid ventaId, Guid creditoId, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (!await VisibleAsync(ventaId, alcance, ct) || await pagos.ResumenAsync(ventaId, ct) is not { } resumen)
        {
            return NoExiste();
        }

        if ((await pagos.CreditosAsync(ventaId, ct)).FirstOrDefault(c => c.Id == creditoId) is not { } credito)
        {
            return Error.NoEncontrado("El crédito no existe.");
        }

        var otra = (await pagos.ResumenAsync(credito.OtraVentaId, ct))!;
        await pagos.QuitarCreditoAsync(creditoId, ventaId, ct);
        var texto = Dinero(resumen.Moneda, credito.Monto);
        await AuditarCreditoAsync(ventaId, resumen, null, $"{texto} {(credito.Recibido ? "de" : "llevado a")} {otra.VentaCodigo}", ct);
        await AuditarCreditoAsync(credito.OtraVentaId, otra, null, $"{texto} {(credito.Recibido ? "llevado a" : "de")} {resumen.VentaCodigo}", ct);
        return await DatosAsync(ventaId, ct);
    }

    /// <summary>Reglas de un crédito aplicado. Puras para poder probarlas.</summary>
    public static Error? ValidarCredito(PagoVentaResumen destino, CreditoDisponible? disponible, decimal monto, DateOnly fecha, DateOnly hoy)
    {
        if (disponible is null)
        {
            return Error.Validacion("Esa venta no tiene saldo a favor del cliente para aplicar.");
        }

        if (fecha > hoy)
        {
            return Error.Validacion("La fecha no puede ser futura.");
        }

        if (monto <= 0)
        {
            return Error.Validacion("El monto debe ser mayor que cero.");
        }

        if (monto > disponible.Disponible + 0.005m)
        {
            return Error.Validacion($"{disponible.VentaCodigo} tiene {Dinero(disponible.Moneda, disponible.Disponible)} a favor del cliente.");
        }

        return monto > destino.Saldo + 0.005m
            ? Error.Validacion($"El monto supera el saldo por pagar de {destino.VentaCodigo} ({Dinero(destino.Moneda, destino.Saldo)}).")
            : null;
    }

    private async Task AuditarCreditoAsync(Guid ventaId, PagoVentaResumen antes, string? nuevo, string? anterior, CancellationToken ct)
    {
        var despues = (await pagos.ResumenAsync(ventaId, ct))!;
        await auditoria.CambiosAsync(
            VentaService.Entidad, ventaId,
            [
                new CambioAuditado("Crédito", anterior, nuevo ?? "Quitado"),
                .. antes.EstadoPago == despues.EstadoPago ? [] : new[] { new CambioAuditado("EstadoPago", antes.EstadoPago, despues.EstadoPago) },
            ],
            ct);
    }

    public async Task<Resultado<PagosVenta>> RegistrarAsync(Guid ventaId, RegistrarPagoRequest r, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (!await VisibleAsync(ventaId, alcance, ct) || await pagos.ResumenAsync(ventaId, ct) is not { } resumen)
        {
            return NoExiste();
        }

        var fecha = r.Fecha ?? reloj.Hoy;
        var referencia = Limpiar(r.Referencia);
        var notas = Limpiar(r.Notas);
        if (Validar(resumen, fecha, r.Monto, r.Trm, reloj.Hoy) is { } error)
        {
            return error;
        }

        if (referencia is { Length: > 100 } || notas is { Length: > 500 })
        {
            return Error.Validacion("La referencia va hasta 100 caracteres y las notas hasta 500.");
        }

        var trm = resumen.Moneda == Monedas.Usd ? r.Trm : null;
        await pagos.CrearAsync(
            new VentaPago
            {
                VentaId = ventaId, Fecha = fecha, Monto = r.Monto, Trm = trm, Referencia = referencia, Notas = notas,
                RegistradoPor = usuario.Nombre, CreadoEn = reloj.AhoraUtc,
            },
            ct);
        var despues = (await pagos.ResumenAsync(ventaId, ct))!;
        await auditoria.CambiosAsync(
            VentaService.Entidad, ventaId,
            [
                new CambioAuditado("Pago", null, Describir(resumen.Moneda, r.Monto, fecha, trm, referencia)),
                .. resumen.EstadoPago == despues.EstadoPago ? [] : new[] { new CambioAuditado("EstadoPago", resumen.EstadoPago, despues.EstadoPago) },
            ],
            ct);
        return await DatosAsync(ventaId, ct);
    }

    public async Task<Resultado<PagosVenta>> EliminarAsync(Guid ventaId, Guid pagoId, AlcanceCrm alcance, CancellationToken ct = default)
    {
        if (!await VisibleAsync(ventaId, alcance, ct) || await pagos.ResumenAsync(ventaId, ct) is not { } resumen)
        {
            return NoExiste();
        }

        if ((await pagos.ListarAsync(ventaId, ct)).FirstOrDefault(p => p.Id == pagoId) is not { } pago)
        {
            return Error.NoEncontrado("El pago no existe.");
        }

        await pagos.EliminarAsync(ventaId, pagoId, ct);
        var despues = (await pagos.ResumenAsync(ventaId, ct))!;
        await auditoria.CambiosAsync(
            VentaService.Entidad, ventaId,
            [
                new CambioAuditado("Pago", Describir(resumen.Moneda, pago.Monto, pago.Fecha, pago.Trm, pago.Referencia), "Quitado"),
                .. resumen.EstadoPago == despues.EstadoPago ? [] : new[] { new CambioAuditado("EstadoPago", resumen.EstadoPago, despues.EstadoPago) },
            ],
            ct);
        return await DatosAsync(ventaId, ct);
    }

    /// <summary>Ventas sin pagar del todo que ya están en bodega, despachadas o con vuelo en los próximos días.</summary>
    public Task<IReadOnlyList<VentaPagoPendiente>> PendientesAsync(AlcanceCrm alcance, CancellationToken ct = default) =>
        pagos.PendientesAsync(alcance.FiltroComercial, reloj.Hoy.AddDays(DiasAviso), ct);

    /// <summary>Reglas de un abono. Puras para poder probarlas.</summary>
    public static Error? Validar(PagoVentaResumen resumen, DateOnly fecha, decimal monto, decimal? trm, DateOnly hoy)
    {
        if (fecha > hoy)
        {
            return Error.Validacion("La fecha del pago no puede ser futura.");
        }

        if (monto <= 0)
        {
            return Error.Validacion("El monto del pago debe ser mayor que cero.");
        }

        if (monto > resumen.Saldo + 0.01m)
        {
            return Error.Validacion(
                $"El pago ({Dinero(resumen.Moneda, monto)}) supera el saldo de la venta ({Dinero(resumen.Moneda, resumen.Saldo)}).");
        }

        return resumen.Moneda == Monedas.Usd ? OportunidadService.ValidarTrm(trm) : null;
    }

    private static string Describir(string moneda, decimal monto, DateOnly fecha, decimal? trm, string? referencia) =>
        $"{Dinero(moneda, monto)} el {fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
        + (trm is { } t ? $" (TRM {t.ToString("0.##", CultureInfo.InvariantCulture)})" : "")
        + (referencia is null ? "" : $" · {referencia}");

    private static string Dinero(string moneda, decimal monto) =>
        $"{moneda} {monto.ToString("#,##0.00", Pesos)}";

    private static string? Limpiar(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<bool> VisibleAsync(Guid ventaId, AlcanceCrm alcance, CancellationToken ct) =>
        await ventas.ObtenerAsync(ventaId, ct) is { } v && alcance.PuedeVer(v.ComercialId);

    private static Error NoExiste() => Error.NoEncontrado("La venta no existe.");
}
