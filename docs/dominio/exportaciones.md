# Exportaciones: documentos comerciales del despacho

> Estado: **implementado** (2026-11-21) para los documentos comerciales. Reemplaza el libro
> **«PM-COM-VTA. Formatos Comerciales V5.0»** (`docs/excelBD/`) con sus fórmulas, probado contra un despacho
> real: la factura **12186 a Kamihata Tokyo** (6.174 peces, USD 8.033,05; DOA USD 335,22).
> Los documentos para autoridades quedan **pendientes de revisión con gerencia** (ver al final).

## Qué es un embarque

El **embarque** (`EXP-001`) es el despacho documental de **una venta de exportación del CRM**. Nace desde la
venta (ícono de avión en Ventas o «Nuevo embarque») y hereda cliente, comercial, aerolínea y AWB. Del
cliente toma su lista de precios (por defecto `STANDARD`), descuento y formato de factura; de Configuración,
una copia de las tarifas de flete y de los cargos (editables en el embarque).

Sus **especies** se sincronizan con el **pedido de cliente** de la venta (lo crea si no existe): así bodega
hace el picking y el despacho de stock contra las mismas líneas (ver [`inventario.md`](inventario.md)).

## Pasos y documentos

| Paso | Qué se hace | Documento (PDF) |
|---|---|---|
| 1 Pedido y preinvoice | Especies, cantidad, precio (vacío = lista), fracción de caja y empaque; despacho (vuelo, AWB, destino); cajas estimadas; certificados y cargos | **Preinvoice** (n.º año-día, como el Excel: `2026-240`), con anticipo y datos bancarios |
| 2 Flete | Tarifas del embarque y desglose | **Estimated freight costs** |
| 3 Orden de cargue | **La arma bodega a mano** (2026-12-03): el pedido con sus adiciones; por especie, su estado de inventario (reservado, parcial, disponible, en camino, por ubicar, enfermo o en tratamiento, sin stock), la **reserva de acuarios** desde ahí (2026-12-04), caja n.º ("4 - 7"), cajas, empaque (tipo de bolsa de Configuración), cant/bolsa ("500 - 600") y notas, en el orden de carga. Los acuarios salen de las reservas. Editable con la preinvoice aprobada hasta facturar (`exportaciones:empacar` o `gestionar`); no cambia precios ni cantidades; queda en el historial | **Orden de cargue** (español, horizontal, sin código AUNAP como el formato del Excel) |
| 4 Empaque | Bodega registra caja por caja: especie, tipo de bolsa, bolsas × peces | **Packing list** |
| 5 Factura | Cajas reales por tipo, valor real del AWB; **emitir** | **Invoice** (formato JRCH o V2 según el cliente) |
| 6 DOA y nota crédito | Muertos que reporta el cliente por fila: DOA + ADD + FINAL | **Credit note** (`12187-01`) |
| 8 Balance | Los **pagos de la venta** (abonos y saldo a favor entre pedidos), registrados ahí mismo o en Ventas → «Pagos» (2026-12-08) | **Balance** (factura − nota crédito − cada abono ± crédito entre pedidos) |

Cada documento se ve, se descarga o **se envía por correo** al cliente (PDF adjunto; queda registro). Con el
proveedor de correo `Disco` (desarrollo) el correo y el PDF se guardan en disco, no salen a internet.

**En Excel** (2026-12-05): cada paso tiene, junto a «PDF», un botón «Excel» con el mismo documento
(`GET /embarques/{id}/documentos/{tipo}/excel`) en el formato de la proforma: logo y razón social, título a la derecha,
bloques del cliente y del documento, tablas con encabezado azul y bordes, y las cifras como números (`GeneradorInformeExcel`
arma el mismo `InformeModelo` del PDF; `InformeModelo.Cultura = "es-CO"` en la orden de cargue para leer `2.000` como
dos mil). La factura emitida se arma de nuevo con los datos del embarque: el PDF guardado sigue siendo el oficial. La
proforma de la VUCE conserva su propio Excel (valor unitario en blanco).

También **por WhatsApp**: el diálogo «Enviar» descarga el PDF y abre `wa.me` con el número del cliente y un mensaje en
inglés. WhatsApp no recibe adjuntos por enlace, así que el comercial arrastra el PDF al chat. El envío queda registrado
con el proveedor «WhatsApp» y sin confirmación de entrega. Adjuntarlo de forma automática exigiría la API de WhatsApp
Business de Meta, que es de pago y requiere verificación.

