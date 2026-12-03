# Reglas funcionales y contables

Documento privado de trazabilidad. Fecha: 2 de diciembre de 2026. Fuente `F = C:\Codigo Fuente\CarteraGNB\FrmPreConcil.cs`. **V** significa comportamiento comprobado por lectura del código, **I** interpretación y **P** propuesta para el producto; ninguna propuesta implica aprobación contable.

## Actualización aprobada para Fase 1

El catálogo V permanece como evidencia histórica. Las decisiones aprobadas por el usuario sustituyen las propuestas anteriores cuando difieren:

- Motor específico: referencia completa, importe decimal exacto, naturaleza opuesta, correspondencia autorizada, ambos disponibles, automática 1:1. Sin igualdad de fechas ni ventana máxima, tolerancias o similitud.
- Prioridad por fecha inicial tipada ascendente. Para empates, criterio técnico estable: hash de archivo original en orden ordinal, fila original y ID durable. Sin prioridad adicional del arrastre por sí mismo. Se contrastará en pruebas internas.
- No eliminar duplicados de movimientos; diferenciar reingreso accidental del archivo. Conservar original y normalizado, negativos y cero, sin invertir naturaleza ni redondear.
- Cancelaciones configurables por lado, con catálogo independiente y versión: entidad habilitada y procesadora deshabilitada por defecto. Referencia, importe y descripción iguales, naturaleza opuesta y movimientos disponibles.
- PRE/POST web por IDs: 1:1/1:N/N:1/N:M, búsqueda/filtros, clasificación/observaciones, cero seleccionable e importación compatible. Balance total de archivo/grupo por defecto o por clasificación configurable. Atomicidad y prohibición de doble uso.
- Validar saldos informados positivos, cero y negativos. Mostrar cierre previo, apertura informada y operativa, cierre calculado e informado. Ajustes autorizados con antes/después/diferencia/usuario/fecha/motivo, sin alterar movimientos o snapshots anteriores ni generar asientos compensatorios. Tratar diferencias explícitamente antes de confirmar.
- Fecha de conciliación y rango inicial/final; admitir varios días tras feriados sin exigir cierres vacíos. Rechazar períodos confirmados superpuestos y arrastrar el último snapshot vigente.
- Confirmación directa por defecto o doble autorización configurable; quien ejecuta no aprueba su propio trabajo. Cualquier cambio de preliminar invalida la aprobación.
- Exportaciones compatibles y versionadas, nombres específicos solo mediante parámetros. Editor sencillo de columnas y formatos; regeneración histórica sin lenguaje propio.

Son requisitos aprobados para los paquetes correspondientes. El Paquete 1 implementa solo infraestructura y multitenancy; importación, motor y cierre se implementarán en paquetes 2–4.

## Catálogo verificado

