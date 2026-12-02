# Plan de desarrollo del MVP

Fecha: 2 de diciembre de 2026. Tres fases, sin implementación en esta entrega. Dependencias contables y de producto en documento 06. Estimaciones orientativas en semanas-persona de trabajo efectivo, sujetas a ajustes después del primer incremento.

## Fase 0 — Ingeniería inversa y planificación

Entregada: análisis estático del original y del instructivo; catálogo de reglas con archivo/línea; anomalías diferenciadas; matriz de reutilización; arquitectura, persistencia y decisiones; plan sintético; `.gitignore`, repositorio local y commit documental. No equivale a homologación funcional ni a prueba del comportamiento de PostgreSQL del sistema original.

Salida: revisión del equipo y autorización explícita para Fase 1. Resolver al menos D01–D06 antes de implementar reglas definitivas; trabajos de infraestructura pueden avanzar tras aprobación de la fase sin inventar esas decisiones.

## Fase 1 — MVP funcional completo

| Paquete secuencial | Entrega verificable | Dependencias | Estimación |
| --- | --- | --- | --- |
| Base y acceso | Solución mínima .NET 10; PostgreSQL local Docker; configuración externa; Identity, roles/permisos, sesiones, contraseña/recuperación/SMTP; layout y logo oficial | Aprobación de fase, D08 | 1,5–2 semanas-persona |
| Configuración y persistencia | Relación y nombres configurables; perfiles, normalización, correspondencias/cancelaciones versionadas; procesos/estados, archivos y auditoría | Modelo 04, D04/D06/D07 | 1–1,5 |
| Importación e integridad | Carga por lado, hash, parser, controles de cantidad/saldos/fechas, posición inicial y recuperación automática de pendientes; errores en español | D01/D04/D06; archivos sintéticos | 1,5–2 |
| Motor y manuales | PRE atómico, automática 1:1 con correspondencias, cancelación autorizada, POST atómico, duplicados según política, vista preliminar y controles | D02/D03/D05; reglas 02 | 2–3 |
| Cierre, histórico y exportación | Confirmación atómica e idempotente, snapshots, pendientes, contratos genéricos, auditoría, búsqueda, anulación de última y reproceso | D06/D07/D08 | 2–3 |
| Integración de aceptación | Concurrencia real PostgreSQL, fallos/recuperación, permisos por recursos, recorrido completo, documentación operativa breve en español | Todos los paquetes | 1–2,5 |

Total orientativo Fase 1: **9–14 semanas-persona**. Con una persona a dedicación completa puede aproximarse a 9–14 semanas laborables más demoras de revisión; no se promete reducción lineal con más personas. Mayor incertidumbre: contratos externos, precisión/moneda, desempates y aceptación de manuales. El motor puro es acotado; el cierre y reproceso son el núcleo de complejidad.

No quedan para una fase posterior funciones expresamente requeridas del MVP: pendientes, PRE/POST, cancelaciones, confirmación, exportación, histórico, anulación, reproceso, seguridad y auditoría deben estar integrados antes de cerrar Fase 1. Los informes CSV operativos tienen prioridad; XLSX/PDF pueden reutilizarse para consulta sin sustituir contratos de salida.

### Aceptación del MVP

El operador configura una relación sin nombres fijos, publica reglas, carga posición inicial sintética una vez, importa el primer período y ve controles antes de calcular. Ejecuta PRE, automática, cancelaciones y POST; el preliminar muestra todos los movimientos y diferencias. Al confirmar, solo queda una versión vigente; exportaciones corresponden al snapshot y al abrir el siguiente período se arrastran exactamente los pendientes.

Un segundo operador no puede cerrar sobre pendientes obsoletos ni confirmar el mismo período. Un fallo antes del commit no publica cierre parcial. Tras fallo de exportación puede recuperar archivos sin recalcular contabilidad. Solo se anula la última confirmada, con permiso y motivo, conservando histórico; reprocesar crea una revisión nueva. Usuarios sin permiso no pueden lograr las acciones mediante endpoints directos. La instalación y ejecución no requieren iMatch ni archivos de su instalación.

