using ClosedXML.Excel;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>
/// Una hoja con título, encabezado y una tabla con filtro, con el aspecto del libro «PM-COM-VTA. Formatos Comerciales»
/// (<see cref="EstiloComercial"/>): Arial Nova 10, título en azul, encabezado en negrita sin relleno, líneas finas y marco
/// grueso. ClosedXML (MIT) solo vive en Infrastructure.
/// </summary>
public sealed class GeneradorTablaExcel : IGeneradorTablaExcel
{
    public byte[] Generar(string hoja, string titulo, IReadOnlyList<string> encabezado, IReadOnlyList<string> columnas, IReadOnlyList<IReadOnlyList<object?>> filas)
    {
        using var libro = new XLWorkbook();
        libro.Style.Font.FontName = EstiloComercial.Fuente;
        libro.Style.Font.FontSize = 10;
        var h = libro.Worksheets.Add(hoja.Length > 31 ? hoja[..31] : hoja);
        h.Style.Font.FontName = EstiloComercial.Fuente;
        h.Style.Font.FontSize = 10;
        h.ShowGridLines = false;
        h.Cell(1, 1).Value = titulo;
        h.Cell(1, 1).Style.Font.Bold = true;
        h.Cell(1, 1).Style.Font.FontSize = 12;
        h.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml(EstiloComercial.Azul);
        var fila = 2;
        foreach (var linea in encabezado)
        {
            h.Cell(fila++, 1).Value = linea;
        }

        fila++;
        var inicio = fila;
        for (var c = 0; c < columnas.Count; c++)
        {
            var celda = h.Cell(fila, c + 1);
            celda.Value = columnas[c];
            celda.Style.Font.Bold = true;
            celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            celda.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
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

        var fin = Math.Max(fila, inicio);
        var rango = h.Range(inicio, 1, fin, columnas.Count);
        rango.SetAutoFilter();
        for (var c = 2; c <= columnas.Count; c++)
        {
            h.Range(inicio, c, fin, c).Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        }

        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        h.Columns(1, columnas.Count).AdjustToContents(inicio, fin);
        foreach (var columna in h.Columns(1, columnas.Count))
        {
            // AdjustToContents mide con la letra por defecto; el botón del filtro necesita un poco más.
            columna.Width = Math.Min(60, columna.Width + 3);
        }

        h.SheetView.FreezeRows(inicio);
        h.PageSetup.PaperSize = XLPaperSize.A4Paper;
        h.PageSetup.FitToPages(1, 0);
        h.PageSetup.Footer.Right.AddText($"&\"{EstiloComercial.Fuente},Normal\"&P / &N");
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }
}
