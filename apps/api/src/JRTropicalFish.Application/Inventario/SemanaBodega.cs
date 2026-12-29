using System.Globalization;
using JRTropicalFish.Application.Sanidad;

namespace JRTropicalFish.Application.Inventario;

/// <summary>
/// Un embarque que sale entre dos fechas, o cuya visita del ICA cae entre ellas, o confirmado sin fecha. Columnas de
/// <c>fn_semana_bodega_despachos</c>.
/// </summary>
public sealed record DespachoBodegaFila(
    Guid EmbarqueId,
    string Codigo,
    string Cliente,
    string? Ciudad,
    string Pais,
    string Estado,
    DateOnly? Fecha,
    DateTime? SalidaVuelo,
    int Peces,
    int Cajas,
    DateTime? VisitaIca);

/// <summary>Columnas de <c>fn_embarque_visita_ica</c>.</summary>
public sealed record EmbarqueVisitaIcaFila(Guid Id, string Codigo, string Estado, DateTime? VisitaIca);

/// <param name="Visita">Fecha y hora de la visita (UTC); nula = quitarla.</param>
public sealed record ProgramarVisitaIcaRequest(DateTime? Visita);

/// <summary>Un pendiente de bodega. Columnas de <c>fn_tareas_bodega_listar</c>.</summary>
public sealed record TareaBodegaFila(
    Guid Id,
    string Titulo,
    DateOnly? Fecha,
    Guid? ResponsableId,
    string? ResponsableNombre,
    string? Nota,
    DateTime? HechaEn,
    string? HechaPor,
    DateTime CreadoEn);

public sealed record ResponsableBodegaFila(Guid Id, string Nombre);

public sealed record GuardarTareaBodegaRequest(string? Titulo, DateOnly? Fecha, Guid? ResponsableId, string? Nota);

public sealed record MarcarTareaBodegaRequest(bool Hecha);

/// <summary>
/// La semana de bodega como el tablero de la pared: tres listas numeradas (despachos en verde, llegadas en azul, pendientes en
/// rojo) y lunes a domingo con la rutina y el número de lo que toca cada día.
/// </summary>
public sealed record SemanaBodega(
    DateOnly Lunes,
    DateOnly Hoy,
    IReadOnlyList<SemanaDespacho> Despachos,
    IReadOnlyList<SemanaLlegada> Llegadas,
    IReadOnlyList<SemanaPendiente> Pendientes,
    IReadOnlyList<SemanaDia> Dias,
    IReadOnlyList<ResponsableBodegaFila> Responsables);

/// <param name="Destino">Ciudad del cliente o, sin ella, el país («Tokyo», «Indonesia»).</param>
/// <param name="Hora">Hora de salida del vuelo en Bogotá («21:15»); nula sin vuelo.</param>
public sealed record SemanaDespacho(
    int Numero,
    Guid EmbarqueId,
    string Codigo,
    string Cliente,
    string Destino,
    string Pais,
    string Estado,
    DateOnly? Fecha,
    string? Hora,
    int Peces,
    int Cajas,
    DateOnly? VisitaIcaFecha,
    string? VisitaIcaHora,
    DateTime? VisitaIca);

/// <param name="Atrasada">La fecha estimada ya pasó y no se ha recibido.</param>
public sealed record SemanaLlegada(
    int Numero,
    Guid PedidoId,
    string PedidoCodigo,
    string Procedencia,
    string Proveedor,
    DateOnly? Fecha,
    bool Atrasada,
    int Peces,
    int Especies);

public sealed record SemanaPendiente(
    int Numero,
    Guid Id,
    string Titulo,
    DateOnly? Fecha,
    Guid? ResponsableId,
    string? ResponsableNombre,
    string? Nota,
    bool Hecha,
    string? HechaPor,
    bool Atrasada);

/// <param name="Rutina">«Alimentar» o «Sifonear» (o nada, el domingo).</param>
/// <param name="Despachos">Números de los despachos que salen ese día.</param>
/// <param name="PreEmpaque">Números de los despachos que se pre-empacan ese día (el día antes de salir).</param>
/// <param name="Ica">Números de los despachos con visita del ICA ese día.</param>
public sealed record SemanaDia(
    DateOnly Fecha,
    string? Rutina,
    IReadOnlyList<int> Despachos,
    IReadOnlyList<int> PreEmpaque,
    IReadOnlyList<int> Llegadas,
    IReadOnlyList<int> Pendientes,
    IReadOnlyList<int> Ica);

/// <summary>
/// Arma la semana con lo que ya está en el sistema. La rutina es la del tablero de bodega: alimentar lunes, miércoles y
/// viernes (día por medio) y sifonear martes, jueves y sábado; los carnívoros comen todos los días (lo dice su dieta).
/// El pre-empaque de cada despacho es el día anterior a su salida.
/// </summary>
public static class SemanaBodegaCalculo
{
    public const string Alimentar = "Alimentar";
    public const string Sifonear = "Sifonear";

    public static string? Rutina(DateOnly fecha) => fecha.DayOfWeek switch
    {
        DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday => Alimentar,
        DayOfWeek.Tuesday or DayOfWeek.Thursday or DayOfWeek.Saturday => Sifonear,
        _ => null,
    };

