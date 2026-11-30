namespace JRTropicalFish.Application.Informes;

/// <summary>
/// Una hoja de Excel con un título, líneas de encabezado y una tabla. Lo usa el listado de disponibilidad que se le envía al
/// cliente; la librería (ClosedXML) solo vive en Infrastructure.
/// </summary>
public interface IGeneradorTablaExcel
{
    /// <param name="filas">Cada celda: texto, número (<c>int</c>/<c>decimal</c>) o nulo.</param>
    byte[] Generar(string hoja, string titulo, IReadOnlyList<string> encabezado, IReadOnlyList<string> columnas, IReadOnlyList<IReadOnlyList<object?>> filas);
}