| Regla | Comportamiento V y alcance exacto | Fuente |
| --- | --- | --- |
| R01 Selección | Se requieren movimientos y pendientes existentes en ambos lados. PRE/POST son opcionales si sus rutas no tienen longitud mayor que uno | `F:931–985,1027–1032,1045–1050` |
| R02 Formato diario | Primera línea reservada, nueve campos para controles; detalles de seis campos. Separación por `;`, coma o tabulación, descartando vacíos | `F:343–377` |
| R03 Tipos | Acumula créditos `C` y débitos `D`; rechaza otro tipo. Omite una fila de título si su primer campo es `tipo` | `F:387–418` |
| R04 Cantidad | Compara número de detalles con el declarado solo cuando este es positivo | `F:435–440` |
| R05 Saldo del archivo | Calcula inicial + créditos − débitos. Rechaza diferencia solo si el final declarado es positivo | `F:442–451` |
| R06 Saldo inicial | Se lee de cabecera y se usa en fórmula; no se compara con el cierre de la jornada anterior | `F:350–363,442,926–985` |
| R07 Fechas | Reconstruye día/mes/año como texto; admite año corto y siete/ocho dígitos. No valida calendario ni igualdad de fechas entre contrapartidas | `F:606–645,1229–1235` |
| R08 Descripción | Reescribe el patrón histórico cuando la marca aparece después de posición cero; coincidencia sensible a mayúsculas | `F:650–657` |
| R09 Importes | `decimal.Parse` para sumas; texto conservado para almacenamiento y comparación del motor | `F:394–407,1137,1162,1225,1231,1916` |
| R10 Arrastre | Pendientes de cada archivo se agregan al mismo lado con IDs nuevos, marcas de pareja vacías y `previo=1`. No se deduplican frente a movimientos actuales | `F:1064–1084` |
| R11 Prioridad de etapas | Arrastre → PRE → automática → cancelaciones internas de entidad → POST | `F:1024–1050` |
| R12 PRE/POST balance | Suma de débitos de los dos lados igual a suma de créditos de los dos lados para todo el archivo; no se agrupa por `clasif` | `F:2240–2258` |
| R13 Manual por fila | Un importe distinto de cadena `0` y otros tres iguales a cadena `0`; los nulos se sustituyen por `0` | `F:2233–2237,2286–2325` |
| R14 Identificación manual | Fecha inicial, referencia=`usuario`, tipo y monto textual; descripción no se aplica como filtro. Selección escalar sin orden ni detección de ambigüedad | `F:2271–2283,2328–2355` |
| R15 Marca manual | Solo exige `par_id IS NULL`, marca `par_id=-1`; no registra contraparte ni grupo, no excluye `auto_id` ocupado | `F:2330–2369` |
| R16 Integridad manual | Inexistentes generan log y excepción después de haber confirmado filas anteriores. Conteo final acumula PRE y POST | `F:2355–2420` |
| R17 Disponibilidad automática | Ambos lados deben tener `par_id` y `auto_id` vacíos. Los manuales PRE ya no participan | `F:1207–1231` |
| R18 Coincidencia automática | Referencia textual idéntica, monto textual idéntico, tipos distintos y pareja descripción procesadora/asiento entidad existente en correspondencias | `F:1223–1261,1943–1954` |
| R19 Fechas de cruce | No se exige misma fecha inicial ni final. Se intenta ordenar por fecha inicial con máscara anómala; no hay ventana máxima de días | `F:1208,1231` |
| R20 Cardinalidad y prioridad | Toma la primera contraparte válida y sale del bucle. No hay agregación N:M automática ni desempate completo entre duplicados | `F:1237–1264` |
| R21 Pareja automática | Actualiza identificadores recíprocos y confirma cada pareja en una transacción | `F:1247–1260` |
| R22 Ámbito de cancelación | Solo entidad financiera; invocación para procesadora comentada y método rechaza otra tabla | `F:1037–1042,1113–1118` |
| R23 Autorización cancelable | La descripción/asiento del movimiento debe existir en tabla `cancelables` | `F:1149–1157` |
| R24 Pareja cancelable | Mismo lado, descripción, referencia e importe textuales iguales, ID distinto, tipos opuestos y ambos sin resolución. Fechas no intervienen | `F:1122–1123,1160–1193` |
| R25 Marca de cancelación | Escribe `auto_id` recíproco, confirma la pareja y sale del bucle; orden no definido | `F:1177–1193` |
| R26 Pendiente | Movimiento con `par_id IS NULL AND auto_id IS NULL`, incluyendo arrastrados no resueltos | `F:1526–1543,1616–1633` |
| R27 Exportación pareja | Conciliados automáticos por join de IDs; cancelados una fila por pareja y conteo multiplicado por dos | `F:1455–1523,1706–1710` |
| R28 Estado unificado | Evalúa cancelado antes de conciliado/manual; `previo` distingue origen actual/anterior | `F:1636–1703` |
| R29 Estadísticas monetarias | Sumas por lado, tipo y condición de pareja/cancelación, con desglose `previo IS NULL` para jornada | `F:1271–1436` |
| R30 Control de salida | Reconstruye saldo por clasificaciones de la jornada y escribe diferencia; no bloquea confirmación/exportación por diferencia | `F:1780–1799` |
| R31 Histórico | Agrega una línea CSV por ejecución; no es un historial de procesos en PostgreSQL | `F:1801–1827` |
| R32 Correspondencias | Importa tabla de dos columnas y cancelables de una, reemplazando las anteriores. Sin versión ni prioridades | `F:178–229` |
| R33 Doble ejecución | El botón se deshabilita en una instancia; no hay restricción persistente por relación o período en el flujo | `F:841–862,1902–1938` |
| R34 Cancelar operación | Bandera consultada entre pasos/filas; no revierte commits previos ni equivale a anular una conciliación histórica | `F:827–834,872–883,1024–1057` |
| R35 Inicio de pendientes | Transformación de planilla en manejador de prueba inalcanzable tras `return`; no puede tratarse como función operativa | `F:2029–2032,2034–2188` |

