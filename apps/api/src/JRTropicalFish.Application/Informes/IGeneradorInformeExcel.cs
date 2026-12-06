namespace JRTropicalFish.Application.Informes;

/// <summary>
/// El mismo <see cref="InformeModelo"/> del PDF, en Excel, con el formato de la proforma del libro «Formatos Comerciales»:
/// logo y razón social arriba, el título del documento a la derecha, datos del cliente y tablas con encabezado azul, bordes
/// y las cifras como números (para poder sumar y filtrar). Así cada documento del embarque sale en PDF y en Excel sin
/// escribir dos veces su contenido. ClosedXML solo vive en Infrastructure.
/// </summary>
public interface IGeneradorInformeExcel
{
    byte[] Generar(InformeModelo informe);
}
