using ClosedXML.Excel;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Infrastructure.Informes;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>Proforma en Excel para la VUCE: especies y cantidades reales; el valor unitario en blanco y el total como fórmula.</summary>
public class ProformaExcelTests
{
    [Fact]
    public void Lleva_especies_y_cantidades_con_el_valor_unitario_en_blanco()
    {
        var proforma = new ProformaExcel(
            "JR TROPICAL FISH LTDA", "PRO-001", new DateOnly(2026, 12, 3), "Kamihata", "1-2-3 Tokio", "Tokio", "Japón",
            [
                new LineaDeclarada("91", "Characidae", "Paracheirodon axelrodi", "Cardenal", 2000, 120m),
                new LineaDeclarada("336", "Loricariidae", "Panaque sp.", "Cucha", 50, 450m),
            ]);

        using var libro = new XLWorkbook(new MemoryStream(new GeneradorInformeAunapExcel().GenerarProforma(proforma)));
        var hoja = libro.Worksheet("Proforma");

        Assert.Equal("PRO-001", hoja.Cell("F4").GetString());
        Assert.Equal("JAPÓN", hoja.Cell("C6").GetString());
        Assert.Equal("VLR UNIT (USD)", hoja.Cell("F9").GetString());
        Assert.Equal("91", hoja.Cell("B10").GetString());
        Assert.Equal("Paracheirodon axelrodi", hoja.Cell("C10").GetString());
        Assert.Equal(2000, hoja.Cell("E10").GetValue<int>());
        Assert.Equal(50, hoja.Cell("E11").GetValue<int>());

        // El valor no viaja: la celda queda vacía y el total se calcula cuando se diligencia.
        Assert.True(hoja.Cell("F10").IsEmpty());
        Assert.True(hoja.Cell("F11").IsEmpty());
        Assert.Equal("IF(F10=\"\",\"\",E10*F10)", hoja.Cell("G10").FormulaA1);
        Assert.Equal("SUM(E10:E11)", hoja.Cell("E12").FormulaA1);
        Assert.Equal("SUM(G10:G11)", hoja.Cell("G12").FormulaA1);
        Assert.Empty(hoja.Pictures);
        Assert.Equal("JR TROPICAL FISH LTDA", hoja.Cell("B1").GetString());
    }

    [Fact]
    public void Con_logo_lo_pone_arriba_a_la_izquierda()
    {
        // PNG de 1×1 px.
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var proforma = new ProformaExcel(
            "JR TROPICAL FISH LTDA", "PRO-001", new DateOnly(2026, 12, 3), "Kamihata", null, null, null,
            [new LineaDeclarada("91", "Characidae", "Paracheirodon axelrodi", "Cardenal", 2000, 120m)], png);

        using var libro = new XLWorkbook(new MemoryStream(new GeneradorInformeAunapExcel().GenerarProforma(proforma)));
        var hoja = libro.Worksheet("Proforma");

        Assert.Single(hoja.Pictures);
        Assert.Equal("JR TROPICAL FISH LTDA", hoja.Cell("C1").GetString());
    }
}
