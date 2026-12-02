using JRTropicalFish.Application.Crm;
using JRTropicalFish.Domain.Seguridad;

namespace JRTropicalFish.Tests.Crm;

/// <summary>Reglas para eliminar una venta: motivo obligatorio, nunca con factura emitida y solo con su permiso.</summary>
public class EliminacionVentaTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ab  ")]
    public void Sin_motivo_suficiente_no_se_elimina(string? motivo) =>
        Assert.NotNull(EliminacionVentaService.ValidarMotivo(motivo));

    [Fact]
    public void Motivo_de_mas_de_500_caracteres_no_vale() =>
        Assert.NotNull(EliminacionVentaService.ValidarMotivo(new string('x', 501)));

    [Fact]
    public void Motivo_valido() =>
        Assert.Null(EliminacionVentaService.ValidarMotivo("Venta de prueba"));

    [Fact]
    public void Con_factura_emitida_no_se_puede_eliminar()
    {
        var facturada = new ResumenEliminacionVenta("VTA-900", "OPT-1", "COT-001 v1", "PC-0001", "EXP-001", 12190, 120, 3);
        Assert.False(facturada.SePuedeEliminar);
        Assert.True((facturada with { FacturaNumero = null }).SePuedeEliminar);
    }

    [Fact]
    public void Solo_el_administrador_lo_tiene_de_base()
    {
        Assert.True(Permisos.Todos.ContainsKey(Permisos.VentasEliminar));
        foreach (var (perfil, permisos) in PerfilesPlantilla.Definicion)
        {
            Assert.Equal(perfil == PerfilesPlantilla.Administrador, permisos.Contains(Permisos.VentasEliminar));
        }
    }
}
