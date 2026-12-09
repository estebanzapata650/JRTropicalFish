using System.Globalization;
using System.Text.RegularExpressions;
using JRTropicalFish.Application.Informes;

namespace JRTropicalFish.Infrastructure.Informes;

/// <summary>
/// Lo que el PDF y el Excel comparten para verse como el libro «PM-COM-VTA. Formatos Comerciales»: la letra (Arial Nova),
/// el azul del nombre de la empresa, las líneas del membrete y la lectura de las cifras que el modelo trae como texto.
/// </summary>
internal static partial class EstiloComercial
{
    /// <summary>
    /// Letra del libro. Arial Nova viene con Office (fuente en la nube) y no está instalada en el servidor: el PDF cae en
    /// Arial (Windows) o Liberation Sans (Linux, mismas medidas que Arial). El Excel la pide por nombre y la abre Office.
    /// </summary>
    public const string Fuente = "Arial Nova";

    public static readonly string[] FuentesRespaldo = ["Arial Nova", "Arial", "Liberation Sans", "Arimo"];

    /// <summary>Azul del nombre de la empresa en el encabezado del libro (&amp;K002060).</summary>
    public const string Azul = "#002060";

    private static readonly CultureInfo Ingles = CultureInfo.GetCultureInfo("en-US");

    [GeneratedRegex(@"^-?(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.(\d+))?$")]
    private static partial Regex Cifra();

    public static bool EnEspanol(InformeModelo informe) =>
        informe.Cultura?.StartsWith("es", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Documento comercial (al cliente): trae los datos de la empresa y lleva el membrete de Gestión Comercial.</summary>
    public static bool EsComercial(InformeModelo informe) => informe.EmpresaDatos is { Count: > 0 };

    /// <summary>Las líneas bajo el nombre de la empresa: el área (documentos comerciales) o el título del informe interno.</summary>
    public static IReadOnlyList<string> LineasMembrete(InformeModelo informe) =>
        EsComercial(informe)
            ? EnEspanol(informe) ? ["Gestión Comercial", "Ventas"] : ["Commercial Management", "Sales Management"]
            : [];

    /// <summary>Fecha y hora de generación en Bogotá (el servidor corre en UTC), como &amp;D &amp;T del libro.</summary>
    public static (string Fecha, string Hora) FechaHora(InformeModelo informe)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(informe.GeneradoEnUtc, DateTimeKind.Utc), Bogota());
        var cultura = EnEspanol(informe) ? CultureInfo.GetCultureInfo("es-CO") : Ingles;
        return (local.ToString("d/MM/yyyy", cultura), local.ToString("h:mm tt", cultura));
    }

    public static string Paginacion(InformeModelo informe) => EnEspanol(informe) || informe.Pie is null ? "Página {0} de {1}" : "Page {0} of {1}";

    /// <summary>
    /// Lee una cifra escrita por el modelo ("1,250.50", o "1.250,50" en español). Devuelve el número y cuántos decimales
    /// traía; nulo si no es una cifra (texto, porcentaje, código con ceros a la izquierda o número de documento largo).
    /// </summary>
    public static (decimal Numero, int Decimales)? LeerCifra(string? texto, bool espanol)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        // En español (2.000,50) se intercambian los separadores para leerlo como en inglés (2,000.50).
        var ingles = espanol ? new string(texto.Select(ch => ch switch { '.' => ',', ',' => '.', _ => ch }).ToArray()) : texto;
        var m = Cifra().Match(ingles);
        var digitos = texto.Count(char.IsDigit);
        var ceroInicial = ingles.TrimStart('-') is { Length: > 1 } s && s[0] == '0' && s[1] != '.';
        if (m.Success && digitos <= 12 && !ceroInicial
            && decimal.TryParse(ingles, NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, Ingles, out var numero))
        {
            return (numero, m.Groups[1].Success ? m.Groups[1].Value.Length : 0);
        }

        return null;
    }

    private static TimeZoneInfo Bogota()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("Bogota", TimeSpan.FromHours(-5), "Bogota", "Bogota");
        }
    }
}