El número sale de la ficha del cliente. Los importados del Excel vienen como `indicativo-número-extensión`
(`66-089504912-0`): se toma el indicativo y el número sin ceros iniciales, y se ignora la extensión (`numeroWhatsapp`
en `lib/crm.ts`). El diálogo muestra el número con el que se abrirá el chat.

En la ficha, **Factura** y **Saldo** muestran «—» (pendiente del empaque) hasta que hay empaque real: antes solo sumarían
los cargos. Las especies de la preinvoice muestran su **código AUNAP** (o «Sin código AUNAP»); ahí se ve qué número va en la VUCE.

## Cálculos (`Application/Exportaciones/ReglasEmbarque.cs`, mismas fórmulas del Excel)

- **Preinvoice** = Σ cantidad × precio − descuento % + cajas × precio del tipo + heat packs (uno por piso de
  caja) × precio + certificados y cargos + AWB estimado. **Anticipo** = 50 % del valor de los peces + 100 % del AWB.
- **Flete** (hoja *Est. Freight Costs*): kg = Σ cajas × kg/caja; cargo por peso = kg × (tarifa cliente + fuel
  + JP fee); VSC = kg × tarifa con mínimo; DBC % sobre el cargo por peso; DF % sobre el due agent; + due agent
  + due carrier.
- **Orden de cargue**: manual (`embarque_cargue`, `ReglasEmbarque.OrdenCargueManual`). Lo que bodega no ha tocado parte
  de la fracción de caja y la nota de la preinvoice y de la bolsa del estándar de empaque; lo guardado manda. El
  **empaque** es un tipo de bolsa (`tipos_bolsa`, Exportaciones → Configuración): un tipo nuevo aparece en la lista. Los
  **acuarios** no se escriben: salen de las reservas de despacho del pedido («A-12: 30 · A-14: 20») y así van al PDF.
  - **Inventario a la vista** (`GET embarques/{id}/orden-cargue/disponibilidad`, `exportaciones:leer` + `inventario:leer`):
    por especie, sus acuarios con lo sano libre (sano − reservado a otros pedidos), lo enfermo, lo de acuarios en
    tratamiento o retiro (`fn_acuario_liberacion`), lo por ubicar y lo que viene en pedidos a proveedor pendientes
    (`fn_cargue_disponibilidad`, `fn_cargue_en_camino`). `ReglasEmbarque.EstadoCargue` da el estado.
  - **Reservar** usa las mismas reservas de despacho del picking (`PUT sanidad/reservas`, `pedidos:despachar`, pedido
    confirmado o en preparación): validan stock libre (`JR002`), cantidad del pedido (`JR003`) y tratamiento (`JR004`),
    cuentan para el ayuno antes del vuelo y el despacho las consume. No mueven stock.
  - El cálculo por fracciones (caja inicio = ⌊anterior⌋ + 1, fin = ⌈acumulado⌉) queda solo como estimado de cajas de la
    preinvoice.
- **Factura**: por fila del empaque real (bolsas × peces × precio); descuento; cajas reales con heat packs;
  cargos; AWB real (o el estimado mientras no exista).
- **Nota crédito**: (DOA + ADD + FINAL) × precio, agrupado por especie, **más los ajustes por reclamo**, menos el descuento.
  - **Ajuste por reclamo**: el cliente recibió los peces pero no eran lo esperado (talla, calidad, color…) y se acordó un
    precio menor. Se registra en el paso «DOA y nota crédito» (solo con la factura emitida): especie y precio facturado,
    peces, **precio acordado por pez** (menor al facturado) y **motivo** del maestro *Motivos de reclamo* (TALLA, CALIDAD,
    COLOR, ESPECIE, OTRO), con nota opcional. Crédito = peces × (facturado − acordado). La factura no cambia.
  - Un pez no puede estar a la vez en DOA y en reclamo: por especie × precio, DOA + reclamos ≤ enviados.
  - El PDF muestra la tabla DOA, la tabla *Price adjustments (claims)* y el total; el CRM y la torre de vuelos se actualizan.

## Reglas

- Estados: `borrador → preinvoice_enviada → confirmado → empacado → facturado → cerrado`; `cancelado` antes
  de facturar. Enviar la preinvoice al cliente la deja «enviada». «Facturado» solo lo pone la emisión.
