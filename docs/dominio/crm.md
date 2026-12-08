# CRM comercial y logístico

Gestión del ciclo comercial de JR Tropical Fish: prospección y negociación (pipeline), venta firme
nacional o de exportación, seguimiento del vuelo con control DOA, tareas diarias de los comerciales,
y metas y comisiones. Reemplaza el Excel `JR_Control_Comercial_Master` (6 hojas).

**Principio**: cero doble digitación. El detalle por especie y bolsa vive en la app de inventario;
el CRM maneja valor comercial, cajas, etapa, tareas y trazabilidad aérea (AWB / DOA).

## Flujo

```mermaid
flowchart LR
    C[Cliente] --> O[Oportunidad<br/>OPT-101]
    O -- "solo avanza" --> O
    O -- Ganar --> V[Venta<br/>VTA-801]
    V -- "si es exportación" --> T[Tracking de vuelo<br/>TRK-501]
    O -. tareas .- K[Tarea<br/>TAR-001]
    C -. tareas .- K
```

| Entidad | Código | Pantalla |
|---|---|---|
| Cliente | `CLI-001` | `/crm/clientes` (+ ficha `/crm/clientes/{id}`) |
| Oportunidad | `OPT-101` | `/crm/pipeline` (Kanban) |
| Venta | `VTA-801` | `/crm/ventas` |
| Tracking de vuelo | `TRK-501` | `/crm/vuelos` (torre de control) |
| Tarea | `TAR-001` | `/crm/tareas` (Kanban) |
| Metas y parámetros | — | `/crm/metas`, dashboard en `/crm` |

Los códigos salen de la tabla `consecutivos` (bloqueo por prefijo). Si una operación falla después
de reservar el código, queda un hueco en la numeración: es aceptable y evita duplicados.

## Reglas

### Pipeline (máquina de estados)

Etapas: `1. Prospección` → `2. Stocklist enviado` → `3. Pre-invoice` → `4. Aprobación vuelo` →
`5. Ganada`, más `Perdida`.

- Solo se avanza: a cualquier etapa **posterior** (se puede saltar) o a **Perdida** (motivo
  obligatorio). No hay retroceso. `Application/Crm/ReglasCrm.cs` → `ReglasPipeline`.
- **Ganada y Perdida son terminales**: el tablero no ofrece botones y la API responde 409.
- Una oportunidad cerrada solo permite editar las notas de seguimiento; una ganada no se elimina.
- El cambio es "comparar y escribir": el cliente envía la etapa que vio; si otro la cambió antes, 409.
  Dos clics simultáneos no pueden crear dos ventas.

### Ganar → Venta (+ Tracking)

`POST /crm/oportunidades/{id}/ganar` en **una transacción** (`sp_oportunidad_ganar`):

1. La oportunidad pasa a Ganada con la **fecha de aprobación** (por defecto hoy; columna `fecha_pago_confirmado`). Es la
   fecha de pedido de la venta y con ella cuenta en la meta del mes.
2. Se crea la **venta**, que hereda cliente, comercial, tipo, moneda, monto (→ total) y cajas. El
   estado de pago queda **pendiente** (aprobar no es pagar) y la preparación en `1. Pendiente picking`.
3. Si es **exportación**, se crea el **tracking** en fase `1. Cuarentena`, con cajas reales =
   cajas estimadas y FOB = monto (si está en USD).

### Disponibilidad → cotización → aprobación (2026-11-30)

Es el proceso comercial: primero se le envía al cliente el listado de disponibilidad, después la cotización y, cuando la
aprueba, se arma la venta.

1. **Listado de disponibilidad** (`/crm/disponibilidad`):
   - **En bodega**: lo sano (ubicado o en aclimatación) menos lo comprometido en pedidos confirmados o en preparación.
   - **Por confirmar**: lo que ofrecen los proveedores en ofertas abiertas.
   - **Precio**: el de la lista elegida. Por defecto, la del cliente o, si no tiene, STANDARD (exterior) o Mayorista
     nacional (Colombia).
   - **Salidas**: PDF y Excel, en inglés para el exterior y en español para Colombia, y envío por correo con los dos
     adjuntos. Si se envía dentro de una oportunidad en prospección, esta pasa a **Stocklist**.
