using System.Globalization;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Application.Crm;

/// <summary>
/// PDF de la cotización y del listado de disponibilidad. Al cliente del exterior se le escribe en inglés (como la
/// preinvoice); al de Colombia, en español.
/// </summary>
public static class DocumentosComerciales
{
    private static readonly CultureInfo Ingles = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CO");

    public sealed record Membrete(DatosEmpresaInfo Empresa, byte[]? Logo, string GeneradoPor, DateTime AhoraUtc);

    public static bool EnIngles(string? paisCliente) => !string.Equals(paisCliente?.Trim(), "Colombia", StringComparison.OrdinalIgnoreCase);

    public static InformeModelo Cotizacion(CotizacionDetalle d, string? paisCliente, string? ciudadCliente, Membrete m)
    {
        var c = d.Cotizacion;
        var en = EnIngles(paisCliente);
        var cultura = en ? Ingles : Es;
        string Dinero(decimal v) => v.ToString("#,##0.00", cultura);
        var filas = d.Lineas.Select(l => (IReadOnlyList<string>)
        [
            l.ProductoCodigo, l.NombreCientifico, (en ? l.NombreComun : l.NombreEspanol) ?? l.NombreComun ?? "", l.Talla ?? "",
            l.Cantidad.ToString("#,##0", cultura), l.Precio.ToString("#,##0.00##", cultura), Dinero(l.Total),
        ]).ToList();
        var total = ReglasCotizacion.Total(d.Lineas);
        var titulo = en ? "QUOTATION · PREINVOICE" : "COTIZACIÓN";
        var numero = $"{c.Codigo}{(c.Version > 1 ? $" v{c.Version}" : "")}";
        var secciones = new List<SeccionInforme>
        {
            new SeccionBloques("",
            [
                new BloqueInforme(en ? "CLIENT" : "CLIENTE",
                [
                    new(en ? "Client" : "Cliente", c.ClienteNombre),
                    new(en ? "City" : "Ciudad", string.Join(" - ", new[] { ciudadCliente, paisCliente }.Where(v => !string.IsNullOrWhiteSpace(v)))),
                    new("Email", c.ClienteEmail),
                ]),
                new BloqueInforme(en ? "QUOTATION" : "COTIZACIÓN",
                [
                    new(en ? "Number" : "Número", numero),
                    new(en ? "Date" : "Fecha", c.Fecha.ToString("dd/MM/yyyy", cultura)),
                    new(en ? "Valid until" : "Válida hasta", c.ValidaHasta?.ToString("dd/MM/yyyy", cultura)),
                    new(en ? "Currency" : "Moneda", c.Moneda),
                    new(en ? "Salesperson" : "Comercial", c.ComercialNombre),
                ]),
            ]),
            new SeccionTabla("",
                en ? ["CODE", "SCIENTIFIC NAME", "COMMON NAME", "SIZE", "QTY", "UNIT PRICE", "TOTAL"]
                   : ["CÓDIGO", "NOMBRE CIENTÍFICO", "NOMBRE COMÚN", "TALLA", "CANT.", "PRECIO U.", "TOTAL"],
                filas, [3, 9, 8, 4, 3, 4, 4])
            {
                Alineaciones = [Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Derecha, Alineacion.Derecha, Alineacion.Derecha],
                Totales = [["", "", "", en ? "TOTAL" : "TOTAL", d.Lineas.Sum(l => l.Cantidad).ToString("#,##0", cultura), "", $"{c.Moneda} {Dinero(total)}"]],
                Compacta = d.Lineas.Count > 25,
            },
        };
        if (!string.IsNullOrWhiteSpace(c.Notas))
        {
            secciones.Add(new SeccionTexto(en ? "Notes" : "Notas", c.Notas));
        }

        secciones.Add(new SeccionTexto("", en
            ? "Prices do not include boxes, freight, certificates or airport charges; they are added in the invoice according to the final packing. Availability subject to confirmation at the time of the order."
            : "Los precios no incluyen cajas, flete ni certificados. La disponibilidad se confirma al momento del pedido."));
        return Documento(m, titulo, numero, secciones, en);
    }

