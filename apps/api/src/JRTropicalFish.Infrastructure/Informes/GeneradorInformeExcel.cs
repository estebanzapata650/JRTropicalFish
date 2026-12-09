using System.Globalization;
using ClosedXML.Excel;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>
/// Dibuja un <see cref="InformeModelo"/> en Excel con el aspecto del libro «PM-COM-VTA. Formatos Comerciales» (ver
/// <see cref="EstiloComercial"/>): Arial Nova 10, logo a la izquierda, la empresa en azul al centro con el área debajo, el
/// código y la fecha a la derecha; el recuadro del cliente con marco grueso; tablas con encabezado en negrita sin relleno,
/// líneas finas entre columnas y marco grueso, y los dólares en formato contable («$   0,14»). Las cifras que el modelo
/// trae como texto ("1,250.50") se escriben como números con el mismo número de decimales.
/// </summary>
public sealed class GeneradorInformeExcel : IGeneradorInformeExcel
{
    private const int PrimeraColumna = 2;
    private static readonly XLColor GrisSuave = XLColor.FromHtml("#595959");
    private static readonly XLColor Azul = XLColor.FromHtml(EstiloComercial.Azul);

    public byte[] Generar(InformeModelo informe)
    {
        using var libro = new XLWorkbook();
        libro.Style.Font.FontName = EstiloComercial.Fuente;
        libro.Style.Font.FontSize = 10;
        var hoja = libro.Worksheets.Add(NombreHoja(informe.Titulo));
        hoja.Style.Font.FontName = EstiloComercial.Fuente;
        hoja.Style.Font.FontSize = 10;
        var tablas = informe.Secciones.OfType<SeccionTabla>().ToList();
        var columnas = Math.Max(4, tablas.Count == 0 ? 0 : tablas.Max(t => t.Encabezados.Count));
        var ultima = PrimeraColumna + columnas - 1;
        var largos = new double[ultima + 1];
        var espanol = EstiloComercial.EnEspanol(informe);

        var fila = Encabezado(hoja, informe, ultima, largos);
        foreach (var seccion in informe.Secciones)
        {
            fila += 2; // una fila en blanco entre secciones
            if (!string.IsNullOrWhiteSpace(seccion.Titulo))
            {
                var t = hoja.Cell(fila, PrimeraColumna);
                t.Value = seccion.Titulo.ToUpper(CultureInfo.CurrentCulture);
                t.Style.Font.Bold = true;
                fila++;
            }

            fila = seccion switch
            {
                SeccionTabla tabla => Tabla(hoja, tabla, fila, largos, espanol),
                SeccionBloques bloques => Bloques(hoja, bloques, fila, columnas, ultima, largos),
                SeccionCampos campos => Campos(hoja, campos.Campos, fila, PrimeraColumna, ultima, largos),
                SeccionTexto texto => Texto(hoja, texto, fila, ultima, columnas),
                SeccionDespedida despedida => Despedida(hoja, despedida, fila),
                SeccionFirmas firmas => Firmas(hoja, firmas, fila, columnas, ultima),
                _ => fila,
            };
        }

        hoja.Column(1).Width = 2;
        for (var c = PrimeraColumna; c <= ultima; c++)
        {
            hoja.Column(c).Width = Math.Clamp(largos[c] * 1.1 + 2, 9, 50);
        }

        // Pie de página del libro: el texto del documento a la izquierda y «Page 1 of 2» a la derecha.
        var (fecha, hora) = EstiloComercial.FechaHora(informe);
        var pie = informe.Pie ?? $"Generado por {informe.GeneradoPor} · {fecha} {hora}";
        // &"Fuente,Normal" pone el pie en Arial Nova, como el libro (sin eso Excel usa Calibri).
        var fuentePie = $"&\"{EstiloComercial.Fuente},Normal\"";
        hoja.PageSetup.Footer.Left.AddText(fuentePie + pie.Replace("&", "&&", StringComparison.Ordinal));
        hoja.PageSetup.Footer.Right.AddText(fuentePie + string.Format(CultureInfo.InvariantCulture, EstiloComercial.Paginacion(informe), "&P", "&N"));

        hoja.PageSetup.PageOrientation = informe.Horizontal ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        hoja.PageSetup.PaperSize = XLPaperSize.A4Paper;
        hoja.PageSetup.FitToPages(1, 0);
        hoja.PageSetup.CenterHorizontally = true;
        hoja.PageSetup.Margins.Left = hoja.PageSetup.Margins.Right = 0.4;
        hoja.ShowGridLines = false;
        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    /// <summary>
    /// Logo | empresa en azul y el área (o el título del informe interno) | código, fecha y hora. En los documentos
    /// comerciales el título va debajo, centrado. Devuelve la última fila usada.
    /// </summary>
    private static int Encabezado(IXLWorksheet hoja, InformeModelo informe, int ultima, double[] largos)
    {
        if (informe.Logo is { Length: > 0 } logo)
        {
            hoja.AddPicture(new MemoryStream(logo)).MoveTo(hoja.Cell(1, PrimeraColumna), 2, 2).WithSize(64, 64);
        }

        var centroDesde = PrimeraColumna + 1;
        var centroHasta = ultima - 1;
        var lineas = new List<(string Texto, bool Negrita, double Tamano, XLColor? Color)>
        {
            (informe.EmpresaNombre.ToUpperInvariant(), true, 12, Azul),
        };
        lineas.AddRange(EstiloComercial.LineasMembrete(informe).Select(l => (l, false, 11d, (XLColor?)null)));
        var comercial = EstiloComercial.EsComercial(informe);
        if (!comercial)
        {
            lineas.Add((informe.Titulo, true, 11, null));
            if (!string.IsNullOrWhiteSpace(informe.Subtitulo))
            {
                lineas.Add((informe.Subtitulo, false, 10, null));
            }
        }

        for (var i = 0; i < lineas.Count; i++)
        {
            var r = hoja.Range(1 + i, centroDesde, 1 + i, centroHasta).Merge();
            r.Value = lineas[i].Texto;
            r.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            r.Style.Font.Bold = lineas[i].Negrita;
            r.Style.Font.FontSize = lineas[i].Tamano;
            if (lineas[i].Color is { } color)
            {
                r.Style.Font.FontColor = color;
            }
        }

        var (fecha, hora) = EstiloComercial.FechaHora(informe);
        var derecha = new[] { informe.CodigoFormato, fecha, hora }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        for (var i = 0; i < derecha.Count; i++)
        {
            var c = hoja.Cell(1 + i, ultima);
            c.Value = derecha[i];
            c.Style.NumberFormat.Format = "@";
            c.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            Medir(largos, ultima, derecha[i]!.Length);
        }

        // El logo ocupa unas cuatro filas de 15 pt.
        var fila = Math.Max(Math.Max(lineas.Count, derecha.Count), informe.Logo is { Length: > 0 } ? 4 : 0);
        if (comercial)
        {
            fila += 2;
            var titulo = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
            titulo.Value = informe.Titulo;
            titulo.Style.Font.Bold = true;
            titulo.Style.Font.FontSize = 12;
            titulo.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            if (!string.IsNullOrWhiteSpace(informe.Subtitulo))
            {
                fila++;
                var sub = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
                sub.Value = informe.Subtitulo;
                sub.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }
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

        var moneda = tabla.ColumnasMoneda ?? [];
        var inicio = fila;
        for (var c = 0; c < n; c++)
        {
            var celda = hoja.Cell(fila, PrimeraColumna + c);
            celda.Value = tabla.Encabezados[c];
            celda.Style.Font.Bold = true;
            celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            celda.Style.Alignment.WrapText = true;
            celda.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            Medir(largos, PrimeraColumna + c, Math.Min(tabla.Encabezados[c].Length, 14));
        }

        // El nombre científico va en cursiva, como en el libro.
        var cursiva = tabla.Encabezados
            .Select(e => e.Contains("CIENT", StringComparison.OrdinalIgnoreCase) || e.Contains("SCIENTIFIC", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        void Escribir(IReadOnlyList<string> datos, bool negrita, bool lineaArriba)
        {
            fila++;
            for (var c = 0; c < n; c++)
            {
                var celda = hoja.Cell(fila, PrimeraColumna + c);
                var valor = Valor(celda, c < datos.Count ? datos[c] : "", espanol, moneda.Contains(c));
                // Celdas de varias líneas (el planificador): se ajusta el texto y se mide la línea más larga.
                var lineas = valor.Split('\n');
                if (lineas.Length > 1)
                {
                    celda.Style.Alignment.WrapText = true;
                    celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                }

                Medir(largos, PrimeraColumna + c, lineas.Max(l => l.Length) + (moneda.Contains(c) ? 3 : 0));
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
                if (lineaArriba)
                {
                    celda.Style.Border.TopBorder = XLBorderStyleValues.Thin;
                }
            }
        }

        foreach (var datos in tabla.Filas)
        {
            Escribir(datos, false, false);
        }

        var primera = true;
        foreach (var datos in tabla.Totales ?? [])
        {
            Escribir(datos, true, primera && tabla.Filas.Count > 0);
            primera = false;
        }

        // Líneas finas entre columnas y marco grueso, como las tablas del libro.
        for (var c = 1; c < n; c++)
        {
            hoja.Range(inicio, PrimeraColumna + c, fila, PrimeraColumna + c).Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        }

        hoja.Range(inicio, PrimeraColumna, fila, PrimeraColumna + n - 1).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        return fila;
    }

    /// <summary>El recuadro del cliente: un marco grueso con el cliente a la izquierda y el documento a la derecha.</summary>
    private static int Bloques(IXLWorksheet hoja, SeccionBloques seccion, int fila, int columnas, int ultima, double[] largos)
    {
        var k = Math.Max(1, seccion.Bloques.Count);
        // El cliente (primer bloque) lleva más columnas que el número y la fecha.
        var anchoPrimero = k == 1 ? columnas : Math.Max(2, columnas - (k - 1) * Math.Max(2, columnas / (k + 1)));
        var anchoResto = k == 1 ? 0 : Math.Max(2, (columnas - anchoPrimero) / (k - 1));
        var conTitulo = seccion.Bloques.Any(b => !string.IsNullOrWhiteSpace(b.Titulo));
        var fin = fila;
        for (var i = 0; i < seccion.Bloques.Count; i++)
        {
            var b = seccion.Bloques[i];
            var desde = i == 0 ? PrimeraColumna : PrimeraColumna + anchoPrimero + (i - 1) * anchoResto;
            var hasta = i == seccion.Bloques.Count - 1 ? ultima : Math.Min(ultima, desde + (i == 0 ? anchoPrimero : anchoResto) - 1);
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

        hoja.Range(fila, PrimeraColumna, fin, ultima).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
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
                valor.Style.NumberFormat.Format = "@";
                valor.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                if (hasta == desde + 1)
                {
                    // Una sola columna para el valor (el bloque angosto del documento): que quepa dentro del marco.
                    Medir(largos, hasta, (campo.Valor ?? "").Length);
                }
            }
        }

        return Math.Max(f, fila);
    }

    private static int Texto(IXLWorksheet hoja, SeccionTexto texto, int fila, int ultima, int columnas)
    {
        var r = hoja.Range(fila, PrimeraColumna, fila, ultima).Merge();
        r.Value = texto.Contenido;
        r.Style.Alignment.WrapText = true;
        r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        if (texto.Destacado)
        {
            // Los datos bancarios: en negrita y dentro de un recuadro, como en el balance del libro.
            r.Style.Font.Bold = true;
            r.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        var lineas = texto.Contenido.Split('\n').Sum(l => Math.Max(1, (int)Math.Ceiling(l.Length / (columnas * 14.0))));
        hoja.Row(fila).Height = 14 * lineas;
        return fila;
    }

    /// <summary>«Sincerely,», el nombre en negrita y debajo el cargo, la dirección y los contactos (una línea cada uno).</summary>
    private static int Despedida(IXLWorksheet hoja, SeccionDespedida despedida, int fila)
    {
        hoja.Cell(fila, PrimeraColumna).Value = despedida.Saludo;
        fila++;
        var nombre = hoja.Cell(fila, PrimeraColumna);
        nombre.Value = despedida.Nombre;
        nombre.Style.Font.Bold = true;
        foreach (var linea in despedida.Lineas)
        {
            fila++;
            hoja.Cell(fila, PrimeraColumna).Value = linea;
        }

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

    /// <summary>
    /// Escribe la celda: cifra como número (con sus decimales; en dólares, en el formato contable del libro), lo demás como
    /// texto. Devuelve el texto para medir.
    /// </summary>
    private static string Valor(IXLCell celda, string texto, bool espanol, bool dolares)
    {
        if (EstiloComercial.LeerCifra(texto, espanol) is { } cifra)
        {
            celda.Value = cifra.Numero;
            var parte = cifra.Decimales == 0 ? "#,##0" : "#,##0." + new string('0', cifra.Decimales);
            celda.Style.NumberFormat.Format = dolares
                ? $"_-$ * {parte}_-;-$ * {parte}_-;_-$ * \"-\"??_-;_-@_-"
                : parte;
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
