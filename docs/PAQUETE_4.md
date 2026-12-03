# Paquete 4 — Cierre del MVP

Implementado el 3 de diciembre de 2026 sobre el Paquete 3 aprobado, sin reconstruir el motor ni repetir Fase 0. No se modificaron las referencias de solo lectura, recursos PostgreSQL existentes ni políticas de Windows. Sin datos bancarios reales, correos externos, push o despliegue VPS.

## Implementación

- Confirmación directa predeterminada, atómica e idempotente. Se comprueban permisos, revisión, integridad, configuración fijada, hashes originales, posición anterior, advertencias tratadas, superposición y reutilización de movimientos actuales ya confirmados.
- Doble autorización por versión publicada. Solicitud ligada a revisión, controles, huella y generación. El solicitante, responsable del preliminar o contribuyente de grupos/ajustes no puede aprobar su trabajo. Rechazo con motivo; modificaciones de resultados, saldos o tratamiento invalidan solicitudes pendientes.
- Snapshot lógico inmutable que referencia revisión, filas e instrucciones inmutables. Congela nombres comerciales, moneda, rango, saldos, ajustes, política y perfiles; conserva configuración, archivos/hashes, reglas, grupos PRE/POST, controles y autorización. No duplica todas las filas.
- Una posición por tenant/relación y generación monotónica. Arrastre automático solo de pendientes de la cabecera vigente, conservando IDs y procedencia. Iniciales solo para el primer cierre; cualquier histórico impide incorporar otra posición inicial mediante importación, incluso después de anular.
- Períodos diarios o de varios días, huecos advertidos, superposición rechazada. Si cambia la cabecera, el preliminar queda obsoleto hasta recalcularlo.
- Apertura/cierre operativos ajustables por permiso específico del Admin Tenant, motivo, antes/después/diferencia/actor/UTC. Ausencia distinta de cero; importes exactos y precisión verificada. Cambios solo de la revisión actual: no cambian movimientos, snapshots ni generan asientos. Recalcular genera otra revisión y requiere revisar nuevamente sus ajustes.
- Histórico filtrado por relación, fecha, rango, moneda, estado, operador y autorizador. Páginas de 50 cierres y 50 movimientos. Evidencias, originales, grupos, saldos y eventos consultables por los roles correspondientes. Autorizador/auditor pueden inspeccionar originales sin editar instrucciones.
- Anulación con motivo, confirmación expresa y control de cabecera, con segundo usuario si la versión original era doble. Conserva toda la evidencia y restituye la posición anterior, incrementando generación. Reproceso vinculado al snapshot anulado con revisión nueva y sin duplicar filas de arrastre.
- Lote de exportación pendiente creado dentro del cierre. Generación posterior al commit; fallos auditados, sin desconfirmar ni recalcular. Reintento y regeneración agregan lotes; artefactos completos con SHA-256/tamaño/nombre/perfil/versión/actor/UTC. Descarga protegida y comprobación de integridad. Un lote en generación tiene concesión de diez minutos para recuperación tras interrupción.
- Auditoría financiera crítica dentro de la misma transacción. Intentos rechazados/fallidos se registran en transacción independiente cuando el contexto del actor está disponible; el log técnico no incluye sus datos ni credenciales.

## Reutilización y restricciones

Se extienden Identity, sesiones, autorización fresca, ámbito EF cerrado, almacenamiento privado, configuración versionada, parser, COPY, selección manual y motor del proyecto. Se revisaron en solo lectura `ReconciliationRelationLock`, `ReconciliationHistoricalState`, `UnreconciliationService` y la finalización TUS de iMatch2. Se adaptan el bloqueo por relación, conservación de históricos y control de sucesores al modelo CARTERA. No se copian desconciliación destructiva, consultas o reglas interbancarias ni conexiones de iMatch.

El bloqueo se realiza sobre la fila de relación con `SELECT … FOR UPDATE` en la misma transacción PostgreSQL; no requiere otra conexión ni un lock en memoria. Cierre, anulación, persistencia preliminar y aceptación de iniciales comparten ese ámbito. La generación detecta cambios incluso cuando una anulación restituye el mismo snapshot previo.

