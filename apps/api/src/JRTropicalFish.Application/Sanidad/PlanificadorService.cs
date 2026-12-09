using System.Globalization;
using JRTropicalFish.Application.Abstractions;
using JRTropicalFish.Application.Crm;
using JRTropicalFish.Application.Exportaciones;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Application.Sanidad;

/// <summary>
/// Planificador semanal de sanidad: acuarios × lunes a domingo con alimentación, ayunos (llegada, tratamiento y 48 h antes
/// de cada vuelo), medicación, cambios de agua y retiros. Solo lectura: todo sale de <see cref="PlanificadorSanidad"/>.
/// Se planea desde la semana actual hasta <see cref="SemanasAdelante"/> semanas después.
/// </summary>
public class PlanificadorService(
    ISanidadRepository repositorio,
    ISanidadMaestrosRepository maestros,
    ITablerosInventarioRepository tableros,
    IConfiguracionExportacionRepository configuracion,
    ConfiguracionExportacionService servicioConfiguracion,
    IGeneradorInformePdf generadorPdf,
    IGeneradorInformeExcel generadorExcel,
    IUsuarioActual usuario,
    IReloj reloj)
{
    public const int SemanasAdelante = 4;
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-CO");

    public async Task<PlanSemanal> SemanaAsync(DateOnly? semana, CancellationToken ct = default)
    {
        var hoy = reloj.Hoy;
        var actual = PlanificadorSanidad.Lunes(hoy);
        var lunes = PlanificadorSanidad.Lunes(semana ?? hoy);
        lunes = lunes < actual ? actual : lunes > actual.AddDays(7 * SemanasAdelante) ? actual.AddDays(7 * SemanasAdelante) : lunes;

        return PlanificadorSanidad.Calcular(
            lunes, hoy, reloj.AhoraUtc,
            (await maestros.ParametrosAsync(ct)).HorasAyunoVuelo,
            await repositorio.AcuariosAsync(ct),
            await repositorio.ExistenciasAsync(ct),
            await repositorio.TratamientosVigentesAsync(hoy, ct),
            await repositorio.AplicacionesAsync(null, lunes, lunes.AddDays(6), ct),
            await repositorio.ReservasAsync(ct),
            await tableros.ComprasPendientesAsync(ct),
            await maestros.DietasAsync(ct),
            await maestros.PlanesFortalecimientoAsync(ct),
            await repositorio.RegistrosFortalecimientoAsync(lunes, lunes.AddDays(6), ct));
    }

    /// <summary>La semana en PDF (horizontal) o Excel, con el formato comercial. Opcional: solo un responsable.</summary>
    public async Task<ArchivoDescarga> ArchivoAsync(DateOnly? semana, Guid? responsableId, bool excel, CancellationToken ct = default)
    {
        var plan = await SemanaAsync(semana, ct);
        var acuarios = plan.Acuarios.Where(a => responsableId is null || a.ResponsableId == responsableId).ToList();
        var dias = Enumerable.Range(0, 7).Select(plan.Lunes.AddDays).ToList();
        var encabezados = new List<string> { "ACUARIO" };
        encabezados.AddRange(dias.Select(d => d.ToString("ddd d", Es).TrimEnd('.').ToUpper(Es)));

        var filas = acuarios
            .Select(a => (IReadOnlyList<string>)
            [
                $"{a.Codigo}\n{a.Peces.ToString("N0", Es)} {(a.Peces == 1 ? "pez" : "peces")}"
                + $"{(a.Zona is { } z ? $"\nZona {z}" : "")}{(a.Factor is { } f ? $" · x{f.ToString("0.#", Es)}" : "")}"
                + $"{(a.ResponsableNombre is { } r ? $"\n{r}" : "")}",
                .. a.Dias.Select(PlanificadorSanidad.TextoCelda),
            ])
            .ToList();

        var secciones = new List<SeccionInforme>
        {
            new SeccionTabla("", encabezados, filas, [5, 7, 7, 7, 7, 7, 7, 7]) { Compacta = true },
        };
        if (plan.PorLlegar.Count > 0)
        {
            secciones.Add(new SeccionTabla("Por llegar (esta semana y la siguiente)", ["FECHA ESTIMADA", "PROCEDENCIA", "PEDIDO", "PROVEEDOR", "PECES", "ESPECIES"],
                [.. plan.PorLlegar.Select(l => (IReadOnlyList<string>)
                [
                    l.Fecha?.ToString("dd/MM/yyyy", Es) ?? "Sin fecha", l.Procedencia, l.PedidoCodigo, l.Proveedor, l.Peces.ToString("N0", Es),
                    string.Join(", ", l.Lineas.Take(6).Select(x => $"{x.ProductoCodigo} {x.NombreCientifico} ({x.Peces.ToString("N0", Es)})"))
                        + (l.Lineas.Count > 6 ? "…" : ""),
                ])],
                [3, 3, 3, 4, 2, 11])
            {
                Alineaciones = [Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Izquierda, Alineacion.Derecha, Alineacion.Izquierda],
                Compacta = true,
            });
        }

        if (plan.Avisos.Count > 0)
        {
            secciones.Add(new SeccionTexto("Avisos", string.Join("\n", plan.Avisos)));
        }

        secciones.Add(new SeccionTexto("", $"Ayuno pre-vuelo: {plan.HorasAyuno} h como mínimo; más en las zonas que lo piden. "
                                           + "x = medidas del kit (1 medida = 50 L). Dosis y protocolos según lo aprobado por el veterinario."));

        var empresa = await configuracion.DatosEmpresaAsync(ct);
        var titulo = $"Planificador semanal · {plan.Lunes:dd/MM} al {plan.Lunes.AddDays(6):dd/MM/yyyy}";
        var subtitulo = responsableId is null ? "Todos los acuarios" : $"Responsable: {acuarios.FirstOrDefault()?.ResponsableNombre ?? "—"}";
        var modelo = new InformeModelo(titulo, subtitulo, empresa.RazonSocial, usuario.Nombre ?? "", reloj.AhoraUtc, secciones)
        {
            Logo = await servicioConfiguracion.LogoAsync(ct),
            Horizontal = true,
            Cultura = "es-CO",
        };

        var nombre = $"Planificador {plan.Lunes:yyyy-MM-dd}";
        return excel
            ? new ArchivoDescarga(generadorExcel.Generar(modelo), $"{nombre}.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
            : new ArchivoDescarga(generadorPdf.Generar(modelo), $"{nombre}.pdf", "application/pdf");
    }
}