- **Lo aprobado no se modifica** (2026-12-01). Los documentos de la operación son la preinvoice/cotización y la
  factura; la proforma es un trámite y no bloquea nada.
  - **Cotización aprobada**: solo lectura. Se puede ver, descargar y **reenviar** por correo, sin cambiar de estado; el
    reenvío queda en el historial.
  - **Preinvoice del embarque aprobada** (desde «confirmado»): las especies, cantidades, precios, la lista y el descuento
    no cambian (`ReglasEmbarque.PreinvoiceAprobada`; la API responde 409). El despacho, los cargos y las cajas sí se
    editan.
  - **Adiciones** (2026-12-02): lo que el cliente pide después de aprobar la preinvoice se registra en «5 Empaque →
    Adiciones», con especie, peces, precio y motivo (obligatorio).
    - **Precio**: vacío toma el de la preinvoice para esa especie o, si es nueva, el de la lista.
    - **Cuándo**: solo con el embarque en confirmado o empacado (`ReglasEmbarque.AdmiteAdiciones`).
    - **Qué cambia**: la preinvoice no cambia. El **pedido de cliente** suma preinvoice + adiciones
      (`ReglasEmbarque.LineasConAdiciones`) para que bodega las aliste y despache desde inventario. La adición llega a
      la **factura** por el empaque.
    - **Quitar una adición**: también la saca del pedido; no se puede si ya se despachó.
    - **Datos**: tabla `embarque_adiciones`, con quién registró la adición y el historial del embarque.
  - **Pedido de cliente**: a mano solo se edita en borrador. Si tiene embarque, sus especies salen del embarque, que lo
    sincroniza aunque esté confirmado o en preparación (así llegan las adiciones durante el picking).
  - **De bodega a exportaciones**: el embarque existe desde que se aprueba la cotización. El detalle trae el pedido con lo
    despachado (`PedidoDelEmbarque`).
    - La franja muestra «Bodega: pedido PC-… (estado): N de M peces despachados». Con el pedido despachado y el embarque
      confirmado, avisa que hay que registrar el empaque.
    - La lista de embarques muestra «Bodega N/M».
    - «5 Empaque → **Desde lo despachado**» propone el empaque. Usa los peces por bolsa del estándar de empaque o del
      catálogo, más una bolsa con el resto, y la caja de la orden de cargue (`empaqueDesdeDespacho`).
    - «5 Empaque → **Desde la orden de cargue**» propone el empaque con lo que bodega anotó en la orden: primera caja,
      tipo de bolsa y peces por bolsa (un rango usa el mayor; bolsas llenas + una con el resto), con el precio de la
      preinvoice y el de cada adición (`empaqueDesdeCargue`). El empaque sigue siendo manual: es solo la propuesta.
  - **Comparación**: «Frente a la preinvoice aprobada» (Empaque y Factura) muestra, por especie, la preinvoice, la
    adición, lo despachado y lo empacado. Marca «+N sin registrar», «Faltan N» o «El empaque no coincide con lo
    despachado».
  - **Reabrir con motivo**: volver a un paso anterior exige un motivo de 5 a 500 caracteres, que queda en el historial
    (`EsReapertura`, `ReglasPedido.ValidarMotivo`). Aplica a «Reabrir preinvoice» (confirmado → preinvoice enviada),
    «Reabrir empaque», «Volver a borrador» y, en el pedido, «Reabrir para corregir» (confirmado → borrador).
  - **Dónde vas**: el embarque muestra una franja con cuatro etapas (Preinvoice → Aprobada: trámites y empaque →
    Factura → DOA y balance) y qué hay que hacer en la etapa actual.
- **Emitir factura** exige estar empacado, AWB y su valor, y cajas reales. Asigna el siguiente número (consecutivo
  `FACT`, arrancó en 12187 para seguir el Excel), guarda el PDF en el almacén y **no cambia más**: después solo
  se editan las notas, el DOA y los reclamos (los pagos van en el balance).
- La factura actualiza la **venta** (total USD, cajas, aerolínea, AWB) y su **tracking** (n.º de factura, FOB =
  peces − descuento, flete = AWB, cajas). El DOA actualiza el tracking (DOA = nota crédito, n.º de nota crédito).
- Un comercial sin `crm:ver-todo` solo ve sus embarques.

## Configuración (`/exportaciones/configuracion`)

