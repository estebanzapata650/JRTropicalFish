using System.Globalization;
using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Auditoria;
using JRTropicalFish.Application.Comun;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;
using JRTropicalFish.Application.Sanidad;
using JRTropicalFish.Domain.Exportaciones;
using JRTropicalFish.Domain.Inventario;
using static JRTropicalFish.Application.Crm.ValidacionCrm;

namespace JRTropicalFish.Application.Inventario;

/// <summary>
/// Semana de bodega (el tablero de la pared): despachos, llegadas y pendientes numerados, y lunes a domingo con la rutina.
/// Despachos y llegadas salen solos de los embarques y de los pedidos a proveedor; los pendientes se escriben aquí.
/// </summary>
public class SemanaBodegaService(
    ISemanaBodegaRepository repositorio,
    ITablerosInventarioRepository tableros,
    IConfiguracionExportacionRepository configuracion,
    ConfiguracionExportacionService servicioConfiguracion,
    IGeneradorInformePdf generadorPdf,
    ServicioAuditoria auditoria,
    IUsuarioActual usuario,
    IReloj reloj)
{
    public const string Entidad = "TareaBodega";

    /// <summary>Semanas que se pueden mirar hacia atrás y hacia adelante de la actual.</summary>
    public const int SemanasAlcance = 8;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CO");

    public async Task<SemanaBodega> SemanaAsync(DateOnly? semana, CancellationToken ct = default)
    {
        var hoy = reloj.Hoy;
        var actual = PlanificadorSanidad.Lunes(hoy);
        var lunes = PlanificadorSanidad.Lunes(semana ?? hoy);
        if (lunes < actual.AddDays(-7 * SemanasAlcance))
        {
            lunes = actual.AddDays(-7 * SemanasAlcance);
        }
        else if (lunes > actual.AddDays(7 * SemanasAlcance))
        {
            lunes = actual.AddDays(7 * SemanasAlcance);
        }

        var domingo = lunes.AddDays(6);
        return SemanaBodegaCalculo.Calcular(
            lunes, hoy,
            await repositorio.DespachosAsync(lunes, domingo.AddDays(1), ct),
            await tableros.ComprasPendientesAsync(ct),
            await repositorio.TareasAsync(lunes, domingo, ct),
            await repositorio.ResponsablesAsync(ct));
    }

    public async Task<Resultado<Guid>> CrearAsync(GuardarTareaBodegaRequest r, CancellationToken ct = default)
    {
        var datos = await ValidarAsync(r, null, ct);
        if (!datos.Exitoso)
        {
            return datos.Error!;
        }

        var (tarea, responsable) = datos.Valor;
        await repositorio.GuardarAsync(tarea, esNuevo: true, reloj.AhoraUtc, ct);
        await auditoria.CreacionAsync(Entidad, tarea.Id, Auditable(tarea, responsable, hecha: false), ct: ct);
        return tarea.Id;
    }

    public async Task<Resultado<Guid>> ActualizarAsync(Guid id, GuardarTareaBodegaRequest r, CancellationToken ct = default)
    {
        if (await repositorio.TareaAsync(id, ct) is not { } existente)
        {
            return NoExiste();
        }

        var datos = await ValidarAsync(r, existente, ct);
        if (!datos.Exitoso)
        {
            return datos.Error!;
        }

        var (tarea, responsable) = datos.Valor;
        tarea.Id = id;
        await repositorio.GuardarAsync(tarea, esNuevo: false, reloj.AhoraUtc, ct);
        await auditoria.CambiosAsync(Entidad, id,
            ComparadorAuditoria.Comparar(Auditable(existente), Auditable(tarea, responsable, existente.HechaEn is not null)), ct);
        return id;
    }

    public async Task<Resultado> MarcarAsync(Guid id, bool hecha, CancellationToken ct = default)
    {
        if (await repositorio.TareaAsync(id, ct) is not { } existente)
        {
            return NoExiste();
        }

        if ((existente.HechaEn is not null) == hecha)
        {
            return Resultado.Ok();
        }

        await repositorio.MarcarAsync(id, hecha, usuario.Nombre, reloj.AhoraUtc, ct);
        await auditoria.CambiosAsync(Entidad, id,
            ComparadorAuditoria.Comparar(Auditable(existente), Auditable(existente) with { Estado = hecha ? "Hecho" : "Pendiente" }), ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> EliminarAsync(Guid id, CancellationToken ct = default)
    {
        if (await repositorio.TareaAsync(id, ct) is not { } existente)
        {
            return NoExiste();
        }

        await repositorio.EliminarAsync(id, reloj.AhoraUtc, ct);
        await auditoria.EliminacionAsync(Entidad, id, Auditable(existente), ct);
        return Resultado.Ok();
    }

    /// <summary>
    /// Programa (o quita, con <paramref name="visita"/> nula) la visita del ICA que inspecciona un despacho. Queda en el historial
    /// del embarque. No se programa en un embarque cancelado ni cerrado.
    /// </summary>
    public async Task<Resultado> ProgramarIcaAsync(Guid embarqueId, DateTime? visita, CancellationToken ct = default)
    {
        if (await repositorio.EmbarqueIcaAsync(embarqueId, ct) is not { } e)
        {
            return Error.NoEncontrado("El embarque no existe.");
        }

        if (e.Estado is EstadosEmbarque.Cancelado or EstadosEmbarque.Cerrado)
        {
            return Error.Conflicto($"El embarque {e.Codigo} está {(e.Estado == EstadosEmbarque.Cancelado ? "cancelado" : "cerrado")}: no se programa la visita del ICA.");
        }

        var utc = visita?.ToUniversalTime();
        var hoy = reloj.Hoy;
        if (utc is { } v && (SemanaBodegaCalculo.FechaBogota(v) < hoy.AddDays(-30) || SemanaBodegaCalculo.FechaBogota(v) > hoy.AddYears(1)))
        {
            return Error.Validacion("La visita del ICA debe ser desde hace un mes hasta dentro de un año.");
        }

        if (utc == e.VisitaIca)
        {
            return Resultado.Ok();
        }

        await repositorio.ProgramarIcaAsync(embarqueId, utc, reloj.AhoraUtc, ct);
        await auditoria.CambiosAsync(EmbarqueService.Entidad, embarqueId, [new CambioAuditado("Visita ICA", TextoVisita(e.VisitaIca), TextoVisita(utc))], ct);
        return Resultado.Ok();
    }

    private static string? TextoVisita(DateTime? utc) =>
        utc is { } v ? $"{SemanaBodegaCalculo.FechaBogota(v):dd/MM/yyyy} {SemanaBodegaCalculo.HoraBogota(v)}" : null;

    /// <summary>La semana en PDF horizontal para imprimir y pegar en bodega.</summary>
    public async Task<ArchivoDescarga> PdfAsync(DateOnly? semana, CancellationToken ct = default)
    {
        var s = await SemanaAsync(semana, ct);
        var encabezados = s.Dias.Select(d => d.Fecha.ToString("dddd d", Es).ToUpper(Es)).ToList();
        var secciones = new List<SeccionInforme>
        {
            new SeccionTabla("", encabezados, [[.. s.Dias.Select(d => SemanaBodegaCalculo.TextoDia(d, s))]], [1, 1, 1, 1, 1, 1, 1]),
        };

        if (s.Despachos.Count > 0)
        {
            secciones.Add(new SeccionTabla("Despachos", ["N.º", "SALE", "DESTINO", "CLIENTE", "EMBARQUE", "VUELO", "VISITA ICA", "CAJAS", "PECES"],
                [.. s.Despachos.Select(d => (IReadOnlyList<string>)
                [
                    d.Numero.ToString(Es), d.Fecha?.ToString("ddd dd/MM", Es) ?? "Sin fecha", d.Destino, d.Cliente, d.Codigo, d.Hora ?? "—",
                    d.VisitaIcaFecha is { } f ? $"{f.ToString("ddd dd/MM", Es)} {d.VisitaIcaHora}" : "—",
                    d.Cajas.ToString("N0", Es), d.Peces.ToString("N0", Es),
                ])],
                [1, 2, 3, 4, 2, 2, 3, 2, 2])
            {
                Alineaciones = [Alineacion.Derecha, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda,
                    Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Derecha, Alineacion.Derecha],
                Compacta = true,
            });
        }

        if (s.Llegadas.Count > 0)
        {
            secciones.Add(new SeccionTabla("Llegadas", ["N.º", "LLEGA", "PROCEDENCIA", "PROVEEDOR", "PEDIDO", "ESPECIES", "PECES"],
                [.. s.Llegadas.Select(l => (IReadOnlyList<string>)
                [
                    l.Numero.ToString(Es), l.Fecha is { } f ? $"{f.ToString("ddd dd/MM", Es)}{(l.Atrasada ? " (atrasada)" : "")}" : "Sin fecha",
                    l.Procedencia, l.Proveedor, l.PedidoCodigo, l.Especies.ToString("N0", Es), l.Peces.ToString("N0", Es),
                ])],
                [1, 3, 4, 4, 2, 2, 2])
            {
                Alineaciones = [Alineacion.Derecha, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda,
                    Alineacion.Derecha, Alineacion.Derecha],
                Compacta = true,
            });
        }

        if (s.Pendientes.Count > 0)
        {
            secciones.Add(new SeccionTabla("Pendientes", ["N.º", "DÍA", "PENDIENTE", "RESPONSABLE", "ESTADO"],
                [.. s.Pendientes.Select(p => (IReadOnlyList<string>)
                [
                    p.Numero.ToString(Es), p.Fecha?.ToString("ddd dd/MM", Es) ?? "Por programar",
                    string.IsNullOrWhiteSpace(p.Nota) ? p.Titulo : $"{p.Titulo}\n{p.Nota}", p.ResponsableNombre ?? "—",
                    p.Hecha ? "Hecho" : p.Atrasada ? "Atrasado" : "Pendiente",
                ])],
                [1, 2, 9, 4, 2])
            {
                Alineaciones = [Alineacion.Derecha, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda],
                Compacta = true,
            });
        }

        secciones.Add(new SeccionTexto("", "Alimentar lunes, miércoles y viernes; sifonear martes, jueves y sábado (los carnívoros comen todos los días). "
                                           + "El pre-empaque de cada despacho es el día anterior a su salida."));

        var empresa = await configuracion.DatosEmpresaAsync(ct);
        var modelo = new InformeModelo($"Semana de bodega · {s.Lunes:dd/MM} al {s.Lunes.AddDays(6):dd/MM/yyyy}", null, empresa.RazonSocial,
            usuario.Nombre ?? "", reloj.AhoraUtc, secciones)
        {
            Logo = await servicioConfiguracion.LogoAsync(ct),
            Horizontal = true,
            Cultura = "es-CO",
        };
        return new ArchivoDescarga(generadorPdf.Generar(modelo), $"Semana de bodega {s.Lunes:yyyy-MM-dd}.pdf", "application/pdf");
    }

    private async Task<Resultado<(TareaBodega Tarea, string? Responsable)>> ValidarAsync(
        GuardarTareaBodegaRequest r, TareaBodegaFila? existente, CancellationToken ct)
    {
        var titulo = Limpiar(r.Titulo);
        if (Requerido(titulo, "Pendiente", 200, 2) is { } error)
        {
            return error;
        }

        var nota = Limpiar(r.Nota);
        if (nota is { Length: > 500 })
        {
            return Error.Validacion("La nota admite hasta 500 caracteres.");
        }

        var hoy = reloj.Hoy;
        if (r.Fecha is { } f && (f < hoy.AddYears(-1) || f > hoy.AddYears(1)))
        {
            return Error.Validacion("La fecha debe estar dentro del último año o del próximo.");
        }

        string? responsable = null;
        if (r.ResponsableId is { } rid)
        {
            responsable = (await repositorio.ResponsablesAsync(ct)).FirstOrDefault(u => u.Id == rid)?.Nombre;
            if (responsable is null && rid != existente?.ResponsableId)
            {
                return Error.Validacion("Elige un responsable activo.");
            }

            responsable ??= existente?.ResponsableNombre;
        }

        return (new TareaBodega { Titulo = titulo!, Fecha = r.Fecha, ResponsableId = r.ResponsableId, Nota = nota }, responsable);
    }

    public async Task<Resultado<IReadOnlyList<RegistroAuditoriaLectura>>> HistorialAsync(Guid id, CancellationToken ct = default) =>
        await repositorio.TareaAsync(id, ct) is null ? NoExiste() : Resultado.Ok(await auditoria.HistorialAsync(Entidad, id, ct));

    private static TareaBodegaAuditable Auditable(TareaBodega t, string? responsable, bool hecha) =>
        new(t.Titulo, t.Fecha?.ToString("dd/MM/yyyy", Es) ?? "Por programar", responsable ?? "—", t.Nota ?? "", hecha ? "Hecho" : "Pendiente");

    private static TareaBodegaAuditable Auditable(TareaBodegaFila t) =>
        new(t.Titulo, t.Fecha?.ToString("dd/MM/yyyy", Es) ?? "Por programar", t.ResponsableNombre ?? "—", t.Nota ?? "",
            t.HechaEn is null ? "Pendiente" : "Hecho");

    private static Error NoExiste() => Error.NoEncontrado("El pendiente no existe.");
}

/// <summary>Lo que se audita de un pendiente de bodega (nombres legibles, no ids).</summary>
public sealed record TareaBodegaAuditable(string Pendiente, string Dia, string Responsable, string Nota, string Estado);
