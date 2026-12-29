using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Application.Inventario;
using JRTropicalFish.Domain.Inventario;
using JRTropicalFish.Infrastructure.Informes;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>El certificado de trazabilidad: sale solo de lo despachado y de lo registrado en Sanidad.</summary>
public class CertificadoTrazabilidadTests
{
    private static readonly Guid LoteA = Guid.NewGuid();
    private static readonly Guid LoteB = Guid.NewGuid();

    // Despachado el 5 de diciembre a las 19:47 de Bogotá (00:47 UTC del 6).
    private static readonly DateTime Despacho = new(2026, 12, 6, 0, 47, 0, DateTimeKind.Utc);

    private static TrazabilidadLoteFila Lote(Guid id, string codigo, DateOnly ingreso) => new(
        id, codigo, Guid.NewGuid(), "LO305", "Panaque Sp. L191", "L191 Medium | Dull Eyed Royal Pleco", null, "Florencia", "Amazonas",
        null, ingreso, Despacho, 25, 2.5m, 0m);

    private static TrazabilidadSanidadFila Med(Guid lote, int dia, string nombre, string categoria = "preventivo") =>
        new(lote, ClasesTrazabilidad.Medicacion, new DateOnly(2026, 12, dia), null, categoria, nombre, nombre, null, null);

    private static TrazabilidadSanidadFila Comida(Guid lote, DateTime utc, string alimento) =>
        new(lote, ClasesTrazabilidad.Alimentacion, DateOnly.FromDateTime(utc), utc, "seco", alimento, null, null, 2m);

    [Fact]
    public void Los_dias_en_bodega_van_del_ingreso_al_despacho_en_hora_de_Colombia()
    {
        // 00:47 UTC del 6 es el 5 en Bogotá: del 1 al 5 son 4 días.
        Assert.Equal(4, CertificadoTrazabilidad.DiasEnBodega(Lote(LoteA, "LOT-1", new DateOnly(2026, 12, 1))));
    }

    [Fact]
    public void La_medicacion_se_agrupa_por_producto_con_sus_dias_distintos()
    {
        var sanidad = new[]
        {
            Med(LoteA, 3, "Acriflavina"), Med(LoteA, 4, "Acriflavina"), Med(LoteA, 4, "Acriflavina"),
            Med(LoteA, 2, "Oxitetraciclina", "tratamiento"),
            new TrazabilidadSanidadFila(LoteA, ClasesTrazabilidad.Fortalecimiento, new DateOnly(2026, 12, 3), null, "fortalecimiento", "Vitaminas", null, null, null),
            Comida(LoteA, Despacho.AddDays(-2), "Truchina"),
        };

        var medicacion = CertificadoTrazabilidad.Medicacion(sanidad);

        Assert.Equal(3, medicacion.Count);
        Assert.Equal("Oxitetraciclina", medicacion[0].Nombre);
        var acriflavina = medicacion.Single(m => m.Nombre == "Acriflavina");
        Assert.Equal([new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4)], acriflavina.Fechas);
        Assert.Equal("fortalecimiento", medicacion.Single(m => m.Nombre == "Vitaminas").Categoria);
    }

    [Theory]
    [InlineData(new[] { 3 }, "Dec 3, 2026")]
    [InlineData(new[] { 3, 4, 5 }, "Dec 3 – 5, 2026")]
    [InlineData(new[] { 3, 5 }, "Dec 3, 2026, Dec 5, 2026")]
    public void El_rango_de_fechas_junta_los_dias_seguidos(int[] dias, string esperado)
    {
        Assert.Equal(esperado, CertificadoTrazabilidad.Rango([.. dias.Select(d => new DateOnly(2026, 12, d))]));
    }

    [Fact]
    public void Las_horas_sin_comer_van_de_la_ultima_ronda_al_despacho_y_sin_rondas_no_se_inventan()
    {
        var lotes = new[] { Lote(LoteA, "LOT-1", new DateOnly(2026, 12, 1)), Lote(LoteB, "LOT-2", new DateOnly(2026, 12, 1)) };
        var sanidad = new[]
        {
            Comida(LoteA, Despacho.AddHours(-60), "Truchina"),
            Comida(LoteA, Despacho.AddHours(-49.5), "Pulga de agua"),
            new TrazabilidadSanidadFila(LoteA, ClasesTrazabilidad.Dieta, null, null, "seco", "Truchina", null, 2, 1.5m),
        };

        var alimentacion = CertificadoTrazabilidad.Alimentacion(lotes, sanidad);

        var a = alimentacion[0];
        Assert.Equal(2, a.Rondas);
        Assert.Equal(49.5m, a.HorasSinComer);
        Assert.Equal(["Daphnia (water flea)", "Truchina (trout pellets)"], a.Alimentos);
        Assert.Equal(["Truchina (trout pellets) 2×/day"], a.Dieta);

        var b = alimentacion[1];
        Assert.Equal(0, b.Rondas);
        Assert.Null(b.HorasSinComer);
        Assert.Null(b.UltimaComida);
    }

    [Fact]
    public void El_certificado_en_ingles_dice_cuando_no_hay_medicacion_y_se_dibuja_en_PDF()
    {
        var datos = new DatosCertificadoTrazabilidad(
            new PedidoClienteFila(
                Guid.NewGuid(), "PC-0001", Guid.NewGuid(), "Kamihata", Guid.NewGuid(), "Ana", null, null, null, new DateOnly(2026, 12, 1), "Tokio",
                EstadosPedidoCliente.Despachado, null, 25, 25, null, DateTime.UtcNow),
            null, null,
            [Lote(LoteA, "LOT-1", new DateOnly(2026, 12, 1))],
            [Comida(LoteA, Despacho.AddHours(-50), "Truchina")],
            new DatosEmpresaInfo("JR TROPICAL FISH LTDA", null, null, null, null, null, null, null, null, null, null, null, "Ana", null, null, null, null),
            null, "Ana", new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc));

        var modelo = CertificadoTrazabilidad.Construir(datos);

        Assert.Equal("TRACEABILITY CERTIFICATE", modelo.Titulo);
        Assert.True(modelo.Horizontal);
        Assert.Contains(modelo.Secciones.OfType<SeccionTexto>(), s => s.Titulo == "Medication and treatments" && s.Contenido.StartsWith("No medication", StringComparison.Ordinal));
        var lotes = modelo.Secciones.OfType<SeccionTabla>().Single(t => t.Titulo == "Shipped lots");
        Assert.Equal("Florencia · Amazonas basin", lotes.Filas[0][6]);
        Assert.Equal("L191 Medium", lotes.Filas[0][3]);

        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community; // como en Program.cs
        var pdf = new GeneradorInformePdfQuestPdf().Generar(modelo);
        Assert.True(pdf.Length > 1000);
    }
}
