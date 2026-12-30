# Sanidad: medicación, cuarentena y alimentación

> Estado: **fase 1 implementada** (2026-11-22). Fase 2: **fichas técnicas importadas del PDF** (2026-11-26) y
> **planificador semanal** (2026-12-09).

## De dónde salen los datos

- **Ficha técnica por especie** (`docs/excelBD/Ficha Técnica por Especie.pdf`, formato FT.CA.01, unas 300
  fichas). Trae:
  - código interno (AP005…), nombres, procedencia, características y dimorfismo;
  - **pH, GH y temperatura**;
  - etología y empaque.

  **No trae** dieta, frecuencia de alimentación, sensibilidad química ni protocolos de cuarentena. Esos campos
  existen en el sistema y los llena el equipo.

  **Importación** (`npm run sanidad:importar-fichas -- "<pdf>" [--simular] [--sobrescribir]`):
  - `scripts/extraer-palabras-pdf` (PdfPig, Apache-2.0; necesita el SDK de .NET) vuelca cada palabra con su posición;
    `scripts/lib/fichas-pdf.mjs` arma las 303 fichas: 4 por fila, varias filas por página y algunas partidas entre
    páginas. Cada valor se asigna a la etiqueta más cercana a su centro, porque Excel centra el texto en la celda.
  - **Asignación a productos:** por código interno, y solo si el nombre de la ficha comparte alguna palabra con el
    nombre científico del producto. El PDF trae 21 códigos repetidos y varios equivocados; si hay dos fichas con el
    mismo código, gana la que más coincide.
  - **No sobrescribe** una ficha que ya exista, salvo con `--sobrescribir`.
  - **Revisión:** deja en `docs/temp/fichas-revision.csv` lo que no cargó.
  - **Resultado del 2026-11-26:** 320 de los 794 productos quedaron con ficha. Quedaron sin cargar, para revisar a
    mano, 14 fichas cuyo nombre no coincide con el producto de ese código (por ejemplo, CF110 *Microglanis* trae la
    ficha de *Pseudoplatystoma*) y 11 códigos que no existen en el catálogo (rayas PT…, LO128/129/418, CC078).
  - **GH:** muchas fichas lo traen vacío. «<5º» se guarda como máximo 5, sin mínimo.
- **Reportes AQUAVET** (15 PDF, ene–feb 2026): necropsia de un grupo de peces y el tratamiento sugerido. De ahí
  salen los **13 medicamentos sembrados**, cada uno con su dosis de referencia y su **fuente**.
  - Cada reporte dice que vale **solo para el grupo muestreado**. Por eso ningún protocolo se aplica solo: lo
    aprueba el veterinario o gerencia.
  - Recomendaciones que se repiten en todos los reportes:
    - 24 h de ayuno antes de tratar;
    - cambio de agua del 50 % antes y del 80 % al terminar;
    - sal marina 1 g/L;
    - no alimentar durante la medicación.

    Se sembraron como el borrador **PRT-001 «Profilaxis de llegada»**, sin días de cuarentena: el veterinario
    los fija al aprobarlo.
- **Regla del usuario (firme)**: los acuarios que salen en un vuelo no se alimentan desde **48 h antes** de la
  salida. El parámetro puede subir, nunca bajar de 48 (`CHECK` en base y validación en la API).
- **Tiempos de retiro**: no vienen en los reportes. Cada medicamento lo tiene en 0 hasta que el veterinario lo fije.

## Dosis (`Application/Sanidad/ReglasSanidad.cs`)

- **Por volumen**: cantidad × litros del acuario ÷ base. Ejemplos con 80 L:
  - Levamisol 0,6 mL/100 L → 0,48 mL;
  - Praziquantel 250 mg/100 L → 200 mg.

  La base es `acuarios.capacidad_litros`. Sin ese dato, la dosis queda sin calcular y aparece un aviso.
- **Por alimento** (Mebendazol 200 mg/100 g): no depende del acuario. Se indica en la nota y el semáforo de
  alimentación muestra «Usar alimento medicado».
- **Fija**: la cantidad de referencia por acuario.
- **Redondeo por unidad**:

  | Unidad | Redondeo |
  |---|---|
  | mL | 0,01 por debajo de 1 mL; 0,1 desde 1 mL |
  | g | 0,01 |
  | mg | 0,1 por debajo de 10 mg; entero desde 10 mg |
  | gotas | entero |
  | tabletas | media tableta |

- El operario puede registrar la cantidad realmente aplicada. A veces el veterinario ajusta la dosis: para
  80 L indicó 1,8 mL de Fenlak, y la proporción da 1,6.

## Estado del acuario (columna del tablero)

Se **deriva** de los datos; nunca se guarda. Por prioridad:

