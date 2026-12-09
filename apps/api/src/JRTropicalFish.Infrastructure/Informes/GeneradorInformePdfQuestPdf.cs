using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>
/// Dibuja un <see cref="InformeModelo"/> con QuestPDF. **Es el único archivo del repositorio que
/// conoce esa librería**: para exportar una pantalla nueva se escribe su constructor de modelo, no se
/// vuelve a tocar esto.
///
/// El aspecto copia el libro «PM-COM-VTA. Formatos Comerciales» (ver <see cref="EstiloComercial"/>): Arial Nova 10 en
/// negro, el logo a la izquierda, la empresa en azul al centro con el área debajo, el código del formato y la fecha a la
/// derecha; tablas con encabezado en negrita sin relleno, líneas negras finas entre columnas y borde exterior grueso, y
/// los dólares con el signo a la izquierda. Un documento impreso no tiene modo oscuro: no se usan los tokens del tema.
/// </summary>
public class GeneradorInformePdfQuestPdf : IGeneradorInformePdf
{
    private const string Tinta = "#000000";
    private const string TintaSuave = "#595959";
    private const float BordeFino = 0.6f;
    private const float BordeGrueso = 1.4f;

    public byte[] Generar(InformeModelo informe) =>
        Document.Create(contenedor =>
        {
            contenedor.Page(pagina =>
            {
                pagina.Size(informe.Horizontal ? PageSizes.A4.Landscape() : PageSizes.A4);
                pagina.Margin(1.5f, Unit.Centimetre);
                pagina.DefaultTextStyle(x => x.FontFamily(EstiloComercial.FuentesRespaldo).FontSize(10).FontColor(Tinta));

                pagina.Header().Element(e => Cabecera(e, informe));
                pagina.Content().PaddingVertical(10).Element(e => Cuerpo(e, informe));
                pagina.Footer().Element(e => Pie(e, informe));
            });
        }).GeneratePdf();

    /// <summary>Logo | empresa en azul y el área (o el título del informe interno) | código, fecha y hora.</summary>
    private static void Cabecera(IContainer contenedor, InformeModelo informe) =>
        contenedor.PaddingBottom(6).Row(fila =>
        {
            var (fecha, hora) = EstiloComercial.FechaHora(informe);
            var lateral = informe.Logo is { Length: > 0 } ? 90f : 110f;

            fila.ConstantItem(lateral).AlignLeft().AlignMiddle().Element(e =>
            {
                if (informe.Logo is { Length: > 0 } logo)
                {
                    e.Height(64).Width(64).Image(logo).FitArea();
                }
            });

            fila.RelativeItem().AlignCenter().Column(columna =>
            {
                columna.Item().AlignCenter().Text(informe.EmpresaNombre.ToUpperInvariant()).FontSize(12).Bold().FontColor(EstiloComercial.Azul);
                foreach (var linea in EstiloComercial.LineasMembrete(informe))
                {
                    columna.Item().AlignCenter().Text(linea).FontSize(11);
                }

                if (!EstiloComercial.EsComercial(informe))
                {
                    columna.Item().PaddingTop(2).AlignCenter().Text(informe.Titulo).FontSize(11).Bold();
                    if (!string.IsNullOrWhiteSpace(informe.Subtitulo))
                    {
                        columna.Item().AlignCenter().Text(informe.Subtitulo).FontSize(10);
                    }
                }
                else if (informe.EmpresaDatos is { Count: > 0 } datos)
                {
                    // NIT y dirección en una línea discreta: las facturas los necesitan; el libro los lleva en la firma.
                    var resumen = string.Join(" · ", datos.Take(3));
                    columna.Item().PaddingTop(2).AlignCenter().Text(resumen).FontSize(8).FontColor(TintaSuave);
                }
            });

            fila.ConstantItem(lateral).AlignRight().Column(columna =>
            {
                if (!string.IsNullOrWhiteSpace(informe.CodigoFormato))
                {
                    columna.Item().AlignRight().Text(informe.CodigoFormato);
                }

                columna.Item().AlignRight().Text(fecha);
                columna.Item().AlignRight().Text(hora);
            });
        });

