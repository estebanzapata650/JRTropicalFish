using System.Globalization;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Application.Inventario;
using JRTropicalFish.Application.Sanidad;
using JRTropicalFish.Domain.Sanidad;

namespace JRTropicalFish.Application.Exportaciones;

/// <summary>Todo lo que el certificado de trazabilidad necesita. <see cref="Embarque"/> es nulo en una venta nacional.</summary>
public sealed record DatosCertificadoTrazabilidad(
    PedidoClienteFila Pedido,
    ClienteFila? Cliente,
    EmbarqueFila? Embarque,
    IReadOnlyList<TrazabilidadLoteFila> Lotes,
    IReadOnlyList<TrazabilidadSanidadFila> Sanidad,
    DatosEmpresaInfo Empresa,
    byte[]? Logo,
    string GeneradoPor,
    DateTime AhoraUtc);

/// <summary>Un medicamento o plan aplicado a un lote, con los días en que se aplicó.</summary>
public sealed record MedicacionLote(Guid LoteId, string Categoria, string Nombre, string? PrincipioActivo, IReadOnlyList<DateOnly> Fechas);

/// <summary>La alimentación de un lote: su dieta, las rondas registradas y la última comida antes del despacho.</summary>
public sealed record AlimentacionLote(
    Guid LoteId, IReadOnlyList<string> Dieta, int Rondas, IReadOnlyList<string> Alimentos, DateTime? UltimaComida, decimal? HorasSinComer);

/// <summary>
/// Certificado de trazabilidad para el cliente (en inglés, como los demás documentos al cliente). Sale solo de lo real:
/// los lotes despachados en el pedido, su kardex hasta el despacho y lo registrado en Sanidad en los acuarios donde
/// estuvieron (medicación, fortalecimiento y rondas de alimentación). Sin registros lo dice; nunca rellena con lo planeado,
/// salvo la dieta, que se muestra como plan.
/// </summary>
public static class CertificadoTrazabilidad
{
    private static readonly CultureInfo Ingles = CultureInfo.GetCultureInfo("en-US");
    private static readonly TimeSpan DesfaseBogota = ReglasSanidad.DesfaseBogota;

    private static readonly Alineacion I = Alineacion.Izquierda;
    private static readonly Alineacion D = Alineacion.Derecha;
    private static readonly Alineacion C = Alineacion.Centro;