2. **Cotización** (`/crm/cotizaciones`, consecutivo `COT-001`), siempre dentro de una oportunidad:
   - **Oportunidad**: se elige una abierta o, si el cliente no tiene, **«Nueva oportunidad»** en el mismo diálogo (cliente,
     tipo de venta, moneda y comercial): se crea en **Pre-invoice** con el monto de la cotización, solo si las especies son
     válidas. Si el cliente ya tiene una abierta, se avisa para no duplicarla.
   - **Cómo se arma**: con las especies marcadas en Disponibilidad o a mano. El precio vacío toma el de la lista de la
     cotización (de la moneda de la oportunidad).
   - **Edición y versiones**: solo el **borrador** se edita. Una vez enviada, los cambios van en una **versión nueva**
     (v2, v3…), y al enviarla la versión enviada anterior queda **reemplazada**.
   - **Enviar**: va por correo con el PDF («Quotation · Preinvoice» en inglés) o solo se marca como enviada (WhatsApp).
     La oportunidad avanza a **Pre-invoice**.
   - **Validaciones**: no se envía ni se aprueba una cotización sin especies o con alguna en precio 0.
3. **Aprobada por el cliente**, con los mismos datos de «Ganar»: fecha de pago, origen, estado de pago y TRM. Al
   aprobarla:
   - la oportunidad toma el total de la cotización y se **gana**, lo que crea la venta y, en exportación, el tracking;
   - se crea el **pedido confirmado** con las especies, cantidades y precios aprobados;
   - en exportación se crea el **embarque confirmado** con las mismas líneas, listo para generar la proforma.

   Solo hay **una cotización aprobada por oportunidad** (índice único). También se aprueba desde el **Pipeline**: «Ganar»
   pregunta qué cotización aprobó el cliente (la última enviada por defecto) y hace lo mismo; «Sin cotización» solo crea
   la venta, como antes.
   **Navegación entre documentos**:
   - En **Ventas**, cada venta muestra con su nombre la cotización, el pedido y el embarque que tiene. Lo que falta aparece
     como «+ Crear pedido» o «+ Crear embarque».
   - El **pedido** enlaza a su venta, su cotización y su embarque, y el **embarque** a su venta, su cotización y su pedido.
   - En las listas de cotizaciones, pedidos y embarques se abre el registro con clic en cualquier parte de la fila.

   La página de la cotización muestra la **ruta comercial** (Disponibilidad → Armar → Enviar → Aprobada → Pedido →
   Embarque y trámites) con lo hecho, el paso que sigue y los enlaces al pedido y al embarque.
4. **Precios en el pedido**: el selector «Llenar precios desde» ofrece la cotización aprobada de la venta o una lista de
   precios de la moneda del pedido, con dos opciones: «Solo los vacíos» o «Reemplazar todos». Escribirlos a mano sigue
   siendo posible.

Código: reglas en `ReglasCotizacion` (con pruebas), servicios `CotizacionService` y `DisponibilidadService`, funciones en
la migración `FuncionesCotizaciones` y documentos en `DocumentosComerciales`.

### Moneda y TRM

- Exportación se negocia en USD y nacional en COP por defecto (se puede cambiar).
- Toda venta en **USD guarda su propia TRM** (obligatoria, entre 1.000 y 20.000). La columna
  generada `total_cop = total × TRM` fija el valor en pesos: cambiar la TRM del mercado después no
  altera metas ni comisiones ya registradas.

### Formulario dinámico de ventas

| Tipo | Muestra | Oculta / limpia |
|---|---|---|
| Exportación | Aerolínea, guía AWB, ciudad de destino | Dirección de entrega |
| Nacional | Transportadora, ciudad y dirección de entrega | Guía AWB |

El servicio limpia lo que no aplica aunque llegue en la petición. Cliente, comercial y tipo no
cambian después de crear la venta.

### Pagos de la venta (2026-12-03)

El cliente aprueba la preinvoice y muchas veces paga días después, antes del despacho. Por eso:

- **Aprobar** pide fecha de aprobación, canal y **TRM de referencia** (la del día, para fijar el valor en pesos de la meta).
  No pide estado ni fecha de pago.
