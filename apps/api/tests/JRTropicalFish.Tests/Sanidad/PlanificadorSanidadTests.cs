using JRTropicalFish.Application.Inventario;
using JRTropicalFish.Application.Sanidad;
using JRTropicalFish.Domain.Inventario;
using JRTropicalFish.Domain.Sanidad;

namespace JRTropicalFish.Tests.Sanidad;

/// <summary>El planificador semanal: ayunos proyectados por los vuelos, tratamientos, dietas y retiros.</summary>
public class PlanificadorSanidadTests
{
    private static readonly DateOnly Lunes = new(2026, 12, 7);
    private static readonly Guid Acuario = Guid.NewGuid();
    private static readonly Guid Lote = Guid.NewGuid();
    private static readonly Guid Producto = Guid.NewGuid();
    private static readonly Guid Grupo = Guid.NewGuid();
    private static readonly Guid Zona = Guid.NewGuid();

    private static readonly SanidadAcuarioFila AcuarioA12 = new(Acuario, "A-12", "Bodega", 80, null, null);

    private static SanidadExistenciaFila Existencia(
        int cantidad = 100, DateTime? llegada = null, int ayunoLlegada = 0, string? zonaColor = null, int? zonaHoras = null) =>
        new(Acuario, Lote, "LOT-0001", Producto, "LO005", "Otocinclus affinis", Grupo, null, null, Condiciones.Sano, cantidad,
            llegada ?? new DateTime(2026, 11, 1, 15, 0, 0, DateTimeKind.Utc), ayunoLlegada,
            zonaColor is null ? null : Zona, zonaColor, zonaHoras);

    private static DietaFila Dieta() => new(Guid.NewGuid(), Grupo, "Loricáridos", null, null, null, Guid.NewGuid(), "Spirulina", "g", 2, 1.5m, null);

    /// <summary>Hora de Bogotá → UTC.</summary>
    private static DateTime Bogota(int dia, int hora) => new DateTime(2026, 12, dia, hora, 0, 0, DateTimeKind.Utc).AddHours(5);

    private static PlanSemanal Calcular(
        IReadOnlyList<SanidadExistenciaFila>? existencias = null,
        IReadOnlyList<TratamientoVigenteFila>? tratamientos = null,
        IReadOnlyList<AplicacionFila>? aplicaciones = null,
        IReadOnlyList<SanidadReservaFila>? reservas = null,
        IReadOnlyList<DietaFila>? dietas = null) =>
        PlanificadorSanidad.Calcular(Lunes, Lunes, Bogota(7, 8), 48, [AcuarioA12], existencias ?? [Existencia()], tratamientos ?? [],
            aplicaciones ?? [], reservas ?? [], [], dietas ?? [Dieta()]);

    [Fact]
    public void El_lunes_de_la_semana()
    {
        Assert.Equal(Lunes, PlanificadorSanidad.Lunes(new DateOnly(2026, 12, 9)));
        Assert.Equal(Lunes, PlanificadorSanidad.Lunes(new DateOnly(2026, 12, 13)));
        Assert.Equal(Lunes, PlanificadorSanidad.Lunes(Lunes));
    }

    [Fact]
    public void Un_vuelo_proyecta_48_horas_de_ayuno_y_despues_salen_los_peces()
    {
        // Vuelo el miércoles a las 14:00: el ayuno empieza el lunes a las 14:00.
        var reserva = new SanidadReservaFila(Acuario, Lote, 60, Guid.NewGuid(), "PC-0001", "Kamihata", Guid.NewGuid(), "EXP-001", Bogota(9, 14), new DateOnly(2026, 12, 9), "NRT");
        var dias = Calcular(reservas: [reserva]).Acuarios.Single().Dias;

        Assert.Equal(AlimentacionPlan.Parcial, dias[0].Alimentacion);
        Assert.Equal("14:00", dias[0].Ayunos.Single().Desde);
        Assert.Equal(AlimentacionPlan.Ayuno, dias[1].Alimentacion);
        Assert.Empty(dias[1].Raciones);
        Assert.Equal(AlimentacionPlan.Parcial, dias[2].Alimentacion);
        Assert.Equal("14:00", dias[2].Ayunos.Single().Hasta);
        Assert.Equal("EXP-001", dias[2].Vuelos.Single().Codigo);
        Assert.Equal(60, dias[2].Vuelos.Single().Peces);

        // Del jueves en adelante quedan los 40 que no salieron, con su ración.
        Assert.Equal(40, dias[3].Peces);
        Assert.Equal(AlimentacionPlan.Alimentar, dias[3].Alimentacion);
        Assert.Equal(0.6m, dias[3].Raciones.Single().CantidadToma);
    }

