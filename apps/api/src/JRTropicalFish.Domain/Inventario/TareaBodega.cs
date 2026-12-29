using JRTropicalFish.Domain.Comun;

namespace JRTropicalFish.Domain.Inventario;

/// <summary>
/// Pendiente de bodega de la semana (lavar acuarios, arreglar una zona, cotizar piscinas, reunión…): la lista roja del
/// tablero de bodega. Sin cliente, a diferencia de las tareas del CRM. Sin fecha = pendiente por programar.
/// </summary>
public class TareaBodega : EntidadBase
{
    public required string Titulo { get; set; }

    /// <summary>Día en que se va a hacer. Nulo = por programar.</summary>
    public DateOnly? Fecha { get; set; }

    public Guid? ResponsableId { get; set; }

    public string? Nota { get; set; }

    public DateTime? HechaEn { get; set; }

    public string? HechaPor { get; set; }

    public DateTime? EliminadoEn { get; set; }
}
