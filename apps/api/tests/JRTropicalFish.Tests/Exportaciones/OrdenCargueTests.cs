using JRTropicalFish.Application.Exportaciones;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>
/// Orden de cargue manual: el pedido con sus adiciones y lo que escribe bodega, en el orden que bodega decide; los
/// acuarios salen de las reservas y cada especie muestra qué tan lista está para cargarse.
/// </summary>
public class OrdenCargueTests
{
    private static readonly Guid Co055 = Guid.NewGuid();
    private static readonly Guid Co125 = Guid.NewGuid();
    private static readonly Guid Lo050 = Guid.NewGuid();
    private static readonly Guid Export = Guid.NewGuid();
    private static readonly Guid Media = Guid.NewGuid();
    private static readonly Guid Linea = Guid.NewGuid();

    private static readonly EmbarqueLineaFila[] Preinvoice =
    [
        new(Guid.NewGuid(), 1, Co055, "CO055", "Corydoras concolor", "Corydora Concolor Mediana", null, "M", 120, 0.29m, 1m, "1 * 120", null),
        new(Guid.NewGuid(), 2, Co125, "CO125", "Corydoras arauca", "Corydora Rio Arauca", null, "S", 2000, 0.15m, 0, null, "frágil"),
    ];

    private static EmbarqueAdicionFila Adicion(Guid producto, string codigo, int cantidad) =>
        new(Guid.NewGuid(), producto, codigo, "Cientifico", "Comun", null, cantidad, 1m, "El cliente pidió más", "Ana", DateTime.UtcNow);

    private static AcuarioCargueFila Acuario(
        string? acuario, int cantidad, string condicion = "sano", int este = 0, int otros = 0, DateOnly? liberacion = null) =>
        new(Co055, Linea, Guid.NewGuid(), "LOT-1", acuario is null ? null : Guid.NewGuid(), acuario, condicion, cantidad, 10, este, otros, liberacion);

    [Fact]
    public void Sin_guardar_sigue_la_preinvoice_con_sus_adiciones_y_la_bolsa_del_estandar()
    {
        var filas = ReglasEmbarque.OrdenCargueManual(
            Preinvoice, [Adicion(Co125, "CO125", 500), Adicion(Lo050, "LO050", 40)], [], [], [new(Co055, Export, "Export")]);

        Assert.Equal(["CO055", "CO125", "LO050"], filas.Select(f => f.ProductoCodigo));
        Assert.Equal((Export, "Export"), (filas[0].TipoBolsaId, filas[0].TipoBolsa));
        Assert.Null(filas[1].TipoBolsaId);
        Assert.Equal(1m, filas[0].Cajas);
        Assert.Null(filas[1].Cajas);
        Assert.Equal("frágil", filas[1].Nota);
        Assert.Equal((2000, 500, 2500), (filas[1].CantidadPreinvoice, filas[1].CantidadAdicion, filas[1].Cantidad));
        Assert.Equal((0, 40), (filas[2].CantidadPreinvoice, filas[2].CantidadAdicion));
    }

    [Fact]
    public void Lo_guardado_manda_y_va_primero_en_el_orden_de_bodega()
    {
        var guardadas = new EmbarqueCargueFila[]
        {
            new(Co125, 1, "4 - 7", 4m, Media, "1/2", "500 - 600", null, "Bodega", DateTime.UtcNow),
            new(Guid.NewGuid(), 2, "9", 1m, null, null, null, null, "Bodega", DateTime.UtcNow), // ya no está en el pedido
        };

        var filas = ReglasEmbarque.OrdenCargueManual(Preinvoice, [], guardadas, [], [new(Co125, Export, "Export")]);

        Assert.Equal(["CO125", "CO055"], filas.Select(f => f.ProductoCodigo));
        Assert.Equal(("4 - 7", 4m, "1/2", "500 - 600"), (filas[0].Caja, filas[0].Cajas, filas[0].TipoBolsa, filas[0].CantidadBolsa));
        Assert.Null(filas[0].Nota);
    }

    [Fact]
    public void Los_acuarios_salen_de_las_reservas_del_pedido()
    {
        var reservas = new ReservaCargue[] { new(Co125, "A-14", 20), new(Co125, "A-12", 30), new(Co125, "A-12", 5) };

        var filas = ReglasEmbarque.OrdenCargueManual(Preinvoice, [], [], reservas);

        Assert.Equal((55, "A-12: 35 · A-14: 20"), (filas[1].Reservado, filas[1].Acuarios));
        Assert.Equal((0, null), (filas[0].Reservado, filas[0].Acuarios));
    }

    [Fact]
    public void Solo_acepta_especies_del_pedido_sin_repetir_y_bolsas_existentes()
    {
        var pedido = new HashSet<Guid> { Co055, Co125 };
        var bolsas = new HashSet<Guid> { Export };
        Assert.Null(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 1, Export, "120 - 140", null)], pedido, bolsas));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 1, Media, null, null)], pedido, bolsas));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Lo050, "1", 1, null, null, null)], pedido, bolsas));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 1, null, null, null), new(Co055, "2", 1, null, null, null)], pedido, bolsas));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 101, null, null, null)], pedido, bolsas));
    }

    [Theory]
    [InlineData(100, 100, 0, 0, 0, 0, EstadosCargue.Reservado)]
    [InlineData(100, 40, 500, 0, 0, 0, EstadosCargue.Parcial)]
    [InlineData(100, 0, 100, 0, 0, 0, EstadosCargue.Disponible)]
    [InlineData(100, 0, 30, 0, 0, 200, EstadosCargue.EnCamino)]
    [InlineData(100, 0, 30, 0, 0, 0, EstadosCargue.Disponible)]
    [InlineData(100, 0, 0, 50, 10, 0, EstadosCargue.PorUbicar)]
    [InlineData(100, 0, 0, 0, 10, 0, EstadosCargue.NoDisponible)]
    [InlineData(100, 0, 0, 0, 0, 0, EstadosCargue.SinStock)]
    public void Estado_de_cada_especie(int cantidad, int reservado, int libre, int porUbicar, int noDisponible, int enCamino, string esperado) =>
        Assert.Equal(esperado, ReglasEmbarque.EstadoCargue(cantidad, reservado, libre, porUbicar, noDisponible, enCamino));

    [Fact]
    public void La_disponibilidad_separa_libre_reservado_enfermo_tratamiento_y_por_ubicar()
    {
        var filas = ReglasEmbarque.OrdenCargueManual(Preinvoice, [], []);
        var acuarios = new[]
        {
            Acuario("A-1", 80, este: 30, otros: 20), // libre 80 − 20 − 30 = 30
            Acuario("A-2", 15, liberacion: new DateOnly(2026, 12, 12)), // en tratamiento
            Acuario("A-3", 5, "enfermo"),
            Acuario(null, 40), // por ubicar
        };
        var enCamino = new[] { new EnCaminoCargueFila(Co055, "PP-0001", "Proveedor", null, "en_transito", 200) };

        var d = ReglasEmbarque.DisponibilidadCargue(filas, acuarios, enCamino)[0];

        Assert.Equal((120, 30, 30, 40, 20, 200), (d.Cantidad, d.Reservado, d.Libre, d.PorUbicar, d.NoDisponible, d.EnCamino));
        Assert.Equal(EstadosCargue.Parcial, d.Estado);
        Assert.Equal(Linea, d.LineaId);
        Assert.Equal([60, 0, 0, 0], acuarios.Select(a => a.Reservable)); // sano − reservado a otros
    }
}
