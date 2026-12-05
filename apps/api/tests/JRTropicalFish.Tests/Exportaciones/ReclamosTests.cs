using JRTropicalFish.Application.Exportaciones;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>
/// Ajustes de precio por reclamo en la nota crédito: el cliente acepta los peces a un precio menor (talla, calidad…). Se
/// acredita peces × (facturado − acordado), junto al DOA y con el descuento de la factura.
/// </summary>
public class ReclamosTests
{
    private static readonly Guid L190 = Guid.NewGuid();
    private static readonly Guid Tetra = Guid.NewGuid();
    private static readonly Guid Talla = Guid.NewGuid();

    // L190: 50 peces a 3,50 (2 muertos). Tetra: 2.000 a 0,12 y 300 de adición a 0,15.
    private static readonly EmbarqueEmpaqueFila[] Empaque =
    [
        Fila(1, L190, "LO290", 50, 1, 3.5m, doa: 2),
        Fila(4, Tetra, "TE075", 4, 500, 0.12m),
        Fila(5, Tetra, "TE075", 1, 300, 0.15m),
    ];

    private static EmbarqueEmpaqueFila Fila(int caja, Guid producto, string codigo, int bolsas, int peces, decimal precio, int doa = 0) =>
        new(Guid.NewGuid(), caja, caja, producto, codigo, codigo, null, null, null, "Export", 1m, 3490m, bolsas, peces, precio, doa, 0, 0, null);

    private static EmbarqueReclamoFila Reclamo(Guid producto, string codigo, int peces, decimal facturado, decimal nuevo) =>
        new(Guid.NewGuid(), producto, codigo, codigo, null, Talla, "Talla diferente / Different size", peces, facturado, nuevo, null, "Ana", DateTime.UtcNow);

    private static CrearReclamoRequest Pedido(Guid producto, int peces, decimal facturado, decimal nuevo) =>
        new(producto, Talla, peces, facturado, nuevo, "Llegaron más pequeños");

    [Fact]
    public void El_credito_es_la_diferencia_de_precio_por_los_peces_del_reclamo()
    {
        var r = Reclamo(L190, "LO290", 30, 3.5m, 2.5m);

        Assert.Equal(30m, r.Credito);
    }

    [Fact]
    public void La_nota_credito_suma_doa_y_reclamos_y_aplica_el_descuento_de_la_factura()
    {
        var reclamos = new[] { Reclamo(L190, "LO290", 30, 3.5m, 2.5m), Reclamo(Tetra, "TE075", 1000, 0.12m, 0.10m) };

        var nota = ReglasEmbarque.NotaCredito(Empaque, 10m, reclamos);

        Assert.Equal(7m, nota.SubtotalDoa); // 2 × 3,50
        Assert.Equal(50m, nota.SubtotalReclamos); // 30 × 1,00 + 1.000 × 0,02
        Assert.Equal(57m, nota.Subtotal);
        Assert.Equal(5.7m, nota.Descuento);
        Assert.Equal(51.3m, nota.Total);
        Assert.Equal(2, nota.Reclamos.Count);
    }

    [Fact]
    public void Sin_reclamos_la_nota_credito_es_solo_el_doa()
    {
        var nota = ReglasEmbarque.NotaCredito(Empaque, 0m);

        Assert.Equal((7m, 0m, 7m), (nota.SubtotalDoa, nota.SubtotalReclamos, nota.Total));
        Assert.Empty(nota.Reclamos);
    }

    [Fact]
    public void El_reclamo_valida_especie_y_precio_de_la_factura_motivo_precio_menor_y_peces_disponibles()
    {
        var motivos = new HashSet<Guid> { Talla };
        IReadOnlyList<EmbarqueReclamoFila> ninguno = [];

        Assert.Null(ReglasEmbarque.ValidarReclamo(Pedido(L190, 48, 3.5m, 2.5m), Empaque, ninguno, motivos));
        // 50 enviados − 2 muertos = 48: uno más no cabe.
        Assert.NotNull(ReglasEmbarque.ValidarReclamo(Pedido(L190, 49, 3.5m, 2.5m), Empaque, ninguno, motivos));
        // Un precio que no está en la factura de esa especie.
        Assert.NotNull(ReglasEmbarque.ValidarReclamo(Pedido(L190, 10, 3m, 2.5m), Empaque, ninguno, motivos));
        // El precio acordado debe ser menor.
        Assert.NotNull(ReglasEmbarque.ValidarReclamo(Pedido(L190, 10, 3.5m, 3.5m), Empaque, ninguno, motivos));
        // Motivo que no está en la lista.
        Assert.NotNull(ReglasEmbarque.ValidarReclamo(Pedido(L190, 10, 3.5m, 2m), Empaque, ninguno, new HashSet<Guid>()));
        // Lo ya reclamado a ese precio cuenta: de los 300 de la adición quedan 100.
        var previos = new[] { Reclamo(Tetra, "TE075", 200, 0.15m, 0.1m) };
        Assert.Null(ReglasEmbarque.ValidarReclamo(Pedido(Tetra, 100, 0.15m, 0.1m), Empaque, previos, motivos));
        Assert.NotNull(ReglasEmbarque.ValidarReclamo(Pedido(Tetra, 101, 0.15m, 0.1m), Empaque, previos, motivos));
        // El precio de la preinvoice (0,12) tiene sus 2.000 aparte.
        Assert.Null(ReglasEmbarque.ValidarReclamo(Pedido(Tetra, 2000, 0.12m, 0.1m), Empaque, previos, motivos));
    }

    [Fact]
    public void El_doa_no_puede_pasar_lo_enviado_menos_lo_reclamado()
    {
        var reclamos = new[] { Reclamo(L190, "LO290", 45, 3.5m, 2.5m) };
        var fila = Empaque[0];

        Assert.Null(ReglasEmbarque.ValidarDoaConReclamos(Empaque, new Dictionary<Guid, int> { [fila.Id] = 5 }, reclamos));
        Assert.NotNull(ReglasEmbarque.ValidarDoaConReclamos(Empaque, new Dictionary<Guid, int> { [fila.Id] = 6 }, reclamos));
    }
}
