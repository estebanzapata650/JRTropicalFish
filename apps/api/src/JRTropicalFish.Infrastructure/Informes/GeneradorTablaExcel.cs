using ClosedXML.Excel;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>Una hoja con título, encabezado y una tabla con filtro. ClosedXML (MIT) solo vive en Infrastructure.</summary>
public sealed class GeneradorTablaExcel : IGeneradorTablaExcel
{
    public byte[] Generar(string hoja, string titulo, IReadOnlyList<string> encabezado, IReadOnlyList<string> columnas, IReadOnlyList<IReadOnlyList<object?>> filas)
    {
        using var libro = new XLWorkbook();
        var h = libro.Worksheets.Add(hoja.Length > 31 ? hoja[..31] : hoja);
        h.Cell(1, 1).Value = titulo;
        h.Cell(1, 1).Style.Font.Bold = true;
        h.Cell(1, 1).Style.Font.FontSize = 14;
        var fila = 2;
        foreach (var linea in encabezado)
        {
            h.Cell(fila++, 1).Value = linea;
        }

        fila++;
        var inicio = fila;
        for (var c = 0; c < columnas.Count; c++)
        {
            h.Cell(fila, c + 1).Value = columnas[c];
        }

        foreach (var datos in filas)
        {
            fila++;
            for (var c = 0; c < datos.Count; c++)
            {
                var celda = h.Cell(fila, c + 1);
                switch (datos[c])
                {
                    case null:
                        break;
                    case int n:
                        celda.Value = n;
                        celda.Style.NumberFormat.Format = "#,##0";
                        break;
                    case decimal d:
                        celda.Value = d;
                        celda.Style.NumberFormat.Format = "#,##0.00";
                        break;
                    default:
                        celda.Value = datos[c]!.ToString();
                        break;
                }
            }
        }

        var rango = h.Range(inicio, 1, Math.Max(fila, inicio), columnas.Count);
        var tabla = rango.CreateTable();
        tabla.Theme = XLTableTheme.TableStyleLight9;
        h.Columns(1, columnas.Count).AdjustToContents(inicio, Math.Max(fila, inicio));
        h.SheetView.FreezeRows(inicio);
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }
}
