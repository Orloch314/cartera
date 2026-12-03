# Paquete 3 — Motor de conciliación automática y manual

Completado el 3 de diciembre de 2026. Paquete 2 aprobado por el usuario. No se implementaron confirmación, autorizaciones finales, anulación histórica, arrastre entre cierres ni exportaciones bancarias definitivas.

## Resultado

- Motor específico puro en Core, sin Blazor, archivos o PostgreSQL. Recibe movimientos normalizados, pendientes aplicables, configuración publicada concreta e instrucciones manuales. Ejecuta PRE → automática → cancelaciones habilitadas → POST → pendientes → controles.
- Automática exacta 1:1: lados distintos, referencia completa, importe decimal equivalente, naturaleza opuesta y correspondencia activa autorizada. Sin condición de fechas ni ventana. Prioridad por fecha tipada, hash ordinal, fila e ID durable; elección cronológica entre candidatos de correspondencias N:M. No se eliminan duplicados.
- Cancelaciones 1:1 por lado y catálogo activo, después de automática: referencia/importe/descripción idénticos y naturalezas opuestas. Entidad habilitada y procesadora deshabilitada por defecto.
- Grupos manuales PRE/POST por IDs, 1:1/1:N/N:1/N:M, clasificación, observaciones, autor/fecha/configuración y origen de archivo. Balance exacto total o por clasificación, incluidos negativos y ceros, sin alterar movimientos. Conservación de cada ID, cantidades e importes por lado/naturaleza/estado; acumulación interna exacta sin desbordamientos o redondeos intermedios.
- Interfaz simultánea de ambos lados, selección múltiple conservada entre filtros y páginas, búsqueda de referencia/descripción, fechas/importe/naturaleza/procedencia/clasificación, orden y páginas de 50 filas. Selección visible, totales y diferencias en vivo; guardar queda deshabilitado si el balance no cumple. Edición, consulta y retiro explícito de grupos.
- Importación manual mediante los perfiles PRE/POST de nueve columnas ya configurados. Fecha inicial, referencia, naturaleza/lado e importe identifican candidatos, respetando la descripción informativa original. No hay elección arbitraria ante ambigüedad; las filas de cero requieren ID explícito. Revisión y original privados con SHA-256; aplicación íntegra en una sola revisión/transacción. Observaciones por fila conservadas en revisión/original y descarga autorizada. La edición de un grupo importado conserva su procedencia.
- Recalcular genera una revisión nueva e invalida la vigencia de la anterior mediante la cabecera. Si un cambio PRE hace inviable un POST, se conserva la instrucción y se publica un preliminar **con conflictos**, hasta editarla o retirarla explícitamente.
- Resultados distinguen parejas, grupos y movimientos resueltos; muestran actuales/anteriores, pendientes, totales exactos y diferencias. Saldos por archivo: apertura informada/operativa, cierre informado/calculado, diferencia y ausencia explícita. Apertura operativa igual a informada mientras no haya ajustes autorizados; no existe cierre anterior confirmado en este paquete.

## Persistencia y seguridad

Se reutilizan configuración/versiones, normalización/importación, movimientos inmutables, períodos, acceso, sesiones, filtros cerrados, auditoría, almacenamiento privado y presentación de los paquetes anteriores. No se copió ni ejecutó código de los directorios de referencia.

Migración `20261203131725_PreliminaryReconciliation`, SQL revisado y aplicado por el migrador a las dos bases existentes: cuatro tablas (cabecera, revisión, disposición individual y revisión de archivo manual), claves compuestas, unicidad por movimiento/revisión, índices y cinco triggers. Revisiones completas y sus miembros inmutables, inclusión tardía de miembros prohibida, cabecera coherente y sin eliminación de historia. Se conserva toda la información previa.

Cada revisión fija tenant/relación/período, manifiesto de archivos y hashes, configuración, instrucciones, versión del motor, huella reproducible, usuario/fecha y métricas. Lectura/cálculo fuera del lock; persistencia mediante COPY bajo transacción y lock de relación, con comprobación de revisión esperada. Un conflicto entre operadores impide sobrescribir silenciosamente. Una caída/fallo de COPY revierte revisión, miembros, cabecera y auditoría; nunca expone resultados parciales como válidos.

Permiso `tenant.reconcile` para operador y Admin Tenant, con revalidación de sesión y ámbito. Host sin acceso operativo. IDs de relaciones, archivos, movimientos y revisiones verificados en servidor; claves compuestas refuerzan el aislamiento. Solo se utilizó `imatch-cartera-postgres` 18.4, `127.0.0.1:5436`, bases y roles existentes. Sin recreación de recursos, cambios de políticas ni push. Rol de aplicación sin DDL; arranque normal no migra. Producción nativa sin Docker permanece compatible.

## Verificaciones efectivamente ejecutadas