TUS implica tickets, expiración, almacenamiento, finalización y autorización/CSRF propios. Se difiere para no reemplazar la infraestructura verificada. `Imports:MaximumUploadBytes` conserva 32 MiB predeterminados y permite de 1 KiB a 512 MiB. Continúan los límites de 250.000 registros incluyendo cabecera, 64 columnas y 4.000 caracteres por campo. Manuales: 2 MiB y 5.000 filas/IDs por grupo. El flujo de recepción es acotado; parser, motor y generación de un snapshot cargan su universo en memoria. No se promete memoria constante ni cargas reanudables.

## Migración y PostgreSQL

Migración aditiva `20261203160328_SettlementSnapshotsAndExports`, SQL revisado y aplicado con `imatch_cartera_migrator` a `imatch_cartera` e `imatch_cartera_tests`. Agrega ocho tablas financieras y cuatro columnas al preliminar. La migración complementaria `20261203182519_ExplicitLegacyInputDefaults` fija el DEFAULT JSON `null`, sin actualizar filas. Se reconocen tanto el `{}` asignado por Npgsql a las revisiones anteriores como `null`; `[]` representa expresamente un proceso de solo arrastre. No hay sustitución, truncamiento ni recreación de recursos.

FK compuestas y unicidad de posición, revisión confirmada, anulación y solicitudes pendientes; tokens de concurrencia y triggers. Snapshots, ajustes, anulaciones, artefactos y auditoría no admiten UPDATE/DELETE. La cabecera exige generación consecutiva y snapshot/anulación correspondiente. Solicitudes y lotes solo admiten transiciones previstas. El preliminar cerrado tampoco se modifica por SQL directo.

Esquema verificado: 35 tablas, 118 índices, 35 PK, 70 FK y 25 triggers de usuario; todas las tablas pertenecen al migrador. Contenedor `imatch-cartera-postgres`, PostgreSQL 18.4, `127.0.0.1:5436`, volumen `imatch_cartera_postgres_data`, conservados. Rol de aplicación `imatch_cartera_app`: uso del esquema, sin CREATE, superusuario, creación de bases o roles. Las operaciones y pruebas utilizan este rol; DDL exclusivamente migrador. Arranque normal con la conexión de aplicación, sin migración automática. Modelo de diseño/ejecución y migraciones pendientes comprobados por la regresión de Identity.

## Contratos de exportación

Se revisaron las consultas y `grabarLog`/cruce manual de `FrmPreConcil.cs` original y las plantillas del Paquete 2. Todas las salidas se generan desde datos confirmados. Por lote original hay diez salidas y un manifiesto JSON de trazabilidad; pendientes/cancelados producen un archivo por lado.

| Conjunto | Estructura y comportamiento verificable |
| --- | --- |
| Pendientes | 6 columnas, naturaleza, fechas, descripción, referencia e importe originales; dos archivos |
| Cancelados | 9 columnas, IDs locales de ambos integrantes, indicadores exactos, naturalezas y fechas; una fila por pareja y dos archivos |
| Conciliados | 10 columnas, procesadora primero y entidad después; solo parejas automáticas, sin mezclar manuales |
| PENDIENTES | 8 columnas, bloques procesadora crédito/débito y entidad débito/crédito; importes de otros lados vacíos |
| Movim_UNIFICADO | 11 columnas, origen, ID local prefijado, actual/previo, datos originales, naturaleza representada, estado y pareja; manuales con contraparte `-1` |
| Resumen_historico | 17 columnas, fecha de confirmación congelada, prefijo, saldos y contadores originales; una fila por snapshot, sin append a un archivo compartido mutable |
| Prefijo_log | Secciones y etiquetas verificadas del original, duración legible, cantidades, montos y validación de movimientos del día |
| Prefijo_CruceManual_log | El original registra filas manuales inexistentes. En un cierre válido no existen: archivo vacío; la validación previa es atómica. No se fabrican incidencias a partir de ambigüedades resueltas o grupos editados |
| manifiesto.json | Artefacto nuevo, diferenciado de los CSV: huella, revisión/configuración, controles completos, grupos, archivos/hashes e identidad local ↔ ID durable/archivo/fila |

