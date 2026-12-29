using JRTropicalFish.Application.Inventario;

namespace JRTropicalFish.Tests.Inventario;

public class SemanaBodegaTests
{
    private static readonly DateOnly Lunes = new(2026, 12, 14);

    private static DespachoBodegaFila Despacho(string codigo, DateOnly? fecha, string? ciudad = null, string pais = "Japan", DateTime? vuelo = null, DateTime? ica = null) =>
        new(Guid.NewGuid(), codigo, "Cliente", ciudad, pais, "confirmado", fecha, vuelo, 100, 3, ica);

    private static CompraPendienteFila Compra(Guid pedido, string codigo, DateOnly? llegada, string? centro, int cantidad, int recibida = 0) =>
        new(pedido, codigo, Guid.NewGuid(), "Proveedor", Lunes.AddDays(-5), llegada, "enviado", Guid.NewGuid(), "LO001", "x", centro, cantidad, recibida);

    private static TareaBodegaFila Tarea(string titulo, DateOnly? fecha, bool hecha = false, int orden = 0) =>
        new(Guid.NewGuid(), titulo, fecha, null, null, null, hecha ? DateTime.UtcNow : null, hecha ? "Ana" : null, new DateTime(2026, 12, 1).AddMinutes(orden));

    private static SemanaBodega Calcular(
        IReadOnlyList<DespachoBodegaFila>? despachos = null,
        IReadOnlyList<CompraPendienteFila>? compras = null,
        IReadOnlyList<TareaBodegaFila>? tareas = null,
        DateOnly? hoy = null) =>
        SemanaBodegaCalculo.Calcular(Lunes, hoy ?? Lunes, despachos ?? [], compras ?? [], tareas ?? [], []);

    [Fact]
    public void La_rutina_alterna_alimentar_y_sifonear_y_el_domingo_no_tiene()
    {
        var s = Calcular();
        Assert.Equal(["Alimentar", "Sifonear", "Alimentar", "Sifonear", "Alimentar", "Sifonear", null], s.Dias.Select(d => d.Rutina));
    }

    [Fact]
    public void Los_despachos_se_numeran_por_fecha_y_el_pre_empaque_es_el_dia_antes()
    {
        var s = Calcular(despachos:
        [
            Despacho("EXP-002", Lunes, ciudad: "Tokyo"),
            Despacho("EXP-001", Lunes.AddDays(-1)), // salió el domingo anterior: no es de esta semana
            Despacho("EXP-003", Lunes.AddDays(6), pais: "Indonesia"),
            Despacho("EXP-004", Lunes.AddDays(7), pais: "Thailand"), // lunes siguiente: se pre-empaca este domingo
            Despacho("EXP-005", null),
        ]);

        Assert.Equal(["EXP-002", "EXP-003", "EXP-004", "EXP-005"], s.Despachos.Select(d => d.Codigo));
        Assert.Equal([1, 2, 3, 4], s.Despachos.Select(d => d.Numero));
        Assert.Equal(["Tokyo", "Indonesia", "Thailand", "Japan"], s.Despachos.Select(d => d.Destino));
        Assert.Equal([1], s.Dias[0].Despachos);
        Assert.Equal([2], s.Dias[6].Despachos);
        Assert.Equal([2], s.Dias[5].PreEmpaque);
        Assert.Equal([3], s.Dias[6].PreEmpaque);
        Assert.Empty(s.Dias[0].PreEmpaque); // el pre-empaque del EXP-002 fue el domingo de la semana anterior
    }

    [Fact]
    public void La_hora_del_vuelo_va_en_hora_de_Bogota()
    {
        var s = Calcular(despachos: [Despacho("EXP-001", Lunes, vuelo: new DateTime(2026, 12, 15, 2, 15, 0, DateTimeKind.Utc))]);
        Assert.Equal("21:15", s.Despachos[0].Hora);
    }

    [Fact]
    public void La_visita_del_ICA_va_en_su_dia_aunque_el_despacho_salga_la_semana_siguiente()
    {
        // Visita el viernes 18 a las 9:00 en Bogotá (14:00 UTC); el despacho sale el martes 22.
        var s = Calcular(despachos:
        [
            Despacho("EXP-010", Lunes.AddDays(8), pais: "Thailand", ica: new DateTime(2026, 12, 18, 14, 0, 0, DateTimeKind.Utc)),
            Despacho("EXP-011", Lunes.AddDays(9)), // sale la semana siguiente y no tiene visita esta semana: no va
        ]);

        Assert.Equal(["EXP-010"], s.Despachos.Select(d => d.Codigo));
        Assert.Equal(new DateOnly(2026, 12, 18), s.Despachos[0].VisitaIcaFecha);
        Assert.Equal("09:00", s.Despachos[0].VisitaIcaHora);
        Assert.Equal([1], s.Dias[4].Ica);
        Assert.All(s.Dias, d => Assert.Empty(d.Despachos));
        Assert.Contains("Visita ICA 1 · Thailand 09:00", SemanaBodegaCalculo.TextoDia(s.Dias[4], s));
    }

    [Fact]
    public void Las_llegadas_se_agrupan_por_pedido_con_su_procedencia_y_lo_que_falta()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();
        var s = Calcular(
            hoy: Lunes.AddDays(2),
            compras:
            [
                Compra(a, "PP-002", Lunes.AddDays(4), "Leticia", 100, 40),
                Compra(a, "PP-002", Lunes.AddDays(4), "Leticia", 50),
                Compra(b, "PP-001", Lunes.AddDays(1), "Inírida", 30), // martes: ya pasó y no ha llegado
                Compra(c, "PP-003", Lunes.AddDays(9), "Arauca", 10), // semana siguiente: no va
                Compra(d, "PP-004", null, null, 20),
            ]);

        Assert.Equal(["PP-001", "PP-002", "PP-004"], s.Llegadas.Select(l => l.PedidoCodigo));
        Assert.Equal(["Inírida", "Leticia", "Proveedor"], s.Llegadas.Select(l => l.Procedencia));
        Assert.Equal([30, 110, 20], s.Llegadas.Select(l => l.Peces));
        Assert.Equal([true, false, false], s.Llegadas.Select(l => l.Atrasada));
        Assert.Equal([1], s.Dias[1].Llegadas);
        Assert.Equal([2], s.Dias[4].Llegadas);
    }

    [Fact]
    public void Los_pendientes_se_numeran_por_fecha_y_los_sin_fecha_van_al_final()
    {
        var s = Calcular(
            hoy: Lunes.AddDays(2),
            tareas:
            [
                Tarea("Lavar acuarios", Lunes.AddDays(1), orden: 3),
                Tarea("Cotizar piscinas", null, orden: 1),
                Tarea("Especies Nicaragua", Lunes, hecha: true, orden: 2),
                Tarea("Arreglar zona A-D", Lunes.AddDays(1), orden: 0),
            ]);

        Assert.Equal(["Especies Nicaragua", "Arreglar zona A-D", "Lavar acuarios", "Cotizar piscinas"], s.Pendientes.Select(p => p.Titulo));
        Assert.Equal([false, true, true, false], s.Pendientes.Select(p => p.Atrasada)); // lo hecho no queda atrasado
        Assert.Equal([1], s.Dias[0].Pendientes);
        Assert.Equal([2, 3], s.Dias[1].Pendientes);
        Assert.Contains("Pendiente 1 · Especies Nicaragua (hecho)", SemanaBodegaCalculo.TextoDia(s.Dias[0], s));
    }
}