- **Pagos** (Ventas → botón de billetera; registrar con `ventas:gestionar`): cada abono con fecha, monto en la moneda de
  la venta, TRM de ese día (obligatoria en USD) y referencia. No puede superar el saldo. Varios abonos = anticipo + saldo.
- **Estado de pago calculado** (`sp_venta_pago_recalcular`): con abonos, pagado si lo recibido cubre el total (±0,01),
  anticipo si hay algo, pendiente si no. Se recalcula al registrar o quitar un abono, al editar la venta y cuando la factura
  cambia el total. Sin abonos la venta conserva el estado que traía (ventas importadas o de contado).
- **Despachar sin pago avisa, no bloquea**: aviso en el embarque («Pago: pendiente…»), en el despacho del pedido de bodega y
  en el dashboard («Despachos con pago pendiente»: bodega preparando o ya despachado, o vuelo en los próximos 7 días).
- Todo abono, y su eliminación, queda en el historial de la venta.
- **Total contra el que se paga** (exportación, USD): al aprobar, la venta nace con el total de la cotización (solo especies);
  en cuanto el embarque queda confirmado pasa al **total de la preinvoice** (especies + AWB estimado + cargos), que es lo que
  el cliente paga, y se mantiene al día si cambian los cargos o las cajas (`sp_embarque_total_preinvoice`). Al emitir la
  factura, el total pasa a ser el de la factura.
- **Lo que el cliente debe = total − nota crédito** (2026-12-08): el embarque lleva la nota crédito a `ventas.nota_credito`
  (`sp_embarque_sincronizar_crm`, que además recalcula el estado de pago). El estado, el saldo, el aviso de despacho y el
  dashboard se miden contra ese neto. Lo recibido = abonos + crédito traído − crédito llevado (`fn_venta_recibido`).
- **Saldo a favor → próximo pedido**: si la nota crédito deja una venta pagada de más, ese excedente es crédito del cliente.
  Se aplica desde los pagos de otra venta suya (misma moneda) con «Aplicar»: `venta_creditos` (origen → destino),
  `sp_venta_credito_aplicar` bloquea las dos ventas y valida el disponible y el saldo (`JR005`). Cuenta como pago en el
  destino (el anticipo de su preinvoice baja en lo aplicado) y como devuelto en el origen; se puede quitar; queda en el
  historial de las dos. El balance del embarque lista cada abono y cada crédito.
- El campo `embarques.anticipo_recibido` quedó **obsoleto**: el balance ya no lo usa (sale de los abonos).

### Eliminar una venta (2026-12-02)

Para errores y pruebas. Botón de papelera en **Ventas**, solo con `ventas:eliminar` (de base, solo el Administrador; se da a
otros perfiles en Perfiles). Antes de confirmar, el diálogo muestra qué se borra; pide **motivo** (5–500) y **la contraseña
de quien elimina**. Se borra en una sola transacción (`sp_venta_eliminar`):

- Pedido de cliente (líneas y reservas), embarque (líneas, empaque, documentos —también sus PDF del almacén—, envíos,
  adiciones, trámites AUNAP) y tracking.
- Lo **despachado vuelve** al lote, acuario y condición de donde salió, y se borran esos movimientos del kardex.
- La cotización aprobada vuelve a **enviada** (o borrador si nunca se envió) y la oportunidad a **Pre-invoice**, para
  rehacerla o darla por perdida.
- **Con factura emitida no se elimina** (`JR005`): el número de factura es consecutivo legal; se corrige con nota crédito.
- Los consecutivos no retroceden (queda el hueco). El historial guarda «Eliminar» con quién, cuándo, motivo y el resumen.

### Semáforos

| Dónde | Regla | Color |
|---|---|---|
| Tareas | `días restantes < 0` y no completada (días contra el "hoy" de Bogotá) | Rojo |
| Vuelos | `% DOA > umbral` (3 % por defecto) | Rojo |
| Pipeline | Prospección/Stocklist azul; Pre-invoice/Aprobación naranja; Ganada verde; Perdida rojo | Tokens `info`, `advertencia`, `exito`, `peligro` |