    private static void Cuerpo(IContainer contenedor, InformeModelo informe) =>
        contenedor.Column(columna =>
        {
            columna.Spacing(12);
            var espanol = EstiloComercial.EnEspanol(informe);

            // En los documentos comerciales el título va arriba del cuerpo (el membrete lleva el área).
            if (EstiloComercial.EsComercial(informe))
            {
                columna.Item().AlignCenter().Column(t =>
                {
                    t.Item().AlignCenter().Text(informe.Titulo).FontSize(12).Bold();
                    if (!string.IsNullOrWhiteSpace(informe.Subtitulo))
                    {
                        t.Item().AlignCenter().Text(informe.Subtitulo);
                    }
                });
            }

            foreach (var seccion in informe.Secciones)
            {
                columna.Item().Column(bloque =>
                {
                    if (!string.IsNullOrWhiteSpace(seccion.Titulo))
                    {
                        bloque.Item().PaddingBottom(3).Text(seccion.Titulo.ToUpper(System.Globalization.CultureInfo.CurrentCulture)).Bold();
                    }

                    switch (seccion)
                    {
                        case SeccionCampos campos:
                            bloque.Item().Element(e => DibujarCampos(e, campos));
                            break;
                        case SeccionBloques bloques:
                            bloque.Item().Element(e => DibujarBloques(e, bloques));
                            break;
                        case SeccionTabla tabla:
                            bloque.Item().Element(e => DibujarTabla(e, tabla, espanol));
                            break;
                        case SeccionTexto { Destacado: true } texto:
                            bloque.Item().Border(BordeFino).BorderColor(Tinta).PaddingHorizontal(4).PaddingVertical(3)
                                .Text(texto.Contenido).Bold();
                            break;
                        case SeccionTexto texto:
                            bloque.Item().Text(texto.Contenido);
                            break;
                        case SeccionDespedida despedida:
                            bloque.Item().Element(e => DibujarDespedida(e, despedida));
                            break;
                        case SeccionFirmas firmas:
                            bloque.Item().Element(e => DibujarFirmas(e, firmas));
                            break;
                    }
                });
            }
        });

    /// <summary>Pares etiqueta/valor en dos columnas, con la etiqueta en negrita como en el libro.</summary>
    private static void DibujarCampos(IContainer contenedor, SeccionCampos seccion) =>
        contenedor.Column(columna =>
        {
            columna.Spacing(2);

            foreach (var par in seccion.Campos.Chunk(2))
            {
                columna.Item().Row(fila =>
                {
                    foreach (var campo in par)
                    {
                        fila.RelativeItem().Row(celda =>
                        {
                            celda.ConstantItem(130).Text(campo.Etiqueta).Bold();
                            celda.RelativeItem().Text(string.IsNullOrWhiteSpace(campo.Valor) ? "—" : campo.Valor);
                        });
                    }

                    // Rellena la columna que falta cuando el número de campos es impar.
                    if (par.Length == 1)
                    {
                        fila.RelativeItem();
                    }
                });
            }
        });

    /// <summary>
    /// El recuadro del cliente del libro: un solo marco grueso con el cliente a la izquierda y el número, la fecha, la
    /// aerolínea y la guía a la derecha; etiquetas en negrita.
    /// </summary>
    private static void DibujarBloques(IContainer contenedor, SeccionBloques seccion) =>
        contenedor.Border(BordeGrueso).BorderColor(Tinta).PaddingHorizontal(5).PaddingVertical(4).Row(fila =>
        {
            fila.Spacing(16);
            for (var i = 0; i < seccion.Bloques.Count; i++)
            {
                var b = seccion.Bloques[i];
                // El primer bloque (cliente) es el ancho; los demás (número, fecha…) son angostos, como en el libro.
                var item = i == 0 && seccion.Bloques.Count > 1 ? fila.RelativeItem(3) : fila.RelativeItem(2);
                item.Column(columna =>
                {
                    columna.Spacing(1);
                    if (!string.IsNullOrWhiteSpace(b.Titulo))
                    {
                        columna.Item().PaddingBottom(1).Text(b.Titulo).FontSize(8).Bold().FontColor(TintaSuave);
                    }

                    foreach (var campo in b.Campos)
                    {
                        columna.Item().Row(celda =>
                        {
                            celda.ConstantItem(i == 0 ? 62 : 82).Text(campo.Etiqueta).Bold();
                            celda.RelativeItem().Text(string.IsNullOrWhiteSpace(campo.Valor) ? "—" : campo.Valor);
                        });
                    }
                });
            }
        });