Nombres de lados, orígenes y prefijos de IDs son parámetros de configuración congelados. No hay nombres de bancos/procesadoras codificados en el producto. Los nombres originales de tipo de archivo y estructuras se conservan con parámetros genéricos. Los perfiles personalizados publicados permiten columnas, constantes, encabezados, orden, separadores, codificación/BOM, formatos de fechas e importes. Log e incidencias son semiestructurados; su estructura específica no se sustituye por el mapeo tabular de columnas.

Particularidad verificada del original: contadores del CSV automático y del log/resumen no incluyen manuales; sus totales monetarios conciliados sí. Se conserva ese contrato y se muestran los controles completos, incluidos N:M y ceros, en UI/manifiesto. No interpretar el total de registros del log compatible como la partición completa del motor. La numeración local es determinista por lado, actuales antes de arrastre, hash ordinal/fila/ID; el manifiesto permite relacionarla con IDs durables.

Se fijan explícitamente CRLF, UTF-8 sin BOM y formatos de plantilla para la opción original, con formatos alternativos publicados disponibles. La biblioteca Shared no está disponible: BOM, escape, codificación efectiva y formatos dependientes de cultura siguen pendientes de homologación interna. Las pruebas sintéticas de estructura y bytes reproducibles no equivalen a aceptación por sistemas bancarios externos.

## Verificaciones efectivas

Release sin errores ni advertencias. **122 pruebas ejecutadas y aprobadas, cero fallidas u omitidas**: las 86 regresiones anteriores más 36 casos de Paquete 4. PostgreSQL real, cuentas y movimientos sintéticos; no EF InMemory. Se probaron cierre/reintentos, doble autorización y responsables, invalidación, signos/ceros/ausencias, ajustes, tres períodos, arrastre, solapamiento, huecos, concurrencia, rollback por fallos de posición/auditoría, inmutabilidad SQL, aislamiento, permisos, originales/artefactos alterados, rutas HTTP, perfiles alternativos y regeneración.

**11 comprobaciones completas aprobadas en Chrome**, HTTPS confiable, sin errores JavaScript: primer período PRE/automática/cancelación/POST/ceros; cierre directo y once artefactos; descargas con SHA-256 y regeneración idéntica; segundo período con IDs anteriores y diferencias visibles; ajustes autorizados; aprobación por otro usuario; tercer rango con hueco y exportación; anulación dual conservando archivos; reproceso nuevo sin duplicar arrastre; rechazo de anulación con sucesor; primer manifiesto/snapshot sin cambios tras todo el recorrido. No se contabilizan como aprobados los intentos incompletos anteriores. Además, **una comprobación Chrome adicional aprobada** reabrió el preliminar sintético de Paquete 3 después del reinicio, conservó sus seis grupos y lo recalculó como revisión nueva mediante el fallback de entradas antiguas. Total: **12 comprobaciones web aprobadas**. Resultados/capturas en `tmp/package4-web`, excluidos de Git.

Pruebas: `tools/Test-Local.ps1` (opcional `-Filter` para repetir casos afectados); `tools/Test-WebPackage4.ps1` con servidor local y Node/Playwright/Chrome. La opción web `-Legacy` requiere los resultados sintéticos conservados de Paquete 3. TRX en `tests/iMatch.Cartera.Tests/TestResults/package4.trx`. Métricas en `tmp/package4-database-performance.json`, `tmp/package4-carry-performance.json` y `tmp/package3-engine-performance.json`; este último es el archivo de medición heredado, ejecutado nuevamente en Paquete 4.

## Mediciones observadas

Equipo local, última suite de 122 pruebas. Milisegundos; no son objetivos ni garantías de capacidad productiva. Los volúmenes en memoria resolvieron todas las filas en automática; PRE/POST vacíos. Los picos de memoria pertenecen al proceso compartido de pruebas.