Datos de la empresa (encabezado), **logo** (PNG/JPG), datos bancarios y firma; tarifas de flete por defecto;
tipos de caja (precio, kg, pisos, costo de materiales); tipos de bolsa (porción de caja, costo); precios de
certificados, airport fee y heat pack. Sembrados con la hoja *Parametros*; **los datos bancarios y la firma se
llenan aquí** (no se sembraron). Los datos de exportación de cada cliente (dirección, EORI, formato de factura,
lista y descuento) se editan desde el embarque («Datos del cliente»).

## Permisos

| Permiso | Qué permite |
|---|---|
| `exportaciones:leer` | Ver embarques y descargar documentos |
| `exportaciones:gestionar` | Preinvoice, flete, factura, DOA, balance, estados y envío de documentos |
| `exportaciones:empacar` | Registrar el empaque y marcar «empacado» (bodega) |
| `exportaciones:configurar` | Configuración de exportaciones |

Plantillas: Comercial leer + gestionar; Bodega leer + empacar; Operativo leer + gestionar + empacar; Consulta leer.

## AUNAP y documentos para autoridades

- **Listado AUNAP** (Resolución 1924 de 2015, 598 especies; `docs/excelBD/Listado de la Aunap.xlsx`):
  `npm run aunap:importar -- "<archivo>"`. El listado trae cuatro grupos de códigos: 1–522, 600–611,
  700–739 y 1*–24*. Se importan todos tal cual, porque **falta confirmar qué implica cada grupo**.
- **Código AUNAP de cada producto** (Exportaciones → AUNAP): el enlace automático solo se hace cuando el
  nombre científico es idéntico; así quedaron 411 de 794 productos. Los sinónimos taxonómicos se enlazan a mano,
  por ejemplo *Ariopsis seemanni* = *Sciades seemanni* (365). **Nunca se enlaza una especie con otra distinta.**
  Un producto sin código no se puede declarar ni exportar. Al guardar las especies de un embarque, el sistema
  avisa cuáles están en ese caso.
- **Entradas genéricas «sp.»** (2026-12-03): la resolución trae códigos por género para especies sin describir
  (336 *Panaque sp.*, 332 *Leporacanthicus sp.*, 475/476 *Crenicichla sp. 1/2*…). Un producto sin describir (sp., cf.,
  número L) se puede enlazar con la de su género: al cliente se le factura «Panaque sp. L191» y a la AUNAP se declara
  «Panaque sp. (336)», el mismo pez. **No vale para otra especie ya descrita del mismo género.** Donde hay «sp. 1, sp. 2…»,
  la AUNAP confirma cuál corresponde. El sistema **sugiere** (`sugerenciasAunap` en `web/src/lib/exportaciones.ts`) solo la
  misma especie, tolerando la terminación -i/-ii, o la «sp.» del género si el producto no está descrito; la persona
  confirma. Filtro «Sin código, con sugerencia» en Exportaciones → AUNAP (40 productos al 2026-12-03).
- **Paso «2 Trámites» del embarque**, en el orden del despacho:
  1. **Proforma.** La preinvoice es la cotización al cliente. Cuando la aprueba (embarque *confirmado*), se genera
     la proforma, con consecutivo propio `PRO-001` y fecha. Es la base de la VUCE y sale de las especies y
     cantidades reales del pedido. No se genera antes de confirmar (409), y su PDF exige que esté generada.
     En pantalla se ve **lo que llevará la proforma** (código, nombres de la lista, cantidad, valor unitario promedio y
     total por especie AUNAP; `ResumenAunap.Proforma`). Los productos sin código aparecen aparte, con «Asignar código»
     (permiso `exportaciones:configurar`), que enlaza el producto del catálogo. Precios y cantidades no se editan aquí: se
     reabre la preinvoice con el motivo, para que preinvoice, proforma y factura digan lo mismo.
     **Excel de la proforma** (botón «Excel», `GET /embarques/{id}/aunap/proforma/excel`): la proforma es un documento
     provisional para pedir la autorización en la VUCE. El valor real aún no se conoce: el DEX se hace después, con las
     cantidades autorizadas en la VUCE y las divisas que envía el cliente, neto de los muertos que reporta. Por eso el Excel
     lleva las especies (código y nombres de la lista) y las cantidades reales, y el **valor unitario en blanco** para que
     lo diligencie la persona encargada. El total es una fórmula.
  2. **VUCE.** Todo despacho tiene una: n.º de trámite TM, fecha de solicitud, fecha de aprobación y cantidad
     aprobada por especie, con un botón para copiar lo pedido. La comparación por especie muestra pedido, aprobado y
     empacado. Estados: sin VUCE, no autorizada, excede o dentro.
  3. **DEX y factura DIAN** (la factura electrónica de Siigo, por ejemplo JRE437; no es la factura comercial 12187…).
  4. **CITES** (n.º y fecha): solo cuando el despacho lleva rayas (*Potamotrygon*, *Paratrygon*), reconocidas por el nombre
     científico, porque el grupo PT también trae lenguados. Si no lleva rayas, la sección dice «No aplica». El informe
     mensual avisa si van rayas sin CITES.
  5. **Aeropuerto y aduana:** packing list y custom invoice. El **ICA** queda para una fase posterior.

  Se guarda en `embarque_permisos_aunap` (`numero` = TM, `fecha` = aprobación) y todo cambio queda en la
  auditoría.
