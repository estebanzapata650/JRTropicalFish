using ClosedXML.Excel;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Infrastructure.Informes;

namespace JRTropicalFish.Tests.Exportaciones;

/// <summary>Los documentos del embarque en Excel: el mismo modelo del PDF con el formato de la proforma y las cifras como números.</summary>
public class DocumentoExcelTests
{
    private static InformeModelo Modelo() => new(
        "Credit note", "N° 12187-01", "JR TROPICAL FISH LTDA", "Ana", DateTime.UtcNow,
        [
            new SeccionBloques("",
            [
                new BloqueInforme("CUSTOMER", [new("Client", "Kamihata"), new("City", "TOKIO")]),
                new BloqueInforme("DOCUMENT", [new("Credit note N°", "12187-01"), new("AWB", "157-32853470")]),
            ]),
            new SeccionTabla("DOA", ["COD", "SCIENTIFIC NAME", "DOA", "PRICE", "TOTAL"],
            [
                ["LO290", "Panaque Nigrolineatus", "12", "6.50", "78.00"],
                ["TE075", "Paracheirodon Axelrodi", "1,200", "0.06", "72.00"],
            ])
            {
                Totales = [["", "Subtotal", "1,212", "", "150.00"]],
            },
        ]);

    [Fact]
    public void Las_cifras_quedan_como_numeros_y_los_codigos_como_texto()
    {
        using var libro = new XLWorkbook(new MemoryStream(new GeneradorInformeExcel().Generar(Modelo())));
        var hoja = libro.Worksheet(1);
        var celdas = hoja.CellsUsed().ToList();

        var encabezado = celdas.Single(c => c.GetString() == "SCIENTIFIC NAME");
        Assert.True(encabezado.Style.Font.Bold);
        Assert.Equal(XLColor.FromHtml("#DDEBF7"), encabezado.Style.Fill.BackgroundColor);

        var fila = encabezado.Address.RowNumber + 2;
        var col = encabezado.Address.ColumnNumber;
        Assert.Equal("TE075", hoja.Cell(fila, col - 1).GetString());
        Assert.True(hoja.Cell(fila, col).Style.Font.Italic);
        Assert.Equal(1200m, hoja.Cell(fila, col + 1).GetValue<decimal>());
        Assert.Equal("#,##0", hoja.Cell(fila, col + 1).Style.NumberFormat.Format);
        Assert.Equal(0.06m, hoja.Cell(fila, col + 2).GetValue<decimal>());
        Assert.Equal("#,##0.00", hoja.Cell(fila, col + 2).Style.NumberFormat.Format);

        var total = hoja.Cell(fila + 1, col + 3);
        Assert.Equal(150m, total.GetValue<decimal>());
        Assert.True(total.Style.Font.Bold);

        // La guía con guion y el número de la nota quedan como texto.
        Assert.Contains(celdas, c => c.GetString() == "157-32853470");
        Assert.Contains(celdas, c => c.GetString() == "CREDIT NOTE");
        Assert.Contains(celdas, c => c.GetString() == "JR TROPICAL FISH LTDA");
    }

    [Fact]
    public void En_un_documento_en_espanol_el_punto_es_de_miles()
    {
        var modelo = new InformeModelo("Orden de cargue", null, "JR", "Ana", DateTime.UtcNow,
            [new SeccionTabla("", ["CAJA N°", "CANTIDAD", "CAJAS"], [["4-5", "2.000", "1,5"]])])
        { Cultura = "es-CO" };

        using var libro = new XLWorkbook(new MemoryStream(new GeneradorInformeExcel().Generar(modelo)));
        var celdas = libro.Worksheet(1).CellsUsed().ToList();

        Assert.Contains(celdas, c => c.DataType == XLDataType.Number && c.GetValue<decimal>() == 2000m);
        Assert.Contains(celdas, c => c.DataType == XLDataType.Number && c.GetValue<decimal>() == 1.5m);
        Assert.Contains(celdas, c => c.GetString() == "4-5");
    }
}
