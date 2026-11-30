using JRTropicalFish.Application.Crm;
using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Tests.Crm;

/// <summary>
/// Cotización: solo el borrador se edita, el precio vacío sale de la lista, no se repite una especie y no se envía ni
/// aprueba con especies sin precio.
/// </summary>
public class ReglasCotizacionTests
{
    private static readonly Guid Oscar = Guid.NewGuid();
    private static readonly Guid Raya = Guid.NewGuid();
    private static readonly HashSet<Guid> Activos = [Oscar, Raya];
    private static readonly Dictionary<Guid, decimal> Lista = new() { [Oscar] = 2.35m };

    [Fact]
    public void El_precio_vacio_sale_de_la_lista_y_el_escrito_se_respeta()
    {
        var (lineas, error) = ReglasCotizacion.Lineas([new(Oscar, 100, null, null), new(Raya, 8, 45m, " grande ")], Activos, Lista);
        Assert.Null(error);
        Assert.Equal((Oscar, 100, 2.35m), (lineas[0].ProductoId, lineas[0].Cantidad, lineas[0].Precio));
        Assert.Equal((45m, "grande"), (lineas[1].Precio, lineas[1].Nota));
    }

    [Fact]
    public void Sin_precio_en_la_lista_queda_en_cero_y_no_se_puede_enviar()
    {
        var (lineas, _) = ReglasCotizacion.Lineas([new(Raya, 8, null, null)], Activos, Lista);
        Assert.Equal(0m, lineas[0].Precio);
        var fila = new CotizacionLineaFila(Guid.NewGuid(), 1, Raya, "PT090", "Potamotrygon schroederi", null, null, null, 8, 0, null);
        Assert.Contains("PT090 no tiene precio", ReglasCotizacion.ValidarParaEnviar([fila]));
        Assert.Equal("La cotización no tiene especies.", ReglasCotizacion.ValidarParaEnviar([]));
    }

    [Theory]
    [InlineData(0, "1 a 1.000.000")]
    [InlineData(-5, "1 a 1.000.000")]
    public void Cantidades_invalidas(int cantidad, string error) =>
        Assert.Contains(error, ReglasCotizacion.Lineas([new(Oscar, cantidad, 1, null)], Activos, Lista).Error);

    [Fact]
    public void Una_especie_repetida_o_inactiva_no_se_acepta()
    {
        Assert.Contains("dos veces", ReglasCotizacion.Lineas([new(Oscar, 1, 1, null), new(Oscar, 2, 1, null)], Activos, Lista).Error);
        Assert.Contains("no existe", ReglasCotizacion.Lineas([new(Guid.NewGuid(), 1, 1, null)], Activos, Lista).Error);
    }

    [Theory]
    [InlineData(EstadosCotizacion.Borrador, EstadosCotizacion.Enviada, true)]
    [InlineData(EstadosCotizacion.Enviada, EstadosCotizacion.Aprobada, true)]
    [InlineData(EstadosCotizacion.Borrador, EstadosCotizacion.Aprobada, true)]
    [InlineData(EstadosCotizacion.Enviada, EstadosCotizacion.Rechazada, true)]
    [InlineData(EstadosCotizacion.Aprobada, EstadosCotizacion.Rechazada, false)]
    [InlineData(EstadosCotizacion.Reemplazada, EstadosCotizacion.Aprobada, false)]
    [InlineData(EstadosCotizacion.Rechazada, EstadosCotizacion.Enviada, false)]
    public void Transiciones(string actual, string nuevo, bool valida) => Assert.Equal(valida, ReglasCotizacion.TransicionValida(actual, nuevo));

    [Fact]
    public void Solo_el_borrador_se_edita_y_el_total_suma_las_lineas()
    {
        Assert.True(ReglasCotizacion.Editable(EstadosCotizacion.Borrador));
        Assert.False(ReglasCotizacion.Editable(EstadosCotizacion.Enviada));
        var l1 = new CotizacionLineaFila(Guid.NewGuid(), 1, Oscar, "CC147", "x", null, null, null, 100, 2.35m, null);
        var l2 = new CotizacionLineaFila(Guid.NewGuid(), 2, Raya, "PT090", "y", null, null, null, 8, 45m, null);
        Assert.Equal(595m, ReglasCotizacion.Total([l1, l2]));
    }
}