    [Fact]
    public void Un_tratamiento_con_ayuno_marca_sus_dias_y_luego_el_retiro()
    {
        var trt = Guid.NewGuid();
        var tratamiento = new TratamientoVigenteFila(trt, "TRT-0001", Acuario, EstadosTratamiento.Activo,
            Lunes, Lunes.AddDays(1), Lunes.AddDays(5), "Levamisol", true, false, 1);
        AplicacionFila Aplicacion(int dia, string accion, decimal? cantidad = null, int? agua = null) => new(
            Guid.NewGuid(), trt, "TRT-0001", Acuario, "A-12", Lunes.AddDays(dia), dia + 1, 2, 1, accion,
            accion == AccionesSanidad.Medicar ? Guid.NewGuid() : null, accion == AccionesSanidad.Medicar ? "Levamisol" : null,
            agua, cantidad, null, accion == AccionesSanidad.Medicar ? "ml" : null, EstadosAplicacion.Pendiente, null, null, null, null);

        var dias = Calcular(
            tratamientos: [tratamiento],
            aplicaciones: [Aplicacion(0, AccionesSanidad.Medicar, 0.48m), Aplicacion(1, AccionesSanidad.CambioAgua, agua: 80)]).Acuarios.Single().Dias;

        Assert.Equal(AlimentacionPlan.Ayuno, dias[0].Alimentacion);
        Assert.Equal("Levamisol 0,48 ml", dias[0].Tareas.Single().Texto);
        Assert.Equal(1, dias[0].Tratamiento!.Dia);
        Assert.Equal("Cambio de agua 80 %", dias[1].Tareas.Single().Texto);
        Assert.Equal(2, dias[1].Tratamiento!.Dia);

        // Termina el martes; libera el sábado: miércoles a viernes en retiro, sábado ya no.
        Assert.Equal(AlimentacionPlan.Alimentar, dias[2].Alimentacion);
        Assert.Equal(Lunes.AddDays(5), dias[2].RetiroHasta);
        Assert.Equal(Lunes.AddDays(5), dias[4].RetiroHasta);
        Assert.Null(dias[5].RetiroHasta);
        Assert.Contains("Retiro hasta 12/12", PlanificadorSanidad.TextoCelda(dias[2]), StringComparison.Ordinal);
    }

    [Fact]
    public void Sin_dieta_no_inventa_racion_y_avisa()
    {
        var plan = Calcular(dietas: []);
        var lunes = plan.Acuarios.Single().Dias[0];

        Assert.True(lunes.SinDieta);
        Assert.Empty(lunes.Raciones);
        Assert.Contains(plan.Avisos, a => a.Contains("LO005", StringComparison.Ordinal));
    }

    [Fact]
    public void El_ayuno_de_llegada_termina_a_su_hora()
    {
        var plan = Calcular(existencias: [Existencia(llegada: Bogota(7, 6), ayunoLlegada: 24)]);
        var dias = plan.Acuarios.Single().Dias;

        Assert.Equal(AlimentacionPlan.Parcial, dias[0].Alimentacion);
        Assert.Equal("06:00", dias[0].Ayunos.Single().Desde);
        Assert.Equal(AlimentacionPlan.Parcial, dias[1].Alimentacion);
        Assert.Equal("06:00", dias[1].Ayunos.Single().Hasta);
        Assert.Equal(AlimentacionPlan.Alimentar, dias[2].Alimentacion);
    }

    [Fact]
    public void En_zona_roja_el_ayuno_pre_vuelo_es_de_60_horas()
    {
        // Vuelo el miércoles a las 14:00: con 60 h el ayuno empieza el lunes a las 02:00 (no a las 14:00).
        var reserva = new SanidadReservaFila(Acuario, Lote, 60, Guid.NewGuid(), "PC-0001", "Kamihata", Guid.NewGuid(), "EXP-001", Bogota(9, 14), new DateOnly(2026, 12, 9), "NRT");
        var acuario = Calcular(existencias: [Existencia(zonaColor: ColoresZona.Roja, zonaHoras: 60)], reservas: [reserva]).Acuarios.Single();

        Assert.Equal(60, acuario.HorasAyuno);
        Assert.Equal(ColoresZona.Roja, acuario.Zona);
        Assert.Equal(1.5m, acuario.Factor);
        Assert.Equal("02:00", acuario.Dias[0].Ayunos.Single().Desde);
    }

