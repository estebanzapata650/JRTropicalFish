using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>
/// Dibuja un <see cref="InformeModelo"/> en Excel con el formato de la proforma (<see cref="GeneradorInformeAunapExcel.GenerarProforma"/>):
/// columna A angosta, logo y razón social arriba, título a la derecha, bloques del cliente y del documento lado a lado, y
/// tablas con encabezado azul claro, bordes finos y totales en negrita. Las cifras que el modelo trae como texto
/// ("1,250.50") se escriben como números con el mismo número de decimales.
/// </summary>
public sealed partial class GeneradorInformeExcel : IGeneradorInformeExcel
{
    private const int PrimeraColumna = 2;
    private static readonly XLColor AzulEncabezado = XLColor.FromHtml("#DDEBF7");
    private static readonly XLColor GrisSuave = XLColor.FromHtml("#595959");
    private static readonly CultureInfo Ingles = CultureInfo.GetCultureInfo("en-US");

    [GeneratedRegex(@"^-?(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.(\d+))?$")]
    private static partial Regex Cifra();

    public byte[] Generar(InformeModelo informe)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.Worksheets.Add(NombreHoja(informe.Titulo));
        var tablas = informe.Secciones.OfType<SeccionTabla>().ToList();
        var columnas = Math.Max(4, tablas.Count == 0 ? 0 : tablas.Max(t => t.Encabezados.Count));
        var ultima = PrimeraColumna + columnas - 1;
        var largos = new double[ultima + 1];
        var espanol = informe.Cultura?.StartsWith("es", StringComparison.OrdinalIgnoreCase) == true;

        var fila = Encabezado(hoja, informe, ultima);
        foreach (var seccion in informe.Secciones)
        {
            fila += 2; // una fila en blanco entre secciones
            if (!string.IsNullOrWhiteSpace(seccion.Titulo))
            {
                var t = hoja.Cell(fila, PrimeraColumna);
                t.Value = seccion.Titulo;
                t.Style.Font.Bold = true;
                t.Style.Font.FontSize = 11;
                fila++;
            }

            fila = seccion switch
            {
                SeccionTabla tabla => Tabla(hoja, tabla, fila, largos, espanol),
                SeccionBloques bloques => Bloques(hoja, bloques, fila, columnas, ultima, largos),
                SeccionCampos campos => Campos(hoja, campos.Campos, fila, PrimeraColumna, ultima, largos),
                SeccionTexto texto => Texto(hoja, texto.Contenido, fila, ultima, columnas),
                SeccionFirmas firmas => Firmas(hoja, firmas, fila, columnas, ultima),
                _ => fila,
            };
        }

        if (!string.IsNullOrWhiteSpace(informe.Pie))
        {
            fila += 2;
            var pie = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
            pie.Value = informe.Pie;
            pie.Style.Font.Italic = true;
            pie.Style.Font.FontSize = 9;
            pie.Style.Font.FontColor = GrisSuave;
        }

        hoja.Column(1).Width = 2;
        for (var c = PrimeraColumna; c <= ultima; c++)
        {
            hoja.Column(c).Width = Math.Clamp(largos[c] * 1.1 + 2, 9, 50);
        }