## Estrategia de pruebas sintéticas

No hay resultados de pruebas ejecutadas en Fase 0. Los casos siguientes son trabajo de desarrollo y su resultado esperado depende de las decisiones aprobadas. Fixtures con IDs `SYN-*`, nombres genéricos y datos generados; no copiar filas de capturas del instructivo. Registrar versión de reglas, semilla y resultado esperado en cada caso.

| Caso | Datos/variación sintética | Resultado que debe verificarse |
| --- | --- | --- |
| T01 Pareja 1:1 | C100 procesadora y D100 entidad, misma referencia, correspondencia válida | Una pareja automática, dos miembros y pendiente vacío |
| T02 Correspondencia prohibida | Mismos datos sin regla o regla de otra versión/relación | Ambos pendientes; ningún cruce implícito |
| T03 Tipos/importes | Igual tipo; importe diferente; referencia diferente | No conciliar por similitud ni por saldo total |
| T04 Referencias duplicadas | Dos C100 frente a un D100, fechas distintas y repetidas | Una pareja, una pendiente, desempate D03 repetible y sin doble consumo |
| T05 Importes repetidos | Igual importe con distintas referencias, ceros iniciales y referencia larga | Cruces solo por referencia aprobada; no truncar ni perder ceros |
| T06 Fechas | Fechas distintas, años cortos, siete/ocho dígitos, bisiesto e inválidas | Parser según perfil; cruce según D02; inválidas rechazadas sin persistencia parcial |
| T07 Cancelación permitida | C75/D75 mismo lado/asiento/referencia autorizado | Pareja cancelada posterior a automática; dos miembros y saldo cero |
| T08 Cancelación prohibida | Asiento no autorizado, distinto asiento/referencia o lado no habilitado | Permanecen pendientes; sin cancelación automática general |
| T09 Prioridad | Movimiento candidato tanto a automática como a cancelación | PRE/automática lo consume antes; cancelación usa únicamente disponibles |
| T10 PRE y POST | Lote balanceado en PRE y otro en POST con remanentes | Conteos y grupos independientes; ambos quedan auditados, sin interferencia |
| T11 Manual inválido | Desbalance, inexistente, ambigüedad, miembro repetido, dos importes activos o ya cancelado/conciliado | Rechazar lote/grupo completo según D05; no confirmar filas anteriores |
| T12 Saldos | Inicial/final positivos, cero y negativos, saldos ausentes, diferencias de un centavo | Cero informado se valida, ausente no se interpreta como cero; aceptación conforme D01 |
| T13 Número de filas | Cabecera declara 0, N, cantidad errónea, solo cabecera, archivo vacío | Contrato de controles explícito; errores claros sin omitir silenciosamente entradas |
| T14 Representación monetaria | `100`, `100.00`, coma decimal, miles, escala excedida, negativos, importe máximo | Sin redondeo/truncamiento implícito; comportamiento aprobado D04, casos de desbordamiento |
| T15 Arrastre | Tres períodos, pendientes iniciales y actuales parcialmente resueltos | Mismo ID original, sin duplicación, partición exacta y controles de jornada separados del arrastre |
| T16 Reimportación | Mismos bytes con distinto nombre; doble clic; carga repetida por otro actor | Advertencia/rechazo y control idempotente; no deduplicar filas legítimas del archivo |
| T17 Reproceso | Anular última, restaurar predecesor y confirmar revisión nueva | Histórico íntegro, pendientes restituidos, nuevas trazas; rechazar anular un período con sucesor |
| T18 Partición contable | Universo con todos los estados, ambos lados, actual/arrastre | C01–C12: identidad y sumas por lado/tipo, manuales incluidos en cantidades |
| T19 Fallos | Excepción durante grupo, COPY, cálculo y antes del commit | Rollback; sin cierre, pendientes o marcas parcialmente publicados |
| T20 Fallos posteriores | Respuesta perdida después del commit, caída de proceso y disco lleno al exportar | Consulta/reintento por ID; un solo cierre, artefactos reintentables |
| T21 Concurrencia | Dos conexiones confirman misma relación/período; períodos solapados y sucesivos; confirmar frente a anular | Uno avanza, otro recibe conflicto o espera controlada; sin doble consumo |
| T22 Reglas versionadas | Editar/publicar reglas mientras existe preliminar | El proceso conserva snapshot; revalidar/recalcular según política, sin modificación histórica |
| T23 Seguridad | Acceso de otra organización/relación, rol insuficiente, sesión revocada, CSRF, SQL con apóstrofes | Denegación del lado servidor, SQL parametrizado y auditoría sin secretos |
| T24 Archivos | Traversal, extensión falsa, carga incompleta, checksum alterado, dueño distinto, exceso de tamaño/ZIP si se admite | Rechazo y limpieza segura; archivo fuera de web y sin importación automática indebida |
| T25 Contratos de salida | Ejemplos sintéticos aprobados por contrato, comillas/delimitadores, cultura es-PY/Linux, orden e IDs | Columnas/posición/escape/encoding/hashes esperados y reentrada de pendientes |
| T26 Recorrido UI | Configurar → importar → validar → PRE → calcular → POST → confirmar → histórico/exportar → siguiente período | Español, permisos, progreso tras reconexión y logo correcto |

