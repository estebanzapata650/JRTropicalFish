using System.Globalization;
using JRTropicalFish.Application.Inventario;
using JRTropicalFish.Domain.Sanidad;

namespace JRTropicalFish.Application.Sanidad;

/// <summary>Semana de un acuario: qué toca cada día de lunes a domingo.</summary>
public sealed record PlanSemanal(
    DateOnly Lunes,
    DateOnly Hoy,
    int HorasAyuno,
    IReadOnlyList<PlanAcuario> Acuarios,
    IReadOnlyList<PlanLlegada> PorLlegar,
    IReadOnlyList<string> Avisos);

public sealed record PlanAcuario(
    Guid AcuarioId,
    string Codigo,
    string Sector,
    decimal? Litros,
    Guid? ResponsableId,
    string? ResponsableNombre,
    int Peces,
    IReadOnlyList<PlanDia> Dias,
    string? Zona,
    decimal? Factor,
    int HorasAyuno);

/// <param name="Alimentacion">
/// <see cref="AlimentacionPlan"/>: alimentar, medicado, parcial (el ayuno empieza o termina ese día), ayuno o sin peces.
/// </param>
public sealed record PlanDia(
    DateOnly Fecha,
    string Alimentacion,
    int Peces,
    IReadOnlyList<PlanAyuno> Ayunos,
    IReadOnlyList<RacionAlimento> Raciones,
    bool SinDieta,
    IReadOnlyList<PlanTarea> Tareas,
    PlanTratamiento? Tratamiento,
    IReadOnlyList<PlanVuelo> Vuelos,
    DateOnly? RetiroHasta,
    IReadOnlyList<PlanFortalecer> Fortalecimiento);

/// <summary>Un plan de fortalecimiento que toca ese día (vitamina, mineral o probiótico).</summary>
public sealed record PlanFortalecer(Guid PlanId, string Medicamento, string Via, string Para, bool Hecho);

/// <param name="Desde">Hora (Bogotá) en que empieza el ayuno ese día; nulo = desde antes del día.</param>
/// <param name="Hasta">Hora (Bogotá) en que termina ese día; nulo = sigue después del día.</param>
public sealed record PlanAyuno(string Motivo, string Detalle, string? Desde, string? Hasta);

/// <summary>Una aplicación programada del tratamiento (medicar, cambio de agua, ayuno u observación).</summary>
public sealed record PlanTarea(Guid TratamientoId, string TratamientoCodigo, string Accion, string Texto, string Estado);

public sealed record PlanTratamiento(Guid Id, string Codigo, string Nombre, int Dia, int DiasTotal);

public sealed record PlanVuelo(Guid PedidoId, string Codigo, string Cliente, string Hora, bool SinHora, int Peces);

/// <summary>Un pedido a proveedor que sigue en camino: lo que llega, de dónde (centro de acopio de cada especie) y cuántos.</summary>
/// <param name="Procedencia">Centros de acopio de sus especies («Leticia», «Leticia, Inírida»); sin centro, el proveedor.</param>
public sealed record PlanLlegada(
    DateOnly? Fecha,
    Guid PedidoId,
    string PedidoCodigo,
    string Proveedor,
    string Estado,
    string Procedencia,
    int Peces,
    IReadOnlyList<PlanLlegadaLinea> Lineas);

/// <summary>Una especie del pedido con lo que falta por llegar.</summary>
public sealed record PlanLlegadaLinea(string ProductoCodigo, string NombreCientifico, string? Centro, int Peces);

public static class AlimentacionPlan
{
    public const string Alimentar = "alimentar";
    public const string Medicado = "medicado";
    public const string Parcial = "parcial";
    public const string Ayuno = "ayuno";
    public const string SinPeces = "sin_peces";
}