        hoja.PageSetup.PageOrientation = informe.Horizontal ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        hoja.PageSetup.FitToPages(1, 0);
        hoja.PageSetup.Margins.Left = hoja.PageSetup.Margins.Right = 0.4;
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    /// <summary>Logo y razón social (con sus datos debajo) y el título del documento a la derecha. Devuelve la última fila usada.</summary>
    private static int Encabezado(IXLWorksheet hoja, InformeModelo informe, int ultima)
    {
        var columnaEmpresa = PrimeraColumna;
        if (informe.Logo is { Length: > 0 } logo)
        {
            hoja.Row(1).Height = 52;
            hoja.AddPicture(new MemoryStream(logo)).MoveTo(hoja.Cell(1, PrimeraColumna), 4, 2).WithSize(64, 64);
            columnaEmpresa++;
        }

        var nombre = hoja.Range(1, columnaEmpresa, 1, ultima).Merge();
        nombre.Value = informe.EmpresaNombre;
        nombre.Style.Font.Bold = true;
        nombre.Style.Font.FontSize = 14;
        nombre.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        var fila = 1;
        foreach (var dato in informe.EmpresaDatos ?? [])
        {
            fila++;
            var r = hoja.Range(fila, columnaEmpresa, fila, ultima).Merge();
            r.Value = dato;
            r.Style.Font.FontSize = 9;
            r.Style.Font.FontColor = GrisSuave;
        }

        fila = Math.Max(fila, informe.Logo is { Length: > 0 } ? 2 : 1) + 1;
        var titulo = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
        titulo.Value = informe.Titulo.ToUpper(CultureInfo.InvariantCulture);
        titulo.Style.Font.Bold = true;
        titulo.Style.Font.FontSize = 14;
        titulo.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        if (!string.IsNullOrWhiteSpace(informe.Subtitulo))
        {
            fila++;
            var sub = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
            sub.Value = informe.Subtitulo;
            sub.Style.Font.FontColor = GrisSuave;
            sub.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        return fila;
    }

    private static int Tabla(IXLWorksheet hoja, SeccionTabla tabla, int fila, double[] largos, bool espanol)
    {
        var n = tabla.Encabezados.Count;
        if (n == 0)
        {
            return fila;
        }

        var inicio = fila;
        for (var c = 0; c < n; c++)
        {
            var celda = hoja.Cell(fila, PrimeraColumna + c);
            celda.Value = tabla.Encabezados[c];
            celda.Style.Font.Bold = true;
            celda.Style.Fill.BackgroundColor = AzulEncabezado;
            celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            celda.Style.Alignment.WrapText = true;
            Medir(largos, PrimeraColumna + c, Math.Min(tabla.Encabezados[c].Length, 14));
        }

        // El nombre científico va en cursiva, como en la proforma.
        var cursiva = tabla.Encabezados
            .Select(e => e.Contains("CIENT", StringComparison.OrdinalIgnoreCase) || e.Contains("SCIENTIFIC", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        void Escribir(IReadOnlyList<string> datos, bool negrita)
        {
            fila++;
            for (var c = 0; c < Math.Min(n, datos.Count); c++)
            {
                var celda = hoja.Cell(fila, PrimeraColumna + c);
                var valor = Valor(celda, datos[c], espanol);
                Medir(largos, PrimeraColumna + c, valor.Length);
                var alineacion = tabla.Alineaciones is { } a && c < a.Count ? a[c] : (Alineacion?)null;
                celda.Style.Alignment.Horizontal = alineacion switch
                {
                    Alineacion.Derecha => XLAlignmentHorizontalValues.Right,
                    Alineacion.Centro => XLAlignmentHorizontalValues.Center,
                    Alineacion.Izquierda => XLAlignmentHorizontalValues.Left,
                    _ => celda.DataType == XLDataType.Number ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left,
                };
                celda.Style.Font.Bold = negrita;
                celda.Style.Font.Italic = !negrita && cursiva[c];
            }
        }

        foreach (var datos in tabla.Filas)
        {
            Escribir(datos, false);
        }

        foreach (var datos in tabla.Totales ?? [])
        {
            Escribir(datos, true);
        }

        var rango = hoja.Range(inicio, PrimeraColumna, fila, PrimeraColumna + n - 1);
        rango.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        return fila;
    }

    /// <summary>Bloques lado a lado (cliente a la izquierda, documento a la derecha): etiqueta en negrita y el valor a su lado.</summary>
    private static int Bloques(IXLWorksheet hoja, SeccionBloques seccion, int fila, int columnas, int ultima, double[] largos)
    {
        var k = Math.Max(1, seccion.Bloques.Count);
        var ancho = Math.Max(2, columnas / k);
        var conTitulo = seccion.Bloques.Any(b => !string.IsNullOrWhiteSpace(b.Titulo));
        var fin = fila;
        for (var i = 0; i < seccion.Bloques.Count; i++)
        {
            var b = seccion.Bloques[i];
            var desde = PrimeraColumna + i * ancho;
            var hasta = i == seccion.Bloques.Count - 1 ? ultima : Math.Min(ultima, desde + ancho - 1);
            var f = fila;
            if (conTitulo)
            {
                var t = hoja.Cell(f, desde);
                t.Value = b.Titulo ?? "";
                t.Style.Font.Bold = true;
                t.Style.Font.FontSize = 9;
                t.Style.Font.FontColor = GrisSuave;
                f++;
            }

            fin = Math.Max(fin, Campos(hoja, b.Campos, f, desde, hasta, largos));
        }

        return fin;
    }

    private static int Campos(IXLWorksheet hoja, IReadOnlyList<CampoInforme> campos, int fila, int desde, int hasta, double[] largos)
    {
        var f = fila - 1;
        foreach (var campo in campos)
        {
            f++;
            var etiqueta = hoja.Cell(f, desde);
            etiqueta.Value = campo.Etiqueta;
            etiqueta.Style.Font.Bold = true;
            Medir(largos, desde, campo.Etiqueta.Length);
            if (hasta > desde)
            {
                var valor = hoja.Range(f, desde + 1, f, hasta).Merge();
                valor.Value = campo.Valor ?? "";
                valor.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            }
        }

        return Math.Max(f, fila);
    }

    private static int Texto(IXLWorksheet hoja, string contenido, int fila, int ultima, int columnas)
    {
        var r = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
        r.Value = contenido;
        r.Style.Alignment.WrapText = true;
        r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        var lineas = contenido.Split('\n').Sum(l => Math.Max(1, (int)Math.Ceiling(l.Length / (columnas * 14.0))));
        hoja.Row(fila).Height = 15 * lineas;
        return fila;
    }

    private static int Firmas(IXLWorksheet hoja, SeccionFirmas seccion, int fila, int columnas, int ultima)
    {
        var k = Math.Max(1, seccion.Casillas.Count);
        var ancho = Math.Max(1, columnas / k);
        fila++;
        for (var i = 0; i < seccion.Casillas.Count; i++)
        {
            var c = seccion.Casillas[i];
            var desde = PrimeraColumna + i * ancho;
            var hasta = i == seccion.Casillas.Count - 1 ? ultima : Math.Min(ultima, desde + ancho - 1);
            var linea = hoja.Range(fila, desde, fila, hasta).Merge();
            linea.Value = c.Firmado ?? "";
            linea.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            var rotulo = hoja.Range(fila + 1, desde, fila + 1, hasta).Merge();
            rotulo.Value = c.Nombre is null ? c.Rotulo : $"{c.Nombre} · {c.Rotulo}";
            rotulo.Style.Font.FontSize = 9;
        }

        return fila + 1;
    }

    /// <summary>Escribe la celda: cifra como número (con sus decimales), lo demás como texto. Devuelve el texto para medir.</summary>
    private static string Valor(IXLCell celda, string? texto, bool espanol)
    {
        texto ??= "";
        // En español (2.000,50) se intercambian los separadores para leerlo como en inglés (2,000.50).
        var ingles = espanol ? new string(texto.Select(ch => ch switch { '.' => ',', ',' => '.', _ => ch }).ToArray()) : texto;
        var m = Cifra().Match(ingles);
        var digitos = texto.Count(char.IsDigit);
        var ceroInicial = ingles.TrimStart('-') is { Length: > 1 } s && s[0] == '0' && s[1] != '.';
        if (m.Success && digitos <= 12 && !ceroInicial
            && decimal.TryParse(ingles, NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, Ingles, out var numero))
        {
            celda.Value = numero;
            var decimales = m.Groups[1].Success ? m.Groups[1].Value.Length : 0;
            celda.Style.NumberFormat.Format = decimales == 0 ? "#,##0" : "#,##0." + new string('0', decimales);
            return texto;
        }

        celda.Value = texto;
        celda.Style.NumberFormat.Format = "@";
        return texto;
    }

    private static void Medir(double[] largos, int columna, double largo)
    {
        if (columna < largos.Length)
        {
            largos[columna] = Math.Max(largos[columna], largo);
        }
    }

    private static string NombreHoja(string titulo)
    {
        var limpio = new string(titulo.Where(ch => ch is not ('[' or ']' or ':' or '*' or '?' or '/' or '\\')).ToArray()).Trim();
        return limpio.Length == 0 ? "Documento" : limpio.Length > 31 ? limpio[..31] : limpio;
    }
}