    [Fact]
    public void El_fortalecimiento_sale_cada_n_dias_desde_la_llegada_y_marca_lo_hecho()
    {
        var plan = new PlanFortalecimientoFila(Guid.NewGuid(), null, null, Grupo, "Loricáridos", null, null, null, Guid.NewGuid(), "Vitamina C",
            TiposProductoSanidad.Vitamina, ViasFortalecimiento.Agua, 3, null, true);
        // Llegó el martes 1/12: toca el 1, 4, 7, 10… → en la semana del lunes 7: lunes 7 y jueves 10.
        var existencia = Existencia(llegada: Bogota(1, 10));
        var hecho = new RegistroFortalecimientoFila(Acuario, plan.Id, Lunes, "Operario", Bogota(7, 9));
        var dias = PlanificadorSanidad.Calcular(Lunes, Lunes, Bogota(7, 8), 48, [AcuarioA12], [existencia], [], [], [], [], [Dieta()],
            [plan], [hecho]).Acuarios.Single().Dias;

        Assert.True(dias[0].Fortalecimiento.Single().Hecho);
        Assert.Empty(dias[1].Fortalecimiento);
        Assert.False(dias[3].Fortalecimiento.Single().Hecho);
        Assert.Contains("Vitamina C (agua)", PlanificadorSanidad.TextoCelda(dias[3]));
    }

    [Fact]
    public void Lo_que_llega_se_agrupa_por_pedido_con_su_procedencia_y_sus_especies()
    {
        var pedido = Guid.NewGuid();
        CompraPendienteFila Linea(string codigo, string? centro, int cantidad, int recibida = 0) => new(
            pedido, "PP-0001", Guid.NewGuid(), "Acuarios del Amazonas", Lunes, Lunes.AddDays(5), "en_transito",
            Guid.NewGuid(), codigo, "Especie " + codigo, centro, cantidad, recibida);
        var compras = new[]
        {
            Linea("CC240", "Leticia", 300), Linea("AP032", "Leticia", 500, 100), Linea("LO005", "Inirida", 200),
            Linea("TE010", null, 50, 50), // ya llegó completa: no cuenta
        };

        var llegada = PlanificadorSanidad.Calcular(Lunes, Lunes, Bogota(7, 8), 48, [AcuarioA12], [Existencia()], [], [], [], compras, [Dieta()])
            .PorLlegar.Single();

        Assert.Equal(new DateOnly(2026, 12, 12), llegada.Fecha);
        Assert.Equal("Leticia, Inirida", llegada.Procedencia);
        Assert.Equal(900, llegada.Peces);
        Assert.Equal(["AP032", "CC240", "LO005"], llegada.Lineas.Select(l => l.ProductoCodigo));
        Assert.Equal(400, llegada.Lineas[0].Peces);
    }

    [Fact]
    public void Sin_centro_de_acopio_la_procedencia_es_el_proveedor() =>
        Assert.Equal("Kamihata", PlanificadorSanidad.Procedencia([null, " "], "Kamihata"));

    [Fact]
    public void Se_ven_las_llegadas_de_esta_semana_y_la_siguiente()
    {
        CompraPendienteFila Pedido(string codigo, DateOnly? llegada) => new(
            Guid.NewGuid(), codigo, Guid.NewGuid(), "Proveedor", Lunes, llegada, "enviado",
            Guid.NewGuid(), "CC240", "Pterophyllum altum", "Leticia", 100, 0);
        var compras = new[]
        {
            Pedido("PP-1", Lunes.AddDays(-3)), Pedido("PP-2", Lunes.AddDays(5)), Pedido("PP-3", Lunes.AddDays(13)),
            Pedido("PP-4", Lunes.AddDays(14)), Pedido("PP-5", null),
        };

        var codigos = PlanificadorSanidad.Calcular(Lunes, Lunes, Bogota(7, 8), 48, [AcuarioA12], [Existencia()], [], [], [], compras, [Dieta()])
            .PorLlegar.Select(l => l.PedidoCodigo);

        Assert.Equal(["PP-1", "PP-2", "PP-3", "PP-5"], codigos);
    }
}