    /// <summary>Los alimentos del catálogo tienen nombre en español; al cliente van en inglés (lo desconocido, tal cual).</summary>
    private static readonly Dictionary<string, string> AlimentosIngles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pulga de agua"] = "Daphnia (water flea)",
        ["Camarones"] = "Shrimp",
        ["Vegetales"] = "Vegetables",
        ["Carbohidratos"] = "Carbohydrates",
        ["Algas"] = "Algae",
        ["Artemia"] = "Artemia (brine shrimp)",
        ["Tubifex"] = "Tubifex worms",
        ["Guppy"] = "Live guppies",
        ["Truchina"] = "Truchina (trout pellets)",
        ["Tetra color"] = "Tetra Color (flakes)",
        ["Spirulina en hojuela"] = "Spirulina flakes",
    };

    public static InformeModelo Construir(DatosCertificadoTrazabilidad d)
    {
        var medicacion = Medicacion(d.Sanidad);
        var alimentacion = Alimentacion(d.Lotes, d.Sanidad);
        var lotes = d.Lotes.ToDictionary(l => l.LoteId);

        var secciones = new List<SeccionInforme>
        {
            Encabezado(d),
            new SeccionTexto("",
                "This certificate records, for each lot shipped in this order, where it came from, how long it was held at our " +
                "facility, the medication it received and how it was fed, as registered in our inventory and fish-health records."),
            new SeccionTabla("Shipped lots",
                ["LOT", "COD", "SCIENTIFIC NAME", "COMMON NAME", "SIZE", "QTY", "ORIGIN", "RECEIVED", "DISPATCHED", "DAYS HELD", "ACCLIM. DAYS", "QUARANT. DAYS"],
                [.. d.Lotes.Select(l => Fila(
                    l.LoteCodigo, l.ProductoCodigo, l.NombreCientifico, ReglasEmbarque.PrimerNombre(l.NombreComun) ?? "", l.Talla ?? "",
                    Entero(l.Cantidad), Origen(l), Fecha(l.FechaIngreso), Fecha(DiaBogota(l.DespachadoEn)), Entero(DiasEnBodega(l)),
                    Num(l.DiasAclimatacion), Num(l.DiasCuarentena)))],
                [7, 5, 13, 10, 4, 4, 12, 8, 9, 6, 7, 8])
            {
                Alineaciones = [I, I, I, I, C, D, I, C, C, D, D, D],
                Totales = [Fila("", "", "Total fish", "", "", Entero(d.Lotes.Sum(l => l.Cantidad)), "", "", "", "", "", "")],
                Compacta = true,
            },
            medicacion.Count == 0
                ? new SeccionTexto("Medication and treatments", "No medication was recorded for these lots while they were at our facility.")
                : new SeccionTabla("Medication and treatments",
                    ["LOT", "SCIENTIFIC NAME", "TYPE", "PRODUCT", "ACTIVE INGREDIENT", "DATES", "DAYS"],
                    [.. medicacion.Select(m => Fila(
                        lotes[m.LoteId].LoteCodigo, lotes[m.LoteId].NombreCientifico, Tipo(m.Categoria), m.Nombre, m.PrincipioActivo ?? "",
                        Rango(m.Fechas), Entero(m.Fechas.Count)))],
                    [7, 14, 10, 12, 14, 14, 5])
                {
                    Alineaciones = [I, I, I, I, I, I, D],
                    Compacta = true,
                },
            new SeccionTabla("Feeding",
                ["LOT", "SCIENTIFIC NAME", "DIET PLAN", "FEEDINGS RECORDED", "FOODS GIVEN", "LAST FEEDING", "HOURS WITHOUT FOOD AT DISPATCH"],
                [.. alimentacion.Select(a => Fila(
                    lotes[a.LoteId].LoteCodigo, lotes[a.LoteId].NombreCientifico,
                    a.Dieta.Count == 0 ? "Not defined" : string.Join("; ", a.Dieta),
                    a.Rondas == 0 ? "None recorded" : Entero(a.Rondas),
                    string.Join(", ", a.Alimentos),
                    a.UltimaComida is { } u ? (u - DesfaseBogota).ToString("MMM d, yyyy HH:mm", Ingles) : "—",
                    a.HorasSinComer is { } h ? Num(h) : "—"))],
                [7, 14, 18, 8, 14, 11, 9])
            {
                Alineaciones = [I, I, I, D, I, C, D],
                Compacta = true,
            },
            new SeccionTexto("Notes", string.Join(Environment.NewLine,
            [
                "• Days held count from the lot's arrival at our facility to its dispatch. Acclimation and quarantine are measured from our inventory movements up to the dispatch.",
                "• Medication and feeding are recorded per aquarium: they apply to every fish held in that aquarium on those dates.",
                "• The diet plan is the one defined for the species; feedings recorded are the rounds our operators registered.",
                "• Times are Colombia local time (UTC−5).",
            ])),
            DocumentosEmbarque.Firma(d.Empresa, "Issued by,"),
        };

        var subtitulo = d.Embarque is { Awb: { } awb } ? $"Order {d.Pedido.Codigo} · AWB {awb}" : $"Order {d.Pedido.Codigo}";
        return DocumentosEmbarque.DocumentoCliente(d.Empresa, d.Logo, d.GeneradoPor, d.AhoraUtc, "TRACEABILITY CERTIFICATE", subtitulo, secciones)
            with { CodigoFormato = null, Horizontal = true };
    }

    /// <summary>
    /// Agrupa lo aplicado por lote, tipo y producto, con los días distintos en que se aplicó (varias tomas el mismo día
    /// cuentan una vez). Orden: lote, primera fecha.
    /// </summary>
    public static IReadOnlyList<MedicacionLote> Medicacion(IReadOnlyList<TrazabilidadSanidadFila> sanidad) =>
    [
        .. sanidad
            .Where(s => s.Clase is ClasesTrazabilidad.Medicacion or ClasesTrazabilidad.Fortalecimiento && s.Fecha is not null)
            .GroupBy(s => (s.LoteId, Categoria: s.Clase == ClasesTrazabilidad.Fortalecimiento ? TiposProtocolo.Fortalecimiento : s.Categoria ?? TiposProtocolo.Tratamiento, s.Nombre, s.Detalle))
            .Select(g => new MedicacionLote(g.Key.LoteId, g.Key.Categoria, g.Key.Nombre, g.Key.Detalle, [.. g.Select(s => s.Fecha!.Value).Distinct().Order()]))
            .OrderBy(m => m.LoteId)
            .ThenBy(m => m.Fechas[0])
            .ThenBy(m => m.Nombre, StringComparer.Ordinal),
    ];

    /// <summary>
    /// Por cada lote, en el orden de los lotes: su dieta (plan), cuántas rondas se registraron en sus acuarios, qué alimentos y
    /// cuántas horas pasaron entre la última comida y el despacho.
    /// </summary>
    public static IReadOnlyList<AlimentacionLote> Alimentacion(IReadOnlyList<TrazabilidadLoteFila> lotes, IReadOnlyList<TrazabilidadSanidadFila> sanidad)
    {
        var porLote = sanidad.ToLookup(s => s.LoteId);
        return
        [
            .. lotes.Select(l =>
            {
                var registros = porLote[l.LoteId].ToList();
                var rondas = registros.Where(r => r.Clase == ClasesTrazabilidad.Alimentacion && r.Momento is not null).ToList();
                var ultima = rondas.Count == 0 ? (DateTime?)null : rondas.Max(r => r.Momento!.Value);
                return new AlimentacionLote(
                    l.LoteId,
                    [.. registros.Where(r => r.Clase == ClasesTrazabilidad.Dieta).Select(LineaDieta)],
                    rondas.Count,
                    [.. rondas.Select(r => string.IsNullOrWhiteSpace(r.Nombre) ? "Species diet" : Alimento(r.Nombre)).Distinct().Order(StringComparer.Ordinal)],
                    ultima,
                    ultima is { } u ? Math.Round((decimal)(l.DespachadoEn - u).TotalHours, 1) : null);
            }),
        ];
    }

    public static int DiasEnBodega(TrazabilidadLoteFila l) => Math.Max(0, DiaBogota(l.DespachadoEn).DayNumber - l.FechaIngreso.DayNumber);

    /// <summary>«Dec 3, 2026», «Dec 3 – 5, 2026» o «Nov 30 – Dec 2, 2026»; con huecos, los tramos separados por coma.</summary>
    public static string Rango(IReadOnlyList<DateOnly> fechas)
    {
        var tramos = new List<(DateOnly Desde, DateOnly Hasta)>();
        foreach (var f in fechas.Distinct().Order())
        {
            if (tramos.Count > 0 && tramos[^1].Hasta.AddDays(1) == f)
            {
                tramos[^1] = (tramos[^1].Desde, f);
            }
            else
            {
                tramos.Add((f, f));
            }
        }

        return string.Join(", ", tramos.Select(t =>
            t.Desde == t.Hasta ? Fecha(t.Desde)
            : t.Desde.Year != t.Hasta.Year ? $"{Fecha(t.Desde)} – {Fecha(t.Hasta)}"
            : t.Desde.Month == t.Hasta.Month ? $"{t.Desde.ToString("MMM d", Ingles)} – {t.Hasta.ToString("d, yyyy", Ingles)}"
            : $"{t.Desde.ToString("MMM d", Ingles)} – {Fecha(t.Hasta)}"));
    }

    // --- Piezas ---

    private static SeccionBloques Encabezado(DatosCertificadoTrazabilidad d)
    {
        var c = d.Cliente;
        var cliente = new List<CampoInforme>
        {
            new("Client", d.Pedido.ClienteNombre),
            new("City", c is null ? d.Pedido.Ciudad : string.Join(" - ", new[] { (c.Ciudad ?? d.Pedido.Ciudad)?.ToUpperInvariant(), c.Pais.ToUpperInvariant() }.Where(v => !string.IsNullOrWhiteSpace(v)))),
            new("Email", c?.Email),
        };

        var despachos = d.Lotes.Select(l => DiaBogota(l.DespachadoEn)).Distinct().Order().ToList();
        var documento = new List<CampoInforme>
        {
            new("Order N°", d.Pedido.Codigo),
            new("Issue date", DateOnly.FromDateTime(d.AhoraUtc - DesfaseBogota).ToString("MMMM d, yyyy", Ingles)),
            new("Dispatch date", despachos.Count == 0 ? "—" : Rango(despachos)),
        };
        if (d.Embarque is { } e)
        {
            documento.Add(new("Invoice N°", e.FacturaNumero?.ToString(Ingles) ?? e.Codigo));
            // Lo que el embarque aún no tiene no se muestra (en vez de un «—»).
            documento.AddRange(new CampoInforme[] { new("Airline", e.Aerolinea), new("AWB", e.Awb), new("Destination", e.Destino) }
                .Where(x => !string.IsNullOrWhiteSpace(x.Valor)));
        }

        return new SeccionBloques("", [new BloqueInforme(null, cliente), new BloqueInforme(null, documento)]);
    }

    private static string LineaDieta(TrazabilidadSanidadFila r)
    {
        var veces = r.Veces is { } v and > 0 ? $" {v}×/day" : "";
        return $"{Alimento(r.Nombre)}{veces}";
    }

    private static string Alimento(string nombre) =>
        AlimentosIngles.TryGetValue(nombre.Trim(), out var ingles) ? ingles : nombre.Trim();

    private static string Tipo(string categoria) => categoria switch
    {
        TiposProtocolo.Preventivo => "Preventive",
        TiposProtocolo.Fortalecimiento => "Strengthening",
        _ => "Treatment",
    };

    private static string Origen(TrazabilidadLoteFila l) =>
        string.Join(" · ", new[] { l.CentroNombre, l.CuencaNombre is { } cu ? $"{cu} basin" : null }.Where(x => !string.IsNullOrWhiteSpace(x)))
        is { Length: > 0 } texto ? texto : "—";

    private static DateOnly DiaBogota(DateTime utc) => DateOnly.FromDateTime(utc - DesfaseBogota);

    private static string Fecha(DateOnly f) => f.ToString("MMM d, yyyy", Ingles);

    private static IReadOnlyList<string> Fila(params string[] celdas) => celdas;

    private static string Entero(int v) => v.ToString("#,##0", Ingles);

    private static string Num(decimal v) => v.ToString("#,##0.#", Ingles);
}