## Interpretación funcional

**I01.** La conciliación del período incorpora un universo por lado compuesto por movimientos actuales y pendientes anteriores. El estado terminal excluyente pretendido es conciliado, cancelado, manual o pendiente; el código no garantiza esa exclusión en todos los cruces POST (A04 del documento 01).

**I02.** “Cancelación” significa resolución interna por pareja compensatoria, no generación de un asiento nuevo en un sistema contable externo. El código marca filas y exporta; no se verificó integración de contabilización externa. “Asiento autorizado” es la descripción admitida en el catálogo de cancelables.

**I03.** Los manuales resuelven un conjunto balanceado sin representar explícitamente todas sus relaciones. Que el archivo completo balancee no prueba balance por clasificación ni que todas las filas realmente afectadas balanceen.

**I04.** No se debe inferir deduplicación comercial a partir de coincidencias repetidas. Dos filas iguales pueden ser operaciones válidas diferentes. La detección de un archivo ya importado es un control distinto del manejo de referencias repetidas dentro del archivo.

**H01.** No se conocen las correspondencias ni cancelables efectivos, moneda/escala, reglas para días sin movimientos, volúmenes o política de fechas. Su ausencia no bloquea el diseño ni los ensayos sintéticos; sí limita la aceptación contable final.

## Contrato propuesto del motor específico

Entrada: movimientos tipados e inmutables del universo, pertenencia actual/anterior, versión aprobada de reglas, asignaciones PRE y POST. Salida: grupos de resolución y pendientes con sus IDs originales, etapas, regla aplicada y totales. Motor sin acceso a UI, archivos o base de datos; la aplicación controla autorización y transacciones.

1. Validar el universo antes de resolver: archivos, tipos, importes, fechas y controles disponibles. Distinguir “saldo informado cero” de “saldo ausente”. La modificación respecto de R05 requiere D01.
2. Aplicar grupos PRE validados de forma atómica. Cada miembro debe pertenecer al universo y estar disponible; no crear dinero ni movimientos correctivos automáticamente.
3. Conciliar 1:1 por referencia completa, importe exacto, tipo opuesto y correspondencia autorizada. Mantener la comparación de fechas fuera de la clave salvo decisión D02. Elegir desempate solo después de aprobación D03.
4. Cancelar internamente solo en el lado y asientos explícitamente autorizados; inicialmente proponer únicamente entidad financiera. Mantener referencia, importe, descripción y tipo opuesto. No copiar reglas generales de iMatch que cancelen todo asiento.
5. Aplicar POST sobre remanentes disponibles con exactamente las mismas invariantes de PRE, guardando la etapa. No reutilizar contadores globales.
6. Todos los demás movimientos quedan pendientes. Confirmar solo si controles e invariantes aprobados se cumplen; generar exportaciones desde el estado confirmado.