- Release: **cero errores y cero advertencias**; modelo sin cambios pendientes.
- PostgreSQL real y motor: **86 ejecutadas, 86 aprobadas, cero fallidas u omitidas**: 40 regresiones de paquetes anteriores y 46 casos nuevos. Además, se repitió la concurrencia con dos cuentas de operador distintas: **1/1 aprobada**, sin sobrescritura. Expectativas sintéticas independientes del motor; no se afirma equivalencia con el ejecutable original.
- Cobertura: condiciones exactas y negativas de automática, fechas lejanas, prioridad/desempates, duplicados, equivalencia decimal, negativos/cero, catálogos y switches por lado, precedencia, cardinalidades manuales, PRE/POST, balance total/clasificación, grupos inválidos/doble consumo, identificación ambigua, conservación individual/contable, versión fijada y cambio explícito, reproceso determinista, consultas/filtros/detalle, procedencia de originales, concurrencia, reinicio de servicios, límites de ámbito e inmutabilidad SQL.
- Fallo inyectado mediante trigger **solo en la base sintética**, retirado al finalizar: COPY fallido dejó intactos el preliminar anterior y su revisión, sin miembros/revisión nueva.
- Chrome real: **16 comprobaciones aprobadas**. Incluyen carga de 125 movimientos sintéticos, automática/cancelaciones, PRE y POST, N:M entre páginas/filtros, cero explícito, archivo atómico, ambigüedad con resolución por ID, edición/integrantes, conflicto POST conservado, resultados/saldos, huella determinista, aislamiento, auditoría y reapertura después de **reiniciar el proceso de la aplicación**, conservando huella y seis grupos. Sin errores JavaScript ni correos enviados.

Resultados locales excluidos de Git: `tests/iMatch.Cartera.Tests/TestResults/package3.trx`, `tmp/package3-web`, `tmp/package3-engine-performance.json` y `tmp/package3-database-performance.json`. Ejecutar `tools/Test-Local.ps1`; aceptación web con `tools/Test-WebPackage3.ps1` y `-Resume` después del reinicio (Node, Playwright y Chrome disponibles).

## Mediciones observadas

Última suite, equipo local compartido con pruebas Chrome. Milisegundos; no son objetivos ni garantías de producción.

| Movimientos totales en memoria | Preparación | Automática | Cancelaciones | Controles y huella | Total motor | Pico residente del proceso |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10.000 | 35,55 | 22,06 | 0,22 | 143,04 | 200,90 | 91 MiB |
| 100.000 | 113,14 | 298,43 | 2,29 | 1.067,54 | 1.481,45 | 152 MiB |
| 500.000 | 412,80 | 1.320,84 | 15,59 | 2.601,49 | 4.350,75 | 402 MiB |

Cada volumen resolvió todos sus movimientos en parejas automáticas; PRE/POST vacíos (menos de 0,02 ms), sin cancelaciones elegibles. El pico residente es del proceso de pruebas, no memoria exclusiva por etapa. En 500.000 filas hubo aproximadamente 1.696 MiB de asignaciones acumuladas durante el motor, recuperables por GC; no equivalen a memoria residente.

Prueba completa de **10.000 movimientos en PostgreSQL**: lectura 150,35 ms; preparación 6,19 ms; PRE 0,004 ms; automática 21,45 ms; cancelaciones 0,72 ms; POST 0,004 ms; controles/huella 145,28 ms; motor 173,65 ms; persistencia medida 1.892,77 ms; total medido 2.216,77 ms. Persistencia/total excluyen el commit final. Los volúmenes 100.000 y 500.000 se probaron en el motor en memoria, **no** como importación/persistencia integral de PostgreSQL.

## Defectos corregidos y límites

Se corrigió una proyección de consulta que EF no traducía al aplicar filtros sobre filas paginadas; se agregó su regresión real de PostgreSQL. Se evitan respuestas de búsquedas anteriores que sobrescriban filtros nuevos, se preserva la procedencia al editar grupos importados y se verifican estados/revisiones antes de persistir. Se corrigieron también montajes y sincronización de las pruebas antes de contabilizarlas como aprobadas.

Límites explícitos: grupos web de 2–5.000 IDs; manual CSV de 2 MiB y 5.000 filas, hasta 100 candidatos visibles por fila (si excede, usar selección web). Clasificación de 160 caracteres y observaciones de grupo de 2.000; las observaciones extensas por fila quedan íntegramente en el archivo/revisión. La selección y filtros no guardados son de la sesión de interfaz; grupos y resultados guardados sobreviven al reinicio. Las revisiones crecen sin retención automática. Un cambio explícito de archivos/configuración recalcula todo el preliminar, no una optimización incremental.

Sin cierres/snapshots confirmados no hay arrastre automático ni protección definitiva contra reutilización entre períodos preliminares: esa validación global pertenece al Paquete 4. Comparación histórica con datos reales a cargo de iMatch. VPS y homologación de detalles no verificables de Shared continúan fuera del alcance.

Aplicación: **https://localhost:7246**. Acceso sintético: `tools/Show-DevelopmentAccess.ps1 -Role Operator` o `-Role Tenant`; claves en User Secrets. Commit local, índice revisado sin secretos conocidos ni archivos operativos. Detenerse para revisión funcional; no iniciar Paquete 4.