- **Documentos** (PDF):

  | Documento | De dónde sale |
  |---|---|
  | **Proforma** (`PRO-…`) | Las especies y cantidades del pedido, con los precios de la preinvoice |
  | **Packing list de aduana y aeropuerto** | El empaque real, caja por caja |
  | **Custom invoice** | La factura real agrupada por especie AUNAP, con los mismos totales que la factura comercial |

  Todos usan el código y el nombre de la resolución.
- **Regla (`ReglasAunap`)**: lo declarado sale de lo real. Nunca hay factores, especies sustituidas ni
  cantidades o valores distintos a los del pedido, el empaque o la factura. Si alguna especie no tiene código,
  el documento no se genera.

## Empaque (`/exportaciones/empaque`)

- **Estándar por producto** (especie y talla):
  - tipo de bolsa (los 14 de la macro comercial) y peces por bolsa (mínimo y máximo);
  - litros de agua (vacío = los del tipo de bolsa);
  - aditivos del agua y notas para bodega;
  - «revisado con el equipo».

  Sin estándar se usan los peces por bolsa del catálogo.
- **Aditivos:** los medicamentos de los reportes AQUAVET que se dosifican por volumen (12; el mebendazol va en el
  alimento y no aplica). La dosis es la de la ficha del medicamento **por litro de agua**:
  cantidad = dosis ÷ base (L) × litros de la bolsa × bolsas.
- **Costos** (pestaña Costos): heat pack (1.470 COP de la hoja Parametros), oxígeno por bolsa, litros de agua por tipo de
  bolsa y costo por unidad de cada aditivo. Las cajas y las bolsas siguen en Configuración. Ningún costo se inventa: lo
  vacío queda «por definir».
- **Costo de empaque del despacho** (paso Empaque del embarque): sale del empaque real:
  - cajas reales × costo de materiales;
  - bolsas × costo de cada tipo;
  - heat packs (uno por piso) y oxígeno por bolsa;
  - aditivos del estándar de cada especie.

  Muestra el total y el costo por pez, lista lo que falta por cargar (no lo suma) y avisa las filas fuera del estándar
  (otra bolsa, o más o menos peces por bolsa).
- **DOA por empaque:** DOA + ADD + FINAL sobre los peces enviados, por especie × tipo de bolsa × peces por bolsa, de los
  embarques facturados o cerrados (por defecto, los últimos 12 meses). Marca la forma con menor DOA de cada especie,
  para ajustar el estándar con datos.
- **Código:** reglas en `ReglasEmpaque` (con pruebas) y funciones en la migración `FuncionesEmpaque`. Los estándares y
  los costos se editan con `exportaciones:configurar`; todo cambio queda en la auditoría.

## Informe mensual AUNAP

Reemplaza el «Formato Informe Mensual» de la DTIV (`docs/excelBD/10 - OCUBRE 2026 JR TROPICAL FISH LTDA.xlsx`).
Está en **Exportaciones → Informe AUNAP** (`/exportaciones/aunap/informe?mes=2026-10`); por defecto muestra el mes
anterior. Se descarga en Excel con las mismas celdas del formato: encabezado en B3:G11, títulos en las filas 15–16
y datos desde la fila 17, columnas B…S.

- **Unidades:** solo lo que **salió de bodega**, es decir, los despachos del pedido de cliente del embarque.
  Nunca salen de la proforma, del pedido ni de lo aprobado en la VUCE.