No habilitar por defecto tolerancias, cruce por importe sin referencia, referencia parcial, similitud de texto, agregaciones automáticas, cruce por fechas próximas o cancelación de la procesadora. Son ampliaciones funcionales que el original no demuestra.

La conversión monetaria de texto a `decimal`/`numeric` es requisito del nuevo sistema y puede resolver parejas que el original no encontraba por representación distinta. No debe ocultarse bajo “refactorización”: registrar D04, mantener valor original para trazabilidad y comparar con pruebas sintéticas y revisión interna.

## Invariantes de aceptación propuestas

| ID | Invariante | Validación prevista |
| --- | --- | --- |
| C01 | Para cada lado y tipo, cantidad e importe de entrada actual + arrastre = automática + cancelación + manual + pendiente | Comparar partición por IDs y totales, sin contar una pareja como un solo movimiento |
| C02 | Cada movimiento tiene exactamente una disposición dentro de cada proceso; no puede estar cancelado y manual a la vez | Unicidad en `process_item` y FK a un solo grupo |
| C03 | Pareja automática: dos lados distintos, igual importe exacto y referencia, tipos opuestos y regla versionada | Validación del grupo y autorización antes de guardar |
| C04 | Pareja cancelada: mismo lado autorizado, dos miembros distintos, igual importe/referencia/descripción, C contra D | Catálogo aplicado y balance exacto |
| C05 | Manual: todos los miembros encontrados, disponibles y únicos; débitos totales = créditos totales por grupo explícito | Cualquier fallo revierte el grupo completo; balance por grupo requiere D05 |
| C06 | Si los controles están informados, saldo inicial + créditos actuales − débitos actuales = saldo final, cualquiera sea su signo | Cabecera tipada y ausencia explícita; no sumar arrastre por segunda vez |
| C07 | Pendientes siguientes = remanentes del universo al confirmar | IDs durables y snapshot inmutable; sin volver a importar archivos diarios previos |
| C08 | No reutilizar una partida resuelta en otro proceso vigente | Proyección actual y revisión de cabecera bajo bloqueo de relación |
| C09 | Una sola versión vigente confirmada por período y relación; sin solapamiento de períodos activos | Lock PostgreSQL, índice único y validación transaccional de rangos |
| C10 | Anular solo la última confirmada y sin sucesores; conservar pruebas del cierre anulado | Reversión auditada, restitución del snapshot anterior y nueva revisión para reprocesar |
| C11 | Repetir cálculo con el mismo universo y versiones aprobadas produce el mismo resultado | Orden estable y hash de manifestación; algoritmo de desempate aprobado |
| C12 | Fallo de proceso no publica resultados ni cambia pendientes confirmados parcialmente | Confirmación transaccional; exportación reintentable desde snapshot |

Las invariantes son criterios propuestos del nuevo producto, no controles que se atribuyan al sistema original. D01–D07 concentran las aprobaciones que pueden afectar resultados.

## Ejemplos exclusivamente sintéticos para diseño

- Procesadora C 100, referencia `SYN-001`, descripción `OPERACION`; entidad D 100, misma referencia, asiento `ASIENTO-A`. Cruzan únicamente con correspondencia `OPERACION → ASIENTO-A`.
- Entidad C 75 y D 75, referencia `SYN-002`, asiento `ASIENTO-B`: solo se cancelan si ese asiento está autorizado y las filas siguen disponibles después de automática.
- Dos procesadora C 100 y una entidad D 100 con la misma referencia: una pareja y una pendiente; cuál fila participa depende de D03, no de una supuesta deduplicación.
- Saldo inicial 20, créditos 0, débitos 20, saldo final 0: debe ser un caso explícito de control informado en el nuevo sistema, sujeto a D01.

Estos ejemplos no se ejecutaron ni acreditan equivalencia histórica.