Pruebas unitarias: parser, normalizador y motor puro. Pruebas de propiedades: ninguna fila se consume dos veces, partición exacta, sumas conservadas y determinismo con mismo orden/versión. Integración: PostgreSQL aislado con usuario no privilegiado para constraints, precisión, COPY, transacciones y locks; no sustituirlo por EF InMemory. E2E: recorridos operativos críticos, autorización y reconexión de Blazor. No escribir pruebas que solo reproduzcan línea por línea la implementación.

Antes de cada paquete: revisar contratos y datos sintéticos esperados. Al completarlo: ejecutar pruebas relevantes y registrar comando, versión, fecha, totales y limitaciones reales. Ningún número de pruebas aprobadas se presupone en este plan.

## Fase 2 — Validación y preparación para producción

Estimación orientativa: **3–5 semanas-persona**, más la disponibilidad del equipo interno para validación histórica. Puede aumentar si aparecen reglas no documentadas o cambios contractuales de terceros.

1. Equipo iMatch ejecuta internamente archivos reales y compara por ID lógico, pareja, cancelación, manuales, pendientes, importes, saldos y salidas. Entregar a desarrollo únicamente diferencias anonimizadas/sintéticas y decisiones autorizadas, sin incorporar archivos reales al repositorio.
2. Clasificar divergencias: defecto técnico, regla faltante, diferencia de formato, defecto histórico o cambio contable deliberado. Aprobar los cambios que alteran resultados antes de corregirlos; registrar versión y repetir comparación afectada. No igualar ciegamente un defecto histórico.
3. Medir rendimiento con volúmenes acordados D09: ingestión, cálculo, cierre, exportación, memoria, paginación y locks. Optimizar con evidencia, sin introducir microservicios por anticipación.
4. Revisar permisos, sesiones/MFA, CSRF/TUS, dependencia de secretos, índices y acceso a archivos; actualizar paquetes y verificar licencias de código/recursos reutilizados. Ensayar backup/restauración y caída/reinicio.
5. Publicar en entorno de homologación Ubuntu/Nginx/systemd, con PostgreSQL como servicio, sin Docker. Ejecutar migraciones con usuario separado, HTTPS/WebSocket, monitoreo, procedimiento de rollback de aplicación y restauración probada.
6. Equipo interno aprueba resultados y excepciones, contratos externos y operación; habilita producción y primer cierre supervisado. Datos de arranque y accesos reales los gestiona internamente el equipo.

Criterio de cierre: evidencia firmada/registrada por el equipo de aceptación, diferencias explicadas, invariantes y pruebas críticas aprobadas, restauración demostrada y despliegue repetible. Solo entonces se puede declarar compatibilidad validada en el alcance de los casos comparados; no equivalencia universal sin evidencia.