`% DOA = DOA reportado USD ÷ FOB peces USD × 100` es una columna generada (`porcentaje_doa`); el
formulario la calcula en vivo con la misma fórmula. No se registra DOA sin FOB.

### Comerciales y visibilidad

- Un **comercial** es un usuario activo cuyo perfil (activo) tiene `crm:vender`.
- Un comercial **sin** `crm:ver-todo` solo ve y gestiona sus oportunidades, ventas, vuelos y tareas,
  y solo se asigna registros a sí mismo. Con `crm:ver-todo` (gerencia comercial) ve todo y reasigna.
- Los usuarios que no son comerciales (logística, consulta) ven todo lo que su perfil permita.
- Los clientes los ven todos.

### Metas, venta neta y comisiones (supuestos; parámetros editables)

| Concepto | Cálculo |
|---|---|
| Venta del mes | Σ `total_cop` de las ventas con **fecha de pedido** en el mes |
| Venta neta | Venta del mes − flete aéreo − DOA reportado de esas ventas (USD × TRM de cada venta). La nota crédito al cliente es el mismo DOA: se descuenta una sola vez |
| Pool de comisiones | Venta neta × % de comisión (10 % por defecto) |
| Reparto | Por igual entre los comerciales **con meta** en el mes; si nadie tiene meta, entre todos los comerciales |
| Meta por comercial | La fijada en `/crm/metas`; sin meta, la meta por defecto ($60M) |
| Despachos | Ventas de **exportación** del mes (punto de equilibrio: 7) |
| Cliente nuevo | Cliente cuya **primera venta** cae en el mes (meta: 2) |
| Embudo | Etapas activas como están hoy; ganadas y perdidas, las cerradas en el mes |

Si el negocio define distinto la venta neta o el reparto (proporcional a
la venta de cada uno), el cambio está en `MetricasService.CalcularComisiones` y su prueba.

## Permisos

| Código | Descripción |
|---|---|
| `clientes:leer` / `clientes:editar` | Directorio de clientes |
| `crm:leer` | Ver pipeline, ventas, vuelos y tareas |
| `crm:vender` | Ser comercial: gestionar sus oportunidades y tareas, ganar oportunidades |
| `crm:ver-todo` | Ver y gestionar lo de todos los comerciales |
| `ventas:gestionar` | Ventas directas y edición de ventas (pago, preparación, guía) |
| `ventas:eliminar` | Eliminar una venta con su pedido y embarque (motivo + contraseña; lo despachado vuelve a bodega) |
| `tracking:gestionar` | Fases del vuelo, cajas, FOB, flete, DOA, nota crédito |
| `metas:leer` / `metas:editar` | Dashboard / metas y parámetros |

Perfiles plantilla: **Comercial** (clientes, `crm:leer`, `crm:vender`, `metas:leer`), **Operativo**
(logística: `clientes:leer`, `crm:leer`, `ventas:gestionar`, `tracking:gestionar`, `metas:leer`),
**Consulta** (lectura). Para un gerente comercial: perfil propio con `crm:ver-todo` y `metas:editar`.

## Importación inicial

```bash
IMPORTAR_EMAIL=... IMPORTAR_PASSWORD=... npm run crm:importar-clientes -- "<ruta.xlsx>" [--simular]
```

Lee la hoja `Clientes`, conserva los códigos `CLI-xxx`, mapea tipo (Colombia → Local Colombia; resto
→ B2B Internacional), licencia ("Sí" → Activa) e IATA (también "Aeropuerto … (KIX)"). El tipo
original del Excel ("VIP Mayorista", "Institucional"…) queda en las notas. Pasa por la API (valida y
audita) y es idempotente. Solo se importan clientes; las demás hojas eran ejemplos.

## Decisiones del negocio

Confirmadas el 2026-11-21:

- La comisión sale de la **venta neta**: ventas del mes − flete aéreo − DOA (la nota crédito es el mismo DOA).
- El pool se reparte **por igual** entre los comerciales, por ahora.
- Las **ventas nacionales no cuentan** como despachos para el punto de equilibrio, por ahora.

## Preguntas abiertas

1. La app de inventario se migrará a este sistema más adelante (detalle por especie y bolsa); entonces
   la venta se enlazará con su pedido por línea.
