namespace JRTropicalFish.Application.Maestros;

/// <param name="Clave">Identificador en la URL (<c>/api/v1/maestros/{clave}</c>) y en la auditoría.</param>
/// <param name="Tabla">Tabla en Postgres. Debe estar también en la lista blanca de <c>fn_maestro_tabla</c>.</param>
public record DefinicionMaestro(string Clave, string Tabla, string Nombre, string NombreSingular, string Descripcion);

/// <summary>
/// Los maestros que existen. Es la <b>lista blanca</b> de tablas: la clave que llega en la URL se
/// busca aquí y nunca se usa como nombre de tabla directamente. Las funciones PL/pgSQL genéricas
/// (<c>fn_maestro_*</c>, <c>sp_maestro_*</c>) vuelven a validar la tabla contra su propia lista.
///
/// <para>
/// Agregar un maestro: entidad en <c>Domain/Maestros</c> (hereda <c>CatalogoSimple</c>), DbSet y
/// <c>ConfigurarCatalogo</c> en <c>AppDbContext</c>, migración (tabla + recrear <c>fn_maestro_tabla</c>
/// con la tabla nueva + sembrado si aplica) y una entrada aquí. El web no cambia.
/// </para>
/// </summary>
public static class RegistroMaestros
{
    public const string TiposIdentificacion = "tipos-identificacion";
    public const string Cargos = "cargos";
    public const string Areas = "areas";
    public const string TiposContrato = "tipos-contrato";
    public const string GruposProducto = "grupos-producto";
    public const string Cuencas = "cuencas";
    public const string Aerolineas = "aerolineas";
    public const string AgentesCarga = "agentes-carga";
    public const string Aeropuertos = "aeropuertos";
    public const string CausasMortalidad = "causas-mortalidad";
    public const string ConceptosCosto = "conceptos-costo";
    public const string TiposDocumento = "tipos-documento";
    public const string MotivosReclamo = "motivos-reclamo";

    public static readonly IReadOnlyList<DefinicionMaestro> Todos =
    [
        new(TiposIdentificacion, "tipos_identificacion", "Tipos de identificación", "tipo de identificación",
            "Documentos de identidad de las personas: cédula, pasaporte…"),
        new(Cargos, "cargos", "Cargos", "cargo", "Cargos que ocupan los empleados."),
        new(Areas, "areas", "Áreas", "área", "Áreas o dependencias de la empresa."),
        new(TiposContrato, "tipos_contrato", "Tipos de contrato", "tipo de contrato", "Modalidades de contrato laboral."),
        new(GruposProducto, "grupos_producto", "Grupos de producto", "grupo de producto",
            "Agrupan el catálogo. El código es el prefijo del código de producto (AP, CO, TE…)."),
        new(Cuencas, "cuencas", "Cuencas", "cuenca", "Cuenca de origen de los centros de acopio (Orinoco, Amazonas…)."),
        new(Aerolineas, "aerolineas", "Aerolíneas", "aerolínea", "Aerolíneas de los despachos. Código IATA de 2 letras (QR, AV, LH…)."),
        new(AgentesCarga, "agentes_carga", "Agentes de carga", "agente de carga", "Agencias de carga que cotizan y gestionan el flete aéreo."),
        new(Aeropuertos, "aeropuertos", "Aeropuertos", "aeropuerto", "Aeropuertos de destino u origen. Código IATA de 3 letras (HKG, NRT…)."),
        new(CausasMortalidad, "causas_mortalidad", "Causas de mortalidad", "causa de mortalidad",
            "Por qué murieron los peces, en bodega o en el vuelo (DOA)."),
        new(ConceptosCosto, "conceptos_costo", "Conceptos de costo", "concepto de costo",
            "Costos de una compra o importación: flete, nacionalización, certificados…"),
        new(TiposDocumento, "tipos_documento", "Tipos de documento", "tipo de documento",
            "Documentos de comercio exterior: proforma, VUCE, DEX, CITES, guía aérea…"),
        new(MotivosReclamo, "motivos_reclamo", "Motivos de reclamo", "motivo de reclamo",
            "Por qué el cliente pide un ajuste de precio en la nota crédito (talla, calidad, color…). Sale en la nota crédito: en español e inglés."),
    ];

    public static DefinicionMaestro? Buscar(string? clave) =>
        Todos.FirstOrDefault(m => string.Equals(m.Clave, clave, StringComparison.Ordinal));

    public static DefinicionMaestro Obtener(string clave) =>
        Buscar(clave) ?? throw new ArgumentException($"Maestro no registrado: {clave}", nameof(clave));
}