| Motor puro | Preparación | Automática | Cancelación | Controles/huella | Total | Pico residente del proceso |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10.000 | 30,92 | 7,84 | 0,14 | 84,07 | 122,98 | 90,2 MiB |
| 100.000 | 46,43 | 202,56 | 4,25 | 587,08 | 840,36 | 152,1 MiB |
| 500.000 | 194,01 | 675,11 | 13,16 | 1.290,00 | 2.172,30 | 402,2 MiB |

En 500.000 filas, aproximadamente 1.696 MiB de asignaciones acumuladas del motor, recuperables por GC; no equivalen a memoria residente.

| PostgreSQL real, 10.000 movimientos | Automáticos | Todos pendientes |
| --- | ---: | ---: |
| Importación de dos archivos | 1.039,55 | 1.072,39 |
| Preliminar, incluido commit | 1.067,67 | 1.083,15 |
| Confirmación/preparación y snapshot | 113,62 | 161,58 |
| Once artefactos definitivos | 652,54 | 816,40 |
| Período siguiente: nuevas entradas y recuperación | 170,14 | 1.575,23 |

En el caso automático: lectura 68,00 ms, motor 73,65 ms, persistencia preliminar antes del commit 895,86 ms. Configuración/importación/preliminar: 2.188,81 ms; suma de etapas medidas hasta exportación: 2.954,97 ms, sin pequeñas consultas de verificación fuera de los temporizadores. Aproximadamente 308,5 MiB asignados durante el recorrido y pico residente del proceso de 568,9 MiB, compartido con otras pruebas.

Para recuperar 10.000 pendientes más dos actuales: lectura de PostgreSQL 351,35 ms, motor 70,56 ms, persistencia 998,98 ms antes del commit; 1.452,36 ms de preliminar incluido commit. Se verificaron exactamente 10.002 movimientos físicos, no 20.002: el arrastre reutiliza identidades. No se ejecutó importación/cierre completo de 100.000 o 500.000 filas en PostgreSQL; esos volúmenes se midieron únicamente en el motor puro.

## Defectos corregidos y límites

Durante las verificaciones se corrigieron: selección booleana de autorización/perfil/procedencia que no persistía correctamente desde HTML; consulta de movimientos ya consumidos que no aprovechaba el índice por relación (cierre sintético de aproximadamente 6,9 s a 118 ms); distinción operador/autorizador en histórico; interpretación de campos monetarios vacíos y compatibilidad de entradas de preliminares anteriores (`{}` frente a array explícito); formato del log; consulta de integrantes desde detalle de solo lectura y exposición de originales al autorizador sin otorgarle edición. Se corrigieron también esperas/selectores de la automatización antes de contabilizar resultados.

No hay retención automática, limpieza de archivos privados huérfanos ni servicio de exportación en segundo plano: el lote pendiente permite recuperación explícita desde la UI. Un proceso interrumpido deja evidencia pendiente/fallida y nunca declara disponible un artefacto parcial. No se puede garantizar el resultado de una respuesta HTTP perdida, pero un reintento devuelve el mismo cierre sin duplicarlo. Las pruebas inyectan fallos reales de PostgreSQL/almacenamiento y reintentos; no simulan una caída física del sistema ni una pérdida de red del VPS.

Homologación de consumidores/Shared, datos reales, capacidad acordada, retención, RPO/RTO, backup/restauración y operación productiva corresponden a revisión posterior del equipo. Arquitectura futura conservada: Ubuntu 24.04, PostgreSQL nativo privado, Kestrel, Nginx HTTPS y systemd, sin Docker; diferencias solo por configuración externa. VPS sin instalar/configurar.

Aplicación local: [https://localhost:7246](https://localhost:7246). Credenciales sintéticas fuera de Git; guía [GUIA_PRUEBAS_INTERNAS.md](GUIA_PRUEBAS_INTERNAS.md). Índice revisado contra credenciales locales conocidas y rutas operativas prohibidas. Commit local de cierre del MVP, sin push. Implementación detenida para revisión funcional del equipo.