- **Filas:** una por exportación × especie AUNAP × municipio de origen.
- **Origen:** lote despachado → centro de acopio → municipio AUNAP. El listado oficial de municipios
  (`municipios_aunap`) tiene 1.121 filas de la hoja oculta ESPECIES y trae la cuenca de cada municipio. Se
  administra en **Orígenes y encabezado** (`/exportaciones/aunap/origenes`).
- **Criadero:** un centro marcado «no se reporta» (Medellín) queda fuera del informe; el total excluido se muestra
  aparte.
- **Fecha de exportación:** la salida del vuelo en hora de Bogotá. Si no hay vuelo, la fecha de despacho; y si
  tampoco hay fecha de despacho, la del último despacho. El mes del informe sale de esta fecha.
- **Avisos** antes de enviar:
  - falta VUCE, DEX o factura DIAN;
  - un producto sin código AUNAP (no se declara);
  - un centro sin municipio;
  - salió más de lo aprobado en la VUCE;
  - lo despachado difiere de lo empacado.
- **Encabezado:** representante legal, resolución, vigencia, dirección, correo y teléfono, en `parametros_aunap`.
  Si la vigencia ya terminó, la pantalla lo advierte.
- **Código:** reglas en `ReglasInformeAunap` (con pruebas), datos en `fn_informe_aunap` y Excel en
  `GeneradorInformeAunapExcel` (ClosedXML, MIT; solo se usa ahí).

## Certificado de trazabilidad

Documento para el cliente, en inglés: *Traceability certificate*. Sale **solo de lo despachado** en el pedido de cliente; sin
picking no hay certificado. Está en dos lugares:

- **Exportación:** en el paso 5 «Empaque» del embarque, tipo `trazabilidad` (PDF, Excel y envío por correo o WhatsApp,
  como los demás documentos).
- **Venta nacional:** botón «Certificado de trazabilidad» en el pedido de cliente (`GET /api/v1/pedidos/{id}/trazabilidad`).

Contenido, por cada lote despachado:

- **Origen:** centro de acopio y cuenca. **No se muestra el proveedor.**
- **Tiempos:** fecha de ingreso y de despacho, días en bodega, y días de aclimatación y de cuarentena. Se miden del kardex
  solo hasta el despacho, con la misma lógica de `fn_lotes_tiempos`.
- **Medicación:** lo aplicado en los acuarios donde estuvo el lote, mientras estuvo allí. Incluye el producto, el principio
  activo, el tipo (*preventive* si viene de la profilaxis de llegada o de un protocolo preventivo, *treatment*,
  *strengthening*) y los días agrupados en rangos. Decisión de la usuaria (2026-12-28): mostrar el producto aunque tenga
  restricciones en el destino.
- **Alimentación:** la dieta de la especie como plan; la del producto reemplaza la del grupo y los nombres de alimento se
  traducen. Luego, las rondas registradas en Mi día y las horas entre la última comida y el despacho.

Sin registros, el certificado lo dice («No medication was recorded…», «None recorded»). Nunca rellena con lo planeado,
salvo la dieta, que va rotulada como plan.

Los registros de Sanidad son por acuario: un tratamiento cuenta para todo lote que estuvo en ese acuario esas fechas, y el
certificado lo aclara en las notas.

**Código:**

- datos: `fn_trazabilidad_pedido_lotes` y `fn_trazabilidad_pedido_sanidad` (migración `CertificadoTrazabilidad`);
- armado: `CertificadoTrazabilidad` (con pruebas);
- carga: `CertificadoTrazabilidadService`.

## Pendiente

- **Con gerencia**: el informe ICA y el resumen para Siigo. Saldrán de los mismos datos reales. Falta confirmar el
  significado de los grupos de códigos AUNAP 600–611, 700–739 y 1*–24*.
- **Orígenes por definir**: los centros Bogotá y Esmeraldas no tienen municipio. En Barranquilla, San Felipe y San
  José del Guaviare, la cuenca del catálogo no coincide con la del listado AUNAP.
- **Productos sin código AUNAP** (383): revisar sinónimos y, para las especies que no están en la resolución,
  decidir si se retiran de la oferta de exportación o se tramita su autorización.
- **Por aclarar**: significado de las columnas ADD y FINAL de la factura JRCH (hoy se suman al DOA como en el
  Excel); hoja «Parametros agua» (rota en el Excel).
- Factura electrónica DIAN: se sigue digitando en Siigo.
