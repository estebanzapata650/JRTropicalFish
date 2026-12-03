using JRTropicalFish.Application.Crm;

namespace JRTropicalFish.Tests.Crm;

/// <summary>Reglas de un abono: fecha no futura, monto positivo que no supere el saldo y TRM en ventas en USD.</summary>
public class PagoVentaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 3);
    private static readonly PagoVentaResumen Usd = new(Guid.NewGuid(), "VTA-900", "USD", 1145m, 0m, "pendiente", 0);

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
}