    private static void DibujarTabla(IContainer contenedor, SeccionTabla seccion, bool espanol)
    {
        if (seccion.Filas.Count == 0 && seccion.Totales is not { Count: > 0 })
        {
            contenedor.Text("Sin registros.").FontColor(TintaSuave).Italic();
            return;
        }

        var tamano = seccion.Compacta ? 9f : 10f;
        var n = seccion.Encabezados.Count;
        var moneda = seccion.ColumnasMoneda ?? [];

        // Encabezado en cursiva para el nombre científico, como en el libro.
        var cursiva = seccion.Encabezados
            .Select(e => e.Contains("CIENT", StringComparison.OrdinalIgnoreCase) || e.Contains("SCIENTIFIC", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        // Líneas verticales entre columnas; el marco exterior grueso lo pone el contenedor.
        IContainer Celda(IContainer celda, int i) =>
            celda.BorderLeft(i == 0 ? 0 : BordeFino).BorderColor(Tinta).PaddingHorizontal(4).PaddingVertical(seccion.Compacta ? 1.5f : 2.5f);

        contenedor.Border(BordeGrueso).BorderColor(Tinta).DefaultTextStyle(x => x.FontSize(tamano)).Table(tabla =>
        {
            tabla.ColumnsDefinition(columnas =>
            {
                for (var i = 0; i < n; i++)
                {
                    columnas.RelativeColumn(seccion.PesosColumna is { } pesos && i < pesos.Count ? pesos[i] : 1);
                }
            });

            tabla.Header(encabezado =>
            {
                for (var i = 0; i < n; i++)
                {
                    Celda(encabezado.Cell().BorderBottom(BordeFino).BorderColor(Tinta), i)
                        .AlignCenter().AlignMiddle().Text(seccion.Encabezados[i]).Bold();
                }
            });

            void Escribir(IReadOnlyList<string> datos, bool negrita, bool lineaArriba)
            {
                for (var i = 0; i < n; i++)
                {
                    var texto = i < datos.Count ? datos[i] : "";
                    var celda = Celda(tabla.Cell().BorderTop(lineaArriba ? BordeFino : 0).BorderColor(Tinta), i);
                    if (moneda.Contains(i) && EstiloComercial.LeerCifra(texto, espanol) is { } cifra)
                    {
                        Dinero(celda, texto, cifra.Numero, negrita);
                        continue;
                    }

                    var t = Alinear(celda, seccion, i).Text(texto);
                    if (negrita)
                    {
                        t.Bold();
                    }
                    else if (cursiva[i])
                    {
                        t.Italic();
                    }
                }
            }

            foreach (var fila in seccion.Filas)
            {
                Escribir(fila, false, false);
            }

            var primera = true;
            foreach (var fila in seccion.Totales ?? [])
            {
                Escribir(fila, true, primera && seccion.Filas.Count > 0);
                primera = false;
            }
        });
    }

    /// <summary>Formato contable del libro: «$» a la izquierda, la cifra a la derecha, «-$» si es negativa y «$ -» si es cero.</summary>
    private static void Dinero(IContainer celda, string texto, decimal numero, bool negrita)
    {
        celda.Row(fila =>
        {
            var signo = fila.AutoItem().Text(numero < 0 ? "-$" : "$");
            var valor = fila.RelativeItem().AlignRight().Text(numero == 0 ? "-" : texto.TrimStart('-'));
            if (negrita)
            {
                signo.Bold();
                valor.Bold();
            }
        });
    }

    private static IContainer Alinear(IContainer celda, SeccionTabla seccion, int columna) =>
        (seccion.Alineaciones is { } a && columna < a.Count ? a[columna] : Alineacion.Izquierda) switch
        {
            Alineacion.Derecha => celda.AlignRight(),
            Alineacion.Centro => celda.AlignCenter(),
            _ => celda.AlignLeft(),
        };

    /// <summary>«Sincerely,», el nombre en negrita y debajo el cargo, la dirección y los contactos.</summary>
    private static void DibujarDespedida(IContainer contenedor, SeccionDespedida despedida) =>
        contenedor.PaddingTop(6).Column(columna =>
        {
            columna.Spacing(1);
            columna.Item().Text(despedida.Saludo);
            columna.Item().Text(despedida.Nombre).Bold();
            foreach (var linea in despedida.Lineas)
            {
                columna.Item().Text(linea);
            }
        });

    /// <summary>
    /// Casillas de firma, repartidas a lo ancho. La línea se dibuja con un borde superior sobre un
    /// espacio vacío: es lo que deja sitio para firmar a mano cuando el documento se imprime.
    /// </summary>
    private static void DibujarFirmas(IContainer contenedor, SeccionFirmas seccion) =>
        contenedor.PaddingTop(28).Row(fila =>
        {
            fila.Spacing(24);

            foreach (var casilla in seccion.Casillas)
            {
                fila.RelativeItem().Column(columna =>
                {
                    // Si ya se firmó electrónicamente, la constancia va donde iría la rúbrica.
                    if (!string.IsNullOrWhiteSpace(casilla.Firmado))
                    {
                        columna.Item().PaddingBottom(2).Text(casilla.Firmado)
                            .FontSize(8).FontColor(TintaSuave).Italic();
                    }

                    columna.Item().BorderTop(1).BorderColor(Tinta).PaddingTop(4)
                        .Text(casilla.Rotulo).FontSize(9);

                    if (!string.IsNullOrWhiteSpace(casilla.Nombre))
                    {
                        columna.Item().Text(casilla.Nombre).Bold();
                    }
                });
            }
        });

    /// <summary>Como el pie del libro: a la izquierda el texto del documento, a la derecha «Page 1 of 2».</summary>
    private static void Pie(IContainer contenedor, InformeModelo informe) =>
        contenedor.PaddingTop(6).Row(fila =>
        {
            fila.RelativeItem().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(9));
                if (informe.Pie is { } pie)
                {
                    text.Span(pie);
                }
                else
                {
                    var (fecha, hora) = EstiloComercial.FechaHora(informe);
                    text.Span($"Generado por {informe.GeneradoPor} · {fecha} {hora}");
                }
            });

            fila.ConstantItem(110).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(9));
                var partes = EstiloComercial.Paginacion(informe).Split(["{0}", "{1}"], StringSplitOptions.None);
                text.Span(partes[0]);
                text.CurrentPageNumber();
                text.Span(partes[1]);
                text.TotalPages();
                text.Span(partes[2]);
            });
        });
}
