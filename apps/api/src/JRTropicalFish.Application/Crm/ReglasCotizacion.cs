using JRTropicalFish.Domain.Crm;

namespace JRTropicalFish.Application.Crm;

/// <summary>
/// Reglas de la cotización (C# puro). Solo el borrador se edita; enviar reemplaza la versión enviada anterior; aprobar
/// exige una versión con especies y crea la venta. El precio que falta se toma de la lista de la cotización.
/// </summary>
public static class ReglasCotizacion
{
    public const int MaximoLineas = 400;

    public static bool Editable(string estado) => estado == EstadosCotizacion.Borrador;

    /// <summary>Desde qué estados se llega a cada uno (además del borrador, que nace al crear).</summary>
    public static bool TransicionValida(string actual, string nuevo) => (actual, nuevo) switch
    {
        (EstadosCotizacion.Borrador, EstadosCotizacion.Enviada) => true,
        (EstadosCotizacion.Enviada, EstadosCotizacion.Enviada) => true,
        (EstadosCotizacion.Borrador or EstadosCotizacion.Enviada, EstadosCotizacion.Aprobada) => true,
        (EstadosCotizacion.Borrador or EstadosCotizacion.Enviada, EstadosCotizacion.Rechazada) => true,
        _ => false,
    };

    /// <summary>
    /// Líneas limpias: una por especie, cantidad positiva y precio (el escrito o el de la lista). Devuelve el error o las
    /// líneas en el orden en que llegaron.
    /// </summary>
    public static (IReadOnlyList<(Guid ProductoId, int Cantidad, decimal Precio, string? Nota)> Lineas, string? Error) Lineas(
        IReadOnlyList<LineaCotizacionRequest>? lineas, IReadOnlySet<Guid> productosActivos, IReadOnlyDictionary<Guid, decimal> preciosLista)
    {
        var entrada = lineas ?? [];
        if (entrada.Count > MaximoLineas)
        {
            return ([], $"Una cotización lleva hasta {MaximoLineas} especies.");
        }

        if (entrada.GroupBy(l => l.ProductoId).Any(g => g.Count() > 1))
        {
            return ([], "Una especie aparece dos veces: deja una sola línea con la cantidad total.");
        }

        var limpias = new List<(Guid, int, decimal, string?)>();
        foreach (var l in entrada)
        {
            if (!productosActivos.Contains(l.ProductoId))
            {
                return ([], "Hay una especie que no existe o está inactiva.");
            }

            if (l.Cantidad is <= 0 or > 1_000_000)
            {
                return ([], "Las cantidades van de 1 a 1.000.000.");
            }

            if (l.Precio is < 0 or > 1_000_000_000)
            {
                return ([], "Un precio no es válido.");
            }

            var precio = l.Precio ?? preciosLista.GetValueOrDefault(l.ProductoId);
            var nota = string.IsNullOrWhiteSpace(l.Nota) ? null : l.Nota.Trim();
            if (nota is { Length: > 300 })
            {
                return ([], "La nota de una línea va hasta 300 caracteres.");
            }

            limpias.Add((l.ProductoId, l.Cantidad, precio, nota));
        }

        return (limpias, null);
    }

    /// <summary>Para aprobar o enviar: debe tener especies y ninguna en precio 0 (se le estaría regalando).</summary>
    public static string? ValidarParaEnviar(IReadOnlyList<CotizacionLineaFila> lineas) =>
        lineas.Count == 0
            ? "La cotización no tiene especies."
            : lineas.FirstOrDefault(l => l.Precio <= 0) is { } sinPrecio
                ? $"{sinPrecio.ProductoCodigo} no tiene precio: escríbelo o cárgalo en la lista de precios."
                : null;

    public static decimal Total(IEnumerable<CotizacionLineaFila> lineas) => lineas.Sum(l => l.Total);
}
