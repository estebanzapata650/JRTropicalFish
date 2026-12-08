using JRTropicalFish.Application.Crm;

namespace JRTropicalFish.Tests.Crm;

/// <summary>Reglas de un abono: fecha no futura, monto positivo que no supere el saldo y TRM en ventas en USD.</summary>
public class PagoVentaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 3);
    private static readonly PagoVentaResumen Usd = new(Guid.NewGuid(), "VTA-900", "USD", Guid.NewGuid(), 1145m, 0m, 0m, 0m, 0m, "pendiente", 0);

    [Fact]
    public void Abono_valido_en_usd_con_trm() => Assert.Null(PagoVentaService.Validar(Usd, Hoy, 500m, 3950m, Hoy));

    [Fact]
    public void Usd_exige_trm() => Assert.NotNull(PagoVentaService.Validar(Usd, Hoy, 500m, null, Hoy));

    [Fact]
    public void Cop_no_pide_trm() =>
        Assert.Null(PagoVentaService.Validar(Usd with { Moneda = "COP", Total = 2_000_000m }, Hoy, 1_000_000m, null, Hoy));

    [Fact]
    public void Fecha_futura_no() => Assert.NotNull(PagoVentaService.Validar(Usd, Hoy.AddDays(1), 500m, 3950m, Hoy));

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Monto_positivo(decimal monto) => Assert.NotNull(PagoVentaService.Validar(Usd, Hoy, monto, 3950m, Hoy));

    [Fact]
    public void No_supera_el_saldo()
    {
        var conAnticipo = Usd with { Pagado = 600m, Abonos = 1 };
        Assert.Equal(545m, conAnticipo.Saldo);
        Assert.Null(PagoVentaService.Validar(conAnticipo, Hoy, 545m, 3950m, Hoy));
        Assert.NotNull(PagoVentaService.Validar(conAnticipo, Hoy, 546m, 3950m, Hoy));
    }

    [Fact]
    public void El_saldo_se_mide_contra_la_factura_menos_la_nota_credito()
    {
        // EXP-001: factura 3.926,60, nota crédito 248, abono 3.678 → debe 0,60.
        var venta = Usd with { Total = 3926.60m, NotaCredito = 248m, Pagado = 3678m, Abonos = 1 };
        Assert.Equal(3678.60m, venta.Neto);
        Assert.Equal(0.60m, venta.Saldo);
        Assert.Equal(0m, venta.AFavor);
        Assert.NotNull(PagoVentaService.Validar(venta, Hoy, 1m, 3950m, Hoy));
    }

    [Fact]
    public void Pagada_la_factura_la_nota_credito_queda_a_favor_del_cliente_y_se_descuenta_al_llevarla()
    {
        var pagada = Usd with { Total = 1000m, NotaCredito = 120m, Pagado = 1000m, Abonos = 1 };
        Assert.Equal(120m, pagada.AFavor);
        Assert.Equal(0m, pagada.Saldo);

        var llevada = pagada with { CreditoTrasladado = 120m };
        Assert.Equal((0m, 0m), (llevada.AFavor, llevada.Saldo));
    }

    [Fact]
    public void El_credito_no_supera_lo_disponible_ni_el_saldo_del_destino()
    {
        var destino = Usd with { Total = 500m };
        var disponible = new CreditoDisponible(Guid.NewGuid(), "VTA-803", "12187", "USD", 120m);

        Assert.Null(PagoVentaService.ValidarCredito(destino, disponible, 120m, Hoy, Hoy));
        Assert.NotNull(PagoVentaService.ValidarCredito(destino, disponible, 120.01m, Hoy, Hoy));
        Assert.NotNull(PagoVentaService.ValidarCredito(destino with { Pagado = 450m }, disponible, 60m, Hoy, Hoy));
        Assert.NotNull(PagoVentaService.ValidarCredito(destino, null, 10m, Hoy, Hoy));
        Assert.NotNull(PagoVentaService.ValidarCredito(destino, disponible, 0m, Hoy, Hoy));
        Assert.NotNull(PagoVentaService.ValidarCredito(destino, disponible, 10m, Hoy.AddDays(1), Hoy));
    }
}