1. **Ayuno pre-vuelo**: el acuario tiene peces reservados para un pedido cuyo embarque sale en 48 h o menos
   (también si el vuelo ya pasó y no se ha despachado). Si al embarque le falta la hora de salida, se usa las
   00:00 (Bogotá) del día de despacho, que es lo más conservador.
2. **Cuarentena / medicación**: hay un tratamiento activo, un tratamiento terminado dentro de su tiempo de
   retiro, o peces `enfermo`.
3. **Aclimatación**: hay stock por ubicar (tarjeta por lote), o un lote llegado hace menos que las horas de
   ayuno de llegada de su ficha (24 por defecto).
4. **Estable**.

La columna **Por llegar** muestra las líneas de pedidos a proveedor enviados o en tránsito que aún no se reciben.

## Semáforo de alimentación

Un acuario va en **rojo** si se cumple alguno de estos motivos:

| Motivo | Cuándo |
|---|---|
| Vuelo | Está en ayuno pre-vuelo. |
| Tratamiento | Tiene un tratamiento activo con un medicamento que requiere ayuno o con un paso de ayuno. |
| Llegada | Está dentro del ayuno de llegada. |

En cualquier otro caso va en **verde**, con la ración de la dieta.

**Dieta**: la del producto, si tiene; si no, la de su grupo. Cantidad por toma = cantidad por cada 100 peces ×
peces ÷ 100. «Alimentado» registra la toma (quién y cuándo).

## Tratamientos

- Se inician desde un **protocolo aprobado** (Mi día lo sugiere al recibir o ubicar un lote; tablero) o como
  **prescripción manual** con sus pasos. La prescripción manual exige `sanidad:gestionar`.
- Un acuario tiene **un solo tratamiento activo**.
- Las aplicaciones se generan por día con la dosis calculada. Cada una se marca **Aplicado** (con la cantidad
  real) o **No se hizo** (con nota obligatoria).
- **Terminar** exige todo registrado. **Cancelar** solo si nada se aplicó todavía; si ya se aplicó algo, se
  termina, para que cuente el retiro.
- **Liberación** = fin + 1 día + el mayor tiempo de retiro de lo usado. Hasta esa fecha el acuario **no se
  reserva ni se despacha**: `sp_reserva_fijar` y `sp_pedido_cliente_despachar` responden `JR004` → 409.
- Se puede adjuntar el PDF del reporte del veterinario (`DetectorTipoArchivo`; S3).

## Protocolos

- Estados: `borrador → aprobado`; `borrador`/`aprobado` → `inactivo` → `borrador`.
- Aprobar exige `sanidad:aprobar-protocolo`, días de cuarentena y al menos un paso.
- **Editar uno aprobado lo devuelve a borrador.**
- Tipo: preventivo, tratamiento (puede apuntar a una enfermedad) o fortalecimiento.
- Aprobar exige que todo medicamento de un paso `medicar` tenga dosis.
- Criterios opcionales: producto, grupo, zona, centro de acopio (procedencia) y cuenca. Un criterio fijado que no
  coincide descarta el protocolo. Entre los que quedan se sugiere el más específico
  (producto > grupo > zona > centro > cuenca). Un protocolo sin criterios aplica a todo.

## Manejo de los peces: EXPRESS-5 (2026-12-09)

Propuesta del jefe de bodega para bajar el DOA (`docs/excelBD`, EXPRESS-5: ficha de control de lote, póster «Estación
Cero Cálculos» y presentación). Todo lo sembrado es **editable** y **nada queda aprobado**: las dosis las fija el veterinario.

### Medicación en secciones

La sección sale del **tipo de producto** del medicamento (`ReglasSanidad.Seccion`):

| Sección | Tipos de producto |
|---|---|
| Preventiva (hongos y bacterias) | antibacteriano, antifúngico, antiparasitario externo |
| Tratamientos | antiparasitario interno (contra enfermedades diagnosticadas) |
| Fortalecimiento | vitamina, mineral, probiótico |
| Agua y empaque | acondicionador, sedante |

- Un medicamento puede quedar **sin dosis** («Dosis pendiente del veterinario»). No se puede **aprobar** un protocolo ni
  iniciar un tratamiento que lo use en un paso `medicar`, y no entra en los aditivos de empaque.
- Sembrados sin dosis: AMONIO (secuestrador de amoníaco, kit azul), HUMICO (ácidos húmicos, kit café), EUGENOL (sedante,
  kit blanco) y VITCB (vitamina C + complejo B). Kits de los existentes: PRAZI amarillo, FMC naranja, METRO morado.

### Kits de color y factor del acuario («Cero Cálculos»)

- **Factor** = litros / 50, redondeado a medias medidas, mínimo 0,5 (`ReglasSanidad.Factor`). Sin litraje: «sin litraje».
- **1 medida** = la dosis para 50 L (dosis × 50 / base). Mi día muestra «Kit Morado × 1,5 medidas (1 medida = …)» junto a la
  dosis calculada. El kit siempre lleva su nombre escrito (nunca solo el color; tokens `--kit-*`).

