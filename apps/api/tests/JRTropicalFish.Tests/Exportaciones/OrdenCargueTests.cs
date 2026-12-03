using JRTropicalFish.Application.Exportaciones;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>Orden de cargue manual: el pedido con sus adiciones y lo que escribe bodega, en el orden que bodega decide.</summary>
public class OrdenCargueTests
{
    private static readonly Guid Co055 = Guid.NewGuid();
    private static readonly Guid Co125 = Guid.NewGuid();
    private static readonly Guid Lo050 = Guid.NewGuid();

    private static readonly EmbarqueLineaFila[] Preinvoice =
    [
        new(Guid.NewGuid(), 1, Co055, "CO055", "Corydoras concolor", "Corydora Concolor Mediana", null, "M", 120, 0.29m, 1m, "1 * 120", null),
        new(Guid.NewGuid(), 2, Co125, "CO125", "Corydoras arauca", "Corydora Rio Arauca", null, "S", 2000, 0.15m, 0, null, "frágil"),
    ];

    private static EmbarqueAdicionFila Adicion(Guid producto, string codigo, int cantidad) =>
        new(Guid.NewGuid(), producto, codigo, "Cientifico", "Comun", null, cantidad, 1m, "El cliente pidió más", "Ana", DateTime.UtcNow);

    [Fact]
    public void Sin_guardar_sigue_la_preinvoice_con_sus_adiciones_y_su_empaque_de_partida()
    {
        var filas = ReglasEmbarque.OrdenCargueManual(Preinvoice, [Adicion(Co125, "CO125", 500), Adicion(Lo050, "LO050", 40)], []);

        Assert.Equal(["CO055", "CO125", "LO050"], filas.Select(f => f.ProductoCodigo));
        Assert.Equal("1 * 120", filas[0].Empaque);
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
            new(Co125, 1, "4 - 7", 4m, "4 * 500", "500 - 600", "A-12, A-14", null, "Bodega", DateTime.UtcNow),
            new(Guid.NewGuid(), 2, "9", 1m, null, null, null, null, "Bodega", DateTime.UtcNow), // ya no está en el pedido
        };

        var filas = ReglasEmbarque.OrdenCargueManual(Preinvoice, [], guardadas);

        Assert.Equal(["CO125", "CO055"], filas.Select(f => f.ProductoCodigo));
        Assert.Equal(("4 - 7", 4m, "4 * 500", "500 - 600", "A-12, A-14"), (filas[0].Caja, filas[0].Cajas, filas[0].Empaque, filas[0].CantidadBolsa, filas[0].Acuarios));
        Assert.Null(filas[0].Nota);
    }

    [Fact]
    public void Solo_acepta_especies_del_pedido_sin_repetir()
    {
        var pedido = new HashSet<Guid> { Co055, Co125 };
        Assert.Null(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 1, "1 * 120", "120 - 140", "A-1", null)], pedido));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Lo050, "1", 1, null, null, null, null)], pedido));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 1, null, null, null, null), new(Co055, "2", 1, null, null, null, null)], pedido));
        Assert.NotNull(ReglasEmbarque.ValidarOrdenCargue([new(Co055, "1", 101, null, null, null, null)], pedido));
    }
}