    /// <param name="despachos">Embarques del lunes al lunes siguiente (el del lunes siguiente se pre-empaca el domingo).</param>
    /// <param name="compras">Pedidos a proveedor que siguen en camino.</param>
    public static SemanaBodega Calcular(
        DateOnly lunes,
        DateOnly hoy,
        IReadOnlyList<DespachoBodegaFila> despachos,
        IReadOnlyList<CompraPendienteFila> compras,
        IReadOnlyList<TareaBodegaFila> tareas,
        IReadOnlyList<ResponsableBodegaFila> responsables)
    {
        var domingo = lunes.AddDays(6);

        var listaDespachos = despachos
            .Where(d => d.Fecha is null || (d.Fecha >= lunes && d.Fecha <= domingo.AddDays(1))
                        || (d.VisitaIca is { } v && FechaBogota(v) >= lunes && FechaBogota(v) <= domingo))
            .OrderBy(d => d.Fecha ?? DateOnly.MaxValue).ThenBy(d => d.SalidaVuelo ?? DateTime.MaxValue).ThenBy(d => d.Codigo, StringComparer.Ordinal)
            .Select((d, i) => new SemanaDespacho(i + 1, d.EmbarqueId, d.Codigo, d.Cliente, d.Ciudad ?? d.Pais, d.Pais, d.Estado, d.Fecha,
                d.SalidaVuelo is { } s ? HoraBogota(s) : null, d.Peces, d.Cajas,
                d.VisitaIca is { } ica ? FechaBogota(ica) : null, d.VisitaIca is { } h ? HoraBogota(h) : null, d.VisitaIca))
            .ToList();

        var listaLlegadas = compras
            .Where(c => c.Pendiente > 0)
            .GroupBy(c => c.PedidoId)
            .Select(g => (Fila: g.First(), Lineas: g.ToList()))
            .Where(x => x.Fila.FechaEstimadaLlegada is null || x.Fila.FechaEstimadaLlegada <= domingo)
            .OrderBy(x => x.Fila.FechaEstimadaLlegada ?? DateOnly.MaxValue).ThenBy(x => x.Fila.PedidoCodigo, StringComparer.Ordinal)
            .Select((x, i) => new SemanaLlegada(i + 1, x.Fila.PedidoId, x.Fila.PedidoCodigo,
                PlanificadorSanidad.Procedencia(x.Lineas.Select(l => l.CentroNombre), x.Fila.ProveedorNombre), x.Fila.ProveedorNombre,
                x.Fila.FechaEstimadaLlegada, x.Fila.FechaEstimadaLlegada < hoy, x.Lineas.Sum(l => l.Pendiente),
                x.Lineas.Select(l => l.ProductoId).Distinct().Count()))
            .ToList();

        var listaPendientes = tareas
            .OrderBy(t => t.Fecha ?? DateOnly.MaxValue).ThenBy(t => t.CreadoEn)
            .Select((t, i) => new SemanaPendiente(i + 1, t.Id, t.Titulo, t.Fecha, t.ResponsableId, t.ResponsableNombre, t.Nota,
                t.HechaEn is not null, t.HechaPor, t.HechaEn is null && t.Fecha < hoy))
            .ToList();

        var dias = Enumerable.Range(0, 7).Select(lunes.AddDays).Select(f => new SemanaDia(
                f,
                Rutina(f),
                [.. listaDespachos.Where(d => d.Fecha == f).Select(d => d.Numero)],
                [.. listaDespachos.Where(d => d.Fecha == f.AddDays(1)).Select(d => d.Numero)],
                [.. listaLlegadas.Where(l => l.Fecha == f).Select(l => l.Numero)],
                [.. listaPendientes.Where(p => p.Fecha == f).Select(p => p.Numero)],
                [.. listaDespachos.Where(d => d.VisitaIcaFecha == f).Select(d => d.Numero)]))
            .ToList();

        return new SemanaBodega(lunes, hoy, listaDespachos, listaLlegadas, listaPendientes, dias, responsables);
    }

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CO");

    public static DateOnly FechaBogota(DateTime utc) => DateOnly.FromDateTime(utc - ReglasSanidad.DesfaseBogota);

    public static string HoraBogota(DateTime utc) => (utc - ReglasSanidad.DesfaseBogota).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Texto de un día para el PDF: rutina, visitas del ICA, despachos, pre-empaque, llegadas y pendientes con sus números.</summary>
    public static string TextoDia(SemanaDia d, SemanaBodega s)
    {
        var lineas = new List<string>();
        if (d.Rutina is { } r)
        {
            lineas.Add(r.ToUpper(Es));
        }

        lineas.AddRange(d.Ica.Select(n => $"Visita ICA {n} · {s.Despachos[n - 1].Destino} {s.Despachos[n - 1].VisitaIcaHora}"));
        lineas.AddRange(d.Despachos.Select(n => $"Despacho {n} · {s.Despachos[n - 1].Destino}"));
        lineas.AddRange(d.PreEmpaque.Select(n => $"Pre-empaque {n} · {s.Despachos[n - 1].Destino}"));
        lineas.AddRange(d.Llegadas.Select(n => $"Llegada {n} · {s.Llegadas[n - 1].Procedencia}"));
        lineas.AddRange(d.Pendientes.Select(n => $"Pendiente {n} · {s.Pendientes[n - 1].Titulo}{(s.Pendientes[n - 1].Hecha ? " (hecho)" : "")}"));
        return string.Join("\n", lineas);
    }
}