### Enfermedades (`/sanidad/enfermedades`)

Catálogo sembrado de los reportes AQUAVET con la **pauta literal** de cada reporte y su fuente: Camallanus cotti, trematodos
enquistados (Clinostomum), Spironucleus/Hexamita, Piscinoodinium (Oodinium), Epistylis, Ichthyobodo, «Parspina» y bacterias
cocos/espiroquetas. **Válido solo para el grupo muestreado**: es referencia para el veterinario, no una dosis del sistema.
El tratamiento guarda la enfermedad (además del diagnóstico libre) y el protocolo de tratamiento puede apuntar a una.

### Zonas de manejo (`/sanidad/zonas`)

| Zona | Ayuno pre-vuelo | Temperatura | pH | Grupos sembrados |
|---|---|---|---|---|
| Roja | 60 h | 28–29 °C | 5,5–6,2 | PT (rayas); excepción *Pterophyllum altum* |
| Amarilla | 48 h | 27–28 °C | 6,2–6,8 | CO, TE, CC, AP |
| Verde | 48 h | 27–28 °C | 6,2–6,8 | CF, LO |

- Zona efectiva de una especie: la del **producto** (excepción) o, si no tiene, la de su **grupo**. CH, CR, OT, PC y ST
  quedan sin zona para que bodega las asigne.
- **Ayuno pre-vuelo por acuario** = máximo entre el parámetro general (48 h mínimo) y las horas de las zonas de sus especies.
  Lo usan Mi día, el tablero y el planificador. La zona del acuario es la más estricta de sus especies.
- Los protocolos tienen **zona** como criterio de sugerencia: producto 16 > grupo 8 > zona 4 > centro 2 > cuenca 1.

### Fortalecimiento

- **Planes de fortalecimiento**: un medicamento de tipo vitamina, mineral o probiótico, por zona, grupo o especie (gana lo
  más específico: especie > grupo > zona), vía agua o alimento, cada *n* días desde la llegada del lote.
- Por la vía alimento **no se da en ayuno**. Mi día tiene el bloque «Fortalecimiento» con **Hecho** (uno por acuario, plan y
  día); el planificador lo muestra en la celda.
- **No hay planes sembrados**: ningún documento trae minerales ni probióticos concretos.

### Protocolo PRT-002 «EXPRESS-5 (5 días)»

Preventivo, en **borrador**: D1 ayuno + PRAZI (o kit naranja según zona), D2 METRO, D3 cambio de agua 30 %, D4 PRAZI
(segundo pulso), D5 ayuno. Lo que no tiene dosis va como observación. El veterinario lo completa y lo aprueba.

### Discrepancias con los documentos

| Documento | Dice | El sistema |
|---|---|---|
| EXPRESS-5 | Ayuno de 24 h antes del vuelo | Se mantiene la regla firme: 48 h mínimo (60 h en zona roja) |
| EXPRESS-5 | «1 medida» sin dosis | La medida sale de la dosis del veterinario; sin dosis no se calcula |
| EXPRESS-5 | *Panaque suttonorum* en zona roja | No está en el catálogo; no se marcó otra especie de Panaque |
| Reportes AQUAVET | Fechas y encabezados que no siempre coinciden con el nombre del archivo | Se citó la fuente tal cual |

## Reservas de despacho (cierra el hueco «confirmar no reserva»)

- En el **picking del pedido de cliente**, bodega escribe cuántos salen de cada lote y acuario y pulsa
  **Reservar acuarios**. El embarque enlaza a ese picking.
- La reserva no mueve stock: lo disponible para otros pedidos = sano − reservado.
  - `sp_reserva_fijar` valida, con la fila bloqueada, el pedido vigente, el producto, el acuario libre de
    tratamiento, lo pendiente de la línea y lo disponible.
  - El despacho consume la reserva y no deja tomar lo reservado para otro pedido. Al quedar despachado el
    pedido, sus reservas se borran.
- Solo cuentan las reservas de pedidos confirmados o en preparación.

## Pantallas (`/sanidad`)

