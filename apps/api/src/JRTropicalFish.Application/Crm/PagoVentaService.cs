using System.Globalization;
using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Application.Crm;

public sealed record PagoVentaFila(
    Guid Id, DateOnly Fecha, decimal Monto, decimal? Trm, string? Referencia, string? Notas, string? RegistradoPor, DateTime CreadoEn);

/// <summary>Lo recibido frente al total de la venta.</summary>
public sealed record PagoVentaResumen(
    Guid VentaId, string VentaCodigo, string Moneda, decimal Total, decimal Pagado, string EstadoPago, int Abonos)
{
    public decimal Saldo => Math.Max(Total - Pagado, 0);
}

public sealed record PagosVenta(PagoVentaResumen Resumen, IReadOnlyList<PagoVentaFila> Pagos);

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

        return new PagosVenta((await pagos.ResumenAsync(ventaId, ct))!, await pagos.ListarAsync(ventaId, ct));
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
        return new PagosVenta(despues, await pagos.ListarAsync(ventaId, ct));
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
        return new PagosVenta(despues, await pagos.ListarAsync(ventaId, ct));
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