/// <summary>
/// Proyecta la semana de cada acuario con lo que ya está en el sistema: las aplicaciones programadas de los
/// tratamientos (medicar, cambios de agua, ayunos), las dietas, los ayunos de llegada y los de 48 h antes de cada vuelo
/// reservado, y los días de retiro. No inventa nada: un acuario sin dieta queda «sin dieta» y una dosis sin litraje,
/// sin calcular.
/// </summary>
public static class PlanificadorSanidad
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>El lunes de la semana de <paramref name="fecha"/>.</summary>
    public static DateOnly Lunes(DateOnly fecha) => fecha.AddDays(-(((int)fecha.DayOfWeek + 6) % 7));

    public static PlanSemanal Calcular(
        DateOnly lunes,
        DateOnly hoy,
        DateTime ahoraUtc,
        int horasAyuno,
        IReadOnlyList<SanidadAcuarioFila> acuarios,
        IReadOnlyList<SanidadExistenciaFila> existencias,
        IReadOnlyList<TratamientoVigenteFila> tratamientos,
        IReadOnlyList<AplicacionFila> aplicaciones,
        IReadOnlyList<SanidadReservaFila> reservas,
        IReadOnlyList<CompraPendienteFila> compras,
        IReadOnlyList<DietaFila> dietas,
        IReadOnlyList<PlanFortalecimientoFila>? planes = null,
        IReadOnlyList<RegistroFortalecimientoFila>? registros = null)
    {
        planes ??= [];
        var hechos = (registros ?? []).Select(r => (r.AcuarioId, r.PlanId, r.Fecha)).ToHashSet();
        var dias = Enumerable.Range(0, 7).Select(lunes.AddDays).ToList();
        var domingo = dias[^1];
        var porAcuario = existencias.Where(e => e.AcuarioId is not null).ToLookup(e => e.AcuarioId!.Value);
        var tratamientosAcuario = tratamientos.ToLookup(t => t.AcuarioId);
        var aplicacionesAcuario = aplicaciones.Where(a => a.Fecha >= lunes && a.Fecha <= domingo).ToLookup(a => a.AcuarioId);
        var reservasAcuario = reservas.ToLookup(r => r.AcuarioId);
        var productoDeLote = existencias.GroupBy(e => e.LoteId).ToDictionary(g => g.Key, g => g.First());
        var avisos = new List<string>();
        var sinDieta = new SortedSet<string>(StringComparer.Ordinal);
        var resultado = new List<PlanAcuario>();

        foreach (var acuario in acuarios)
        {
            var filas = porAcuario[acuario.Id].ToList();
            var suyos = tratamientosAcuario[acuario.Id].ToList();
            var tareas = aplicacionesAcuario[acuario.Id].ToList();
            var reservadas = reservasAcuario[acuario.Id].ToList();
            if (filas.Count == 0 && suyos.Count == 0 && tareas.Count == 0 && reservadas.Count == 0)
            {
                continue;
            }

            // Vuelos de los peces reservados en este acuario (uno por pedido).
            var vuelos = reservadas
                .Select(r => (Reserva: r, Salida: ReglasSanidad.SalidaVuelo(r.SalidaVuelo, r.FechaDespacho)))
                .Where(x => x.Salida is not null)
                .GroupBy(x => x.Reserva.PedidoId)
                .Select(g => (Primera: g.First().Reserva, Salida: g.First().Salida!.Value, Reservas: g.Select(x => x.Reserva).ToList()))
                .ToList();

            // Ayuno pre-vuelo del acuario: el general o el de la zona más exigente de sus especies (Roja: 60 h).
            var horasAcuario = ReglasSanidad.HorasAyunoVuelo(horasAyuno, filas);
            var plan = new List<PlanDia>();
            foreach (var fecha in dias)
            {
                var (inicio, fin) = LimitesDia(fecha);

                // Peces que siguen en el acuario ese día: los que salen en un vuelo ya no cuentan después de la salida.
                var salidos = vuelos.Where(v => v.Salida.Salida <= inicio).SelectMany(v => v.Reservas).ToList();
                var cantidades = filas.GroupBy(f => (f.ProductoId, f.GrupoId, f.ProductoCodigo))
                    .Select(g => (g.Key, Peces: Math.Max(0, g.Sum(f => f.Cantidad)
                        - salidos.Where(r => productoDeLote.TryGetValue(r.LoteId, out var e) && e.ProductoId == g.Key.ProductoId).Sum(r => r.Cantidad))))
                    .Where(x => x.Peces > 0)
                    .ToList();
                var peces = cantidades.Sum(x => x.Peces);

                // Ayunos como intervalos (UTC) recortados al día.
                var ayunos = new List<(string Motivo, string Detalle, DateTime Desde, DateTime Hasta)>();
                foreach (var v in vuelos)
                {
                    var codigo = v.Primera.EmbarqueCodigo ?? v.Primera.PedidoCodigo;
                    ayunos.Add((MotivosAyuno.Vuelo, $"Vuelo {codigo}", v.Salida.Salida.AddHours(-horasAcuario), v.Salida.Salida));
                }

                foreach (var e in filas.Where(e => e.AyunoLlegadaHoras > 0))
                {
                    ayunos.Add((MotivosAyuno.Llegada, $"Llegada {e.LoteCodigo}", e.Llegada, e.Llegada.AddHours(e.AyunoLlegadaHoras)));
                }

                var vigente = suyos
                    .Where(t => t.Estado == EstadosTratamiento.Activo && fecha >= t.FechaInicio && fecha <= t.FechaFin)
                    .OrderBy(t => t.FechaInicio)
                    .FirstOrDefault();
                if (vigente is { RequiereAyuno: true })
                {
                    ayunos.Add((MotivosAyuno.Tratamiento, $"{vigente.Codigo}", inicio, fin));
                }

                var hoyTareas = tareas.Where(a => a.Fecha == fecha).OrderBy(a => a.Orden).ToList();
                foreach (var a in hoyTareas.Where(a => a.Accion == AccionesSanidad.Ayuno))
                {
                    ayunos.Add((MotivosAyuno.Tratamiento, $"{a.TratamientoCodigo} · ayuno", inicio, fin));
                }

                var delDia = ayunos
                    .Where(x => x.Desde < fin && x.Hasta > inicio)
                    .Select(x => (x.Motivo, x.Detalle, Desde: x.Desde > inicio ? x.Desde : inicio, Hasta: x.Hasta < fin ? x.Hasta : fin))
                    .OrderBy(x => x.Desde)
                    .ToList();

                var medicado = suyos.Any(t => t.Estado == EstadosTratamiento.Activo && t.AlimentoMedicado && fecha >= t.FechaInicio && fecha <= t.FechaFin);
                var alimentacion = peces == 0 ? AlimentacionPlan.SinPeces
                    : delDia.Count == 0 ? medicado ? AlimentacionPlan.Medicado : AlimentacionPlan.Alimentar
                    : Cubre(delDia.Select(x => (x.Desde, x.Hasta)), inicio, fin) ? AlimentacionPlan.Ayuno
                    : AlimentacionPlan.Parcial;

                var raciones = new List<RacionAlimento>();
                var faltaDieta = false;
                if (alimentacion != AlimentacionPlan.Ayuno && alimentacion != AlimentacionPlan.SinPeces)
                {
                    foreach (var (clave, n) in cantidades)
                    {
                        var aplican = ReglasSanidad.DietasDe(clave.ProductoId, clave.GrupoId, dietas);
                        if (aplican.Count == 0)
                        {
                            faltaDieta = true;
                            sinDieta.Add(clave.ProductoCodigo);
                        }

                        raciones.AddRange(aplican.Select(d => new RacionAlimento(
                            d.AlimentoId, d.AlimentoNombre, d.Unidad, d.VecesDia, ReglasSanidad.CantidadToma(d.CantidadPor100, n, d.Unidad), clave.ProductoCodigo)));
                    }
                }

                var fortalecer = new Dictionary<Guid, (PlanFortalecimientoFila Plan, SortedSet<string> Para)>();
                if (peces > 0)
                {
                    foreach (var especie in filas.GroupBy(f => (f.ProductoId, f.GrupoId, f.ZonaId, f.ProductoCodigo))
                                 .Where(g => cantidades.Any(c => c.Key.ProductoId == g.Key.ProductoId)))
                    {
                        var llegada = DateOnly.FromDateTime(especie.Min(f => f.Llegada) - ReglasSanidad.DesfaseBogota);
                        foreach (var p in ReglasSanidad.FortalecimientoDe(especie.Key.ProductoId, especie.Key.GrupoId, especie.Key.ZonaId, planes)
                                     .Where(p => ReglasSanidad.TocaFortalecer(p.CadaDias, llegada, fecha))
                                     .Where(p => p.Via != ViasFortalecimiento.Alimento || alimentacion != AlimentacionPlan.Ayuno))
                        {
                            if (!fortalecer.TryGetValue(p.Id, out var item))
                            {
                                item = (p, new SortedSet<string>(StringComparer.Ordinal));
                                fortalecer[p.Id] = item;
                            }

                            item.Para.Add(especie.Key.ProductoCodigo);
                        }
                    }
                }

                var retiro = suyos
                    .Where(t => t.Estado != EstadosTratamiento.Cancelado && fecha > t.FechaFin && fecha < t.FechaLiberacion)
                    .Select(t => (DateOnly?)t.FechaLiberacion)
                    .Max();

                plan.Add(new PlanDia(
                    fecha,
                    alimentacion,
                    peces,
                    [.. delDia.Select(x => new PlanAyuno(x.Motivo, x.Detalle, x.Desde > inicio ? Hora(x.Desde) : null, x.Hasta < fin ? Hora(x.Hasta) : null))],
                    raciones,
                    faltaDieta,
                    [.. hoyTareas.Where(a => a.Accion != AccionesSanidad.Ayuno).Select(a => new PlanTarea(a.TratamientoId, a.TratamientoCodigo, a.Accion, TextoTarea(a), a.Estado))],
                    vigente is null ? null : new PlanTratamiento(vigente.Id, vigente.Codigo, vigente.Nombre,
                        fecha.DayNumber - vigente.FechaInicio.DayNumber + 1, ReglasSanidad.DiasTotal(vigente.FechaInicio, vigente.FechaFin)),
                    [.. vuelos.Where(v => v.Salida.Salida >= inicio && v.Salida.Salida < fin)
                        .Select(v => new PlanVuelo(v.Primera.PedidoId, v.Primera.EmbarqueCodigo ?? v.Primera.PedidoCodigo, v.Primera.ClienteNombre,
                            Hora(v.Salida.Salida), v.Salida.SinHora, v.Reservas.Sum(r => r.Cantidad)))],
                    retiro,
                    [.. fortalecer.Values.OrderBy(x => x.Plan.MedicamentoNombre, StringComparer.Ordinal)
                        .Select(x => new PlanFortalecer(x.Plan.Id, x.Plan.MedicamentoNombre, x.Plan.Via, string.Join(", ", x.Para),
                            hechos.Contains((acuario.Id, x.Plan.Id, fecha))))]));
            }

            resultado.Add(new PlanAcuario(
                acuario.Id, acuario.Codigo, acuario.Sector, acuario.Litros, acuario.ResponsableId, acuario.ResponsableNombre,
                filas.Sum(f => f.Cantidad), plan, ReglasSanidad.ZonaDominante(filas), ReglasSanidad.Factor(acuario.Litros), horasAcuario));
        }

        var porLlegar = compras
            .Where(c => c.Pendiente > 0 && (c.FechaEstimadaLlegada is null || c.FechaEstimadaLlegada <= domingo.AddDays(7)))
            .GroupBy(c => c.PedidoId)
            .Select(g => new PlanLlegada(g.First().FechaEstimadaLlegada, g.Key, g.First().PedidoCodigo, g.First().ProveedorNombre,
                g.First().Estado, Procedencia(g.Select(c => c.CentroNombre), g.First().ProveedorNombre), g.Sum(c => c.Pendiente),
                [.. g.OrderBy(c => c.ProductoCodigo, StringComparer.Ordinal)
                    .Select(c => new PlanLlegadaLinea(c.ProductoCodigo, c.NombreCientifico, c.CentroNombre, c.Pendiente))]))
            .OrderBy(l => l.Fecha ?? DateOnly.MaxValue)
            .ToList();

        if (sinDieta.Count > 0)
        {
            avisos.Add($"Sin dieta (no se calcula la ración): {string.Join(", ", sinDieta.Take(12))}{(sinDieta.Count > 12 ? $" y {sinDieta.Count - 12} más" : "")}.");
        }

        var sinLitraje = aplicaciones
            .Where(a => a.Accion == AccionesSanidad.Medicar && a.CantidadCalculada is null && a.Fecha >= lunes && a.Fecha <= domingo)
            .Select(a => a.AcuarioCodigo).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (sinLitraje.Count > 0)
        {
            avisos.Add($"Dosis sin calcular por falta de litraje: {string.Join(", ", sinLitraje)}.");
        }

        var sinHora = reservas.Where(r => r.SalidaVuelo is null && r.FechaDespacho is not null && r.EmbarqueCodigo is not null)
            .Select(r => r.EmbarqueCodigo!).Distinct(StringComparer.Ordinal).ToList();
        if (sinHora.Count > 0)
        {
            avisos.Add($"Embarques sin hora de vuelo (el ayuno cuenta desde las 00:00 del despacho): {string.Join(", ", sinHora)}.");
        }

        return new PlanSemanal(lunes, hoy, horasAyuno, [.. resultado.OrderBy(a => a.Codigo, StringComparer.Ordinal)], porLlegar, avisos);
    }

    /// <summary>Texto corto de una aplicación: «Levamisol 0,48 mL», «Cambio de agua 50 %».</summary>
    public static string TextoTarea(AplicacionFila a) => a.Accion switch
    {
        AccionesSanidad.Medicar => a.CantidadCalculada is { } c
            ? $"{a.MedicamentoNombre} {c.ToString("0.##", Es)} {a.Unidad}"
            : $"{a.MedicamentoNombre} (dosis sin calcular)",
        AccionesSanidad.CambioAgua => a.PorcentajeAgua is { } p ? $"Cambio de agua {p} %" : "Cambio de agua",
        _ => string.IsNullOrWhiteSpace(a.Nota) ? "Observación" : a.Nota!,
    };

    /// <summary>Texto de una celda para el PDF y el Excel.</summary>
    /// <summary>Centros de acopio distintos, el más frecuente primero; sin ninguno, el proveedor.</summary>
    public static string Procedencia(IEnumerable<string?> centros, string proveedor)
    {
        var lista = centros.Where(c => !string.IsNullOrWhiteSpace(c)).GroupBy(c => c!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList();
        return lista.Count == 0 ? proveedor : string.Join(", ", lista);
    }

    public static string TextoCelda(PlanDia d)
    {
        var lineas = new List<string>();
        lineas.AddRange(d.Vuelos.Select(v => $"Vuelo {v.Codigo} {(v.SinHora ? "(sin hora)" : v.Hora)}"));
        switch (d.Alimentacion)
        {
            case AlimentacionPlan.SinPeces:
                break;
            case AlimentacionPlan.Ayuno:
                lineas.Add($"AYUNO ({string.Join(", ", d.Ayunos.Select(a => a.Detalle).Distinct())})");
                break;
            default:
                var tomas = d.Raciones.Count == 0 ? 0 : d.Raciones.Max(r => r.VecesDia);
                var comida = d.Alimentacion == AlimentacionPlan.Medicado ? "Alimento medicado" : d.SinDieta && d.Raciones.Count == 0 ? "Alimentar (sin dieta)" : $"Alimentar {tomas}×";
                lineas.Add(comida);
                lineas.AddRange(d.Ayunos.Select(a => a.Desde is { } desde ? $"Ayuno desde {desde} ({a.Detalle})" : $"Ayuno hasta {a.Hasta} ({a.Detalle})"));
                break;
        }

        if (d.Tratamiento is { } t)
        {
            lineas.Add($"{t.Codigo} día {t.Dia}/{t.DiasTotal}");
        }

        lineas.AddRange(d.Tareas.Select(x => x.Texto));
        lineas.AddRange(d.Fortalecimiento.Select(x => $"{x.Medicamento} ({(x.Via == ViasFortalecimiento.Alimento ? "alimento" : "agua")})"));
        if (d.RetiroHasta is { } r)
        {
            lineas.Add($"Retiro hasta {r:dd/MM}");
        }

        return string.Join("\n", lineas);
    }

    private static (DateTime Inicio, DateTime Fin) LimitesDia(DateOnly fecha)
    {
        var inicio = fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) + ReglasSanidad.DesfaseBogota;
        return (inicio, inicio.AddDays(1));
    }

    private static bool Cubre(IEnumerable<(DateTime Desde, DateTime Hasta)> intervalos, DateTime inicio, DateTime fin)
    {
        var cursor = inicio;
        foreach (var (desde, hasta) in intervalos.OrderBy(x => x.Desde))
        {
            if (desde > cursor)
            {
                return false;
            }

            if (hasta > cursor)
            {
                cursor = hasta;
            }
        }

        return cursor >= fin;
    }

    private static string Hora(DateTime utc) => (utc - ReglasSanidad.DesfaseBogota).ToString("HH:mm", CultureInfo.InvariantCulture);
}