| Pantalla | Para qué |
|---|---|
| **Mi día** | Celular del operario, botones de al menos 48 px. Tiene cinco bloques: llegadas agrupadas por región (centro de acopio del lote y su cuenca, con especies, peces y cuántos faltan por ubicar; «Ubicar o repartir» reparte lo sano por ubicar en varios acuarios, sanos o enfermos, y descuenta los muertos con su causa en una sola operación (todo o nada; lo que no se reparte sigue por ubicar); la tarjeta muestra dónde quedó el lote y ofrece la profilaxis sugerida por acuario), medicación con la dosis ya calculada y el kit, ronda de alimentación en verde y rojo, fortalecimiento y salidas de hoy y mañana. |
| **Tablero de acuarios** | Kanban `components/Tablero.tsx` en escritorio; chips por columna en móvil. Arrastrar solo hace la operación real: iniciar un protocolo, ubicar o terminar un tratamiento. |
| **Tratamientos** | Ficha con las aplicaciones, terminar y cancelar, reporte PDF e historial. |
| **Protocolos** | Pasos por día, aprobación. |
| **Medicamentos** | Catálogo por sección (preventiva, tratamientos, fortalecimiento, agua y empaque) con dosis de referencia, kit, fuente e incompatibles. |
| **Enfermedades** | Catálogo de los reportes AQUAVET con la pauta literal. |
| **Zonas y fortalecimiento** | Zonas de manejo, zona por grupo y por especie, planes de fortalecimiento. |
| **Alimentos y dietas** | Alimentos y dietas por grupo o por especie. |
| **Fichas técnicas** | Ficha por especie. |
| **Planificador semanal** | Acuarios × lunes a domingo (ver abajo). PDF y Excel con el formato comercial. |
| **Configuración** | Horas de ayuno pre-vuelo y responsable de cada acuario. |

## Planificador semanal (`/sanidad/planificador`)

Solo lectura; se calcula en `Application/Sanidad/PlanificadorSanidad.cs` con lo que ya está en el sistema, sin
inventar dosis ni dietas:

- **Ayunos** como intervalos de tiempo recortados a cada día (Bogotá):
  - **vuelo**: desde las horas de ayuno del acuario (parámetro o zona, lo mayor) antes de la salida hasta la salida, por cada pedido con reservas en el acuario;
  - **llegada**: desde la llegada del lote hasta las horas de ayuno de su ficha;
  - **tratamiento**: los días de un tratamiento activo que requiere ayuno y los pasos de ayuno.

  Un día cubierto entero es **No alimentar**; si el ayuno empieza o termina ese día es **parcial** («Ayuno desde 14:00»).
- **Alimentación**: la ración de la dieta con los peces que siguen ese día (después de la salida del vuelo ya no cuentan
  los reservados). Sin dieta: «sin dieta» y un aviso, nunca una ración inventada. Alimento medicado si el tratamiento lo
  usa.
- **Medicación, cambios de agua y observaciones**: las aplicaciones ya programadas del tratamiento, con la dosis
  calculada (sin litraje: «dosis sin calcular»). Se marcan hechas o no hechas en Mi día.
- **Retiro**: los días entre el fin del tratamiento y la liberación («no reservar»).
- **Llegadas**: fila arriba de los acuarios con los pedidos a proveedor en camino por fecha estimada («Llega Leticia · 900
  peces»). La procedencia es el centro de acopio de sus especies (sin centro, el proveedor). Al tocarla se ve el pedido con
  cada especie, su procedencia y los peces que faltan por llegar. Debajo, «Llegadas de las dos semanas»: la semana que se ve y la siguiente,
  más las atrasadas y las sin fecha; el PDF trae la misma lista.
- Semanas: la actual y las 4 siguientes. Filtros por responsable, acuario y «solo con ayuno, medicación o vuelo».
  En el celular se elige el día; en escritorio se ve la semana con la columna del acuario fija.

## Permisos

| Permiso | Qué permite |
|---|---|
| `sanidad:leer` | Ver todo el módulo |
| `sanidad:operar` | Aplicar dosis, alimentar, iniciar un protocolo aprobado, terminar o cancelar tratamientos |
| `sanidad:gestionar` | Maestros, prescripciones manuales, protocolos en borrador, reporte PDF, parámetros, responsables |
| `sanidad:aprobar-protocolo` | Aprobar protocolos (veterinario o gerencia) |

Las reservas usan `pedidos:despachar` (bodega).

Plantillas de perfil:

| Perfil | Permisos de sanidad |
|---|---|
| Bodega | leer y operar |
| Operativo | leer, operar y gestionar |
| Comercial | leer |
| Consulta | leer |
| Administrador | todos (incluye aprobar) |

## Pendiente

- **Fase 2**:
  - inventario y costo de insumos.
- **Con el veterinario**: días y pasos del protocolo de llegada (y por procedencia, p. ej. Leticia/Inírida),
  tiempos de retiro, incompatibles y sensibilidad química por especie.
- **Con el veterinario (EXPRESS-5)**: dosis de AMONIO, HUMICO, EUGENOL y VITCB; aprobar PRT-002; planes de fortalecimiento.
- **Con bodega**: zona de los grupos CH, CR, OT, PC y ST; litraje de los acuarios (hoy solo 3 de los activos lo tienen), dietas por grupo y responsables.
- Los pedidos nacionales sin embarque no tienen hora de salida: se reservan, pero no generan ayuno.