    public static InformeModelo Disponibilidad(ListadoDisponibilidad l, string? paisCliente, Membrete m)
    {
        var en = EnIngles(paisCliente);
        var cultura = en ? Ingles : Es;
        var filas = l.Filas.Select(f => (IReadOnlyList<string>)
        [
            f.ProductoCodigo, f.NombreCientifico, (en ? f.NombreComun : f.NombreEspanol) ?? f.NombreComun ?? "", f.Talla ?? "",
            f.Libre > 0 ? f.Libre.ToString("#,##0", cultura) : "—",
            f.Proveedores > 0 ? f.Proveedores.ToString("#,##0", cultura) : "—",
            f.Precio is { } p ? p.ToString("#,##0.00##", cultura) : "—",
        ]).ToList();
        var secciones = new List<SeccionInforme>
        {
            new SeccionBloques("",
            [
                new BloqueInforme(null,
                [
                    new(en ? "Client" : "Cliente", l.ClienteNombre),
                    new(en ? "Date" : "Fecha", DateOnly.FromDateTime(m.AhoraUtc.AddHours(-5)).ToString("dd/MM/yyyy", cultura)),
                    new(en ? "Prices" : "Precios", $"{l.ListaNombre} ({l.Moneda})"),
                ]),
            ]),
            new SeccionTabla("",
                en ? ["CODE", "SCIENTIFIC NAME", "COMMON NAME", "SIZE", "IN STOCK", "TO CONFIRM", $"PRICE {l.Moneda}"]
                   : ["CÓDIGO", "NOMBRE CIENTÍFICO", "NOMBRE COMÚN", "TALLA", "EN BODEGA", "POR CONFIRMAR", $"PRECIO {l.Moneda}"],
                filas, [3, 9, 8, 4, 3, 3, 3])
            {
                Alineaciones = [Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Derecha, Alineacion.Derecha, Alineacion.Derecha],
                Compacta = true,
            },
            new SeccionTexto("", en
                ? "«In stock»: fish in our facilities, ready to ship. «To confirm»: offered by our collectors, subject to arrival and quarantine."
                : "«En bodega»: peces en nuestras instalaciones, listos para despachar. «Por confirmar»: ofrecidos por los proveedores, sujetos a su llegada y cuarentena."),
        };
        return Documento(m, en ? "STOCK LIST · AVAILABILITY" : "LISTADO DE DISPONIBILIDAD", null, secciones, en);
    }

    public static IReadOnlyList<string> ColumnasExcel(bool en) =>
        en ? ["Code", "Scientific name", "Common name", "Size", "In stock", "To confirm", "Price", "Fish per bag"]
           : ["Código", "Nombre científico", "Nombre común", "Talla", "En bodega", "Por confirmar", "Precio", "Peces por bolsa"];

    public static IReadOnlyList<IReadOnlyList<object?>> FilasExcel(ListadoDisponibilidad l, bool en) =>
        [.. l.Filas.Select(f => (IReadOnlyList<object?>)
        [
            f.ProductoCodigo, f.NombreCientifico, (en ? f.NombreComun : f.NombreEspanol) ?? f.NombreComun, f.Talla,
            f.Libre > 0 ? f.Libre : null, f.Proveedores > 0 ? f.Proveedores : null, f.Precio,
            f.BolsaMin is null && f.BolsaMax is null ? null : f.BolsaMin == f.BolsaMax || f.BolsaMax is null ? $"{f.BolsaMin}" : $"{f.BolsaMin} – {f.BolsaMax}",
        ])];

    private static InformeModelo Documento(Membrete m, string titulo, string? subtitulo, IReadOnlyList<SeccionInforme> secciones, bool en) =>
        new(titulo, subtitulo, m.Empresa.RazonSocial, m.GeneradoPor, m.AhoraUtc, secciones)
        {
            Logo = m.Logo,
            EmpresaDatos =
            [
                .. new[]
                {
                    m.Empresa.Nit is { } nit ? $"NIT: {nit}" : null,
                    m.Empresa.Direccion,
                    m.Empresa.CiudadPais,
                    m.Empresa.Telefono is { } tel ? $"Tel: {tel}" : null,
                    m.Empresa.Email is { } mail ? $"Email: {mail}" : null,
                    m.Empresa.SitioWeb,
                }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!),
            ],
            Horizontal = true,
            Pie = en ? m.Empresa.RazonSocial : $"{m.Empresa.RazonSocial} · documento generado por el sistema",
            Cultura = en ? null : "es-CO",
        };
}
