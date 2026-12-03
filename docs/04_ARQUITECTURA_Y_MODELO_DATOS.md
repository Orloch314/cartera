# Arquitectura y modelo de datos propuestos

Fecha: 2 de diciembre de 2026. Diseño para aprobación; no implementado. Los comportamientos de referencia y diferencias contables están en 01–02; este documento usa exclusivamente conceptos genéricos del producto.

Actualización: arquitectura aprobada; Paquete 1 implementa su base. Tablas y módulos de conciliación corresponden a paquetes 2–4. Las decisiones aprobadas de 06 prevalecen sobre propuestas anteriores. La instancia local autorizada posteriormente es exclusiva de CARTERA: contenedor `imatch-cartera-postgres`, PostgreSQL 18.4, `127.0.0.1:5436`, volumen `imatch_cartera_postgres_data`. Base `imatch_cartera` y base sintética `imatch_cartera_tests`, roles migrador/aplicación separados. No se modifican otras instancias. Producción será PostgreSQL nativo, Kestrel, Nginx y systemd en Ubuntu 24.04, sin Docker; no se configura el VPS en este paquete.

## Stack y despliegue

| Tecnología | Observación de iMatch | Recomendación |
| --- | --- | --- |
| C#/ASP.NET Core/Blazor | Web y dominio apuntan a `net10.0`; `C:\iMatch2\src\iMatch.Web\Program.cs:27–28,219–221` usa Interactive Server | .NET 10 LTS y Blazor Interactive Server, conservando el modelo de interacción |
| EF Core/Identity | Paquetes 10.0.7 en `src/iMatch.Web/iMatch.Web.csproj:19–22` de iMatch | EF/Identity 10 con parches soportados compatibles; fijar versiones en Fase 1 |
| Npgsql | Proveedor EF 10.0.3 observado en ese proyecto, línea 23 | Proveedor 10.x compatible con EF 10; Npgsql para importación binaria desde cliente |
| PostgreSQL | `C:\iMatch2\compose.yaml:5` declara imagen `postgres:18.4-alpine`; no se consultó un servidor | PostgreSQL 18 con última revisión soportada y validada al instalar. Misma versión mayor local/pruebas/producción |
| Sistema operativo | Guía de iMatch sin Docker indica Ubuntu 24.04 LTS, Nginx y systemd | Ubuntu Server 24.04 LTS como base conservadora, parches del sistema y runtime soportados |

Fuentes primarias consultadas el 2 de diciembre de 2026: [política oficial .NET](https://dotnet.microsoft.com/en-us/platform/support/policy), [notas oficiales Npgsql EF 10](https://www.npgsql.org/efcore/release-notes/10.0.html), [política PostgreSQL](https://www.postgresql.org/support/versioning/). .NET 10 es LTS con soporte hasta noviembre de 2028; PostgreSQL mantiene cada versión mayor durante cinco años. Se recomienda la misma generación que iMatch para reducir cambios de integración, con actualización de parches al comenzar. No se recomienda copiar las revisiones antiguas observadas como si fueran las últimas disponibles.

Desarrollo: aplicación .NET en Windows o Linux, Docker solo para una instancia PostgreSQL local con datos sintéticos y volumen propio. No usar contenedores para web, worker o proxy. Producción: Nginx HTTPS → Kestrel en loopback → PostgreSQL instalado como servicio; proceso .NET iniciado por systemd. Almacenamiento de importaciones/exportaciones y claves fuera de `wwwroot`, con usuario de servicio propio. Nginx debe admitir WebSocket de Blazor, límites de carga y timeouts coherentes con TUS.

## Estructura mínima

Monolito modular, una aplicación y una base, sin microservicios ni broker. Proyectos sugeridos:

- `iMatch.Cartera.Core`: movimientos tipados, reglas, invariantes, cálculo puro y contratos de aplicación.
- `iMatch.Cartera.Infrastructure`: EF/Npgsql, Identity persistida, almacenamiento, carga y exportadores.
- `iMatch.Cartera.Web`: Blazor, endpoints autorizados y coordinación de casos de uso. BackgroundService para trabajos durables en la misma aplicación.
- `iMatch.Cartera.Tests`: pruebas unitarias e integración aislada.

La aplicación coordina casos de uso; el motor no conoce SQL/Blazor. No introducir repositorios genéricos, event sourcing ni un framework de workflows. Una tabla de trabajos con estado/lease y un servicio en segundo plano permiten progreso y recuperación. En Fase 1 se ejecuta una sola instancia de la aplicación; los controles PostgreSQL deben proteger igualmente contra peticiones concurrentes. Un proceso de cálculo no depende de que el navegador permanezca conectado.

Multitenancy obligatorio. Cada tenant podrá tener varias relaciones con perfiles, reglas, autorizaciones, saldos, pendientes, procesos, históricos, snapshots y exportaciones propios. `TenantId` identifica la organización y `RelationshipId` distinguirá relaciones en paquetes 2–4. El motor común no contiene nombres comerciales. Se separa administración host de acceso operativo tenant. Los contextos EF son nuevos por operación, con filtros y guardas de escritura; el ámbito no se recibe de parámetros controlados por el navegador.

## Flujo operativo y estados

```mermaid
flowchart LR
  A[Borrador] --> B[Validando]
  B --> C[Preparado]
  C --> D[Calculando]
  D --> E[Preliminar]
  E --> F[Confirmado]
  F --> G[Anulado]
  B --> H[Fallido]
  D --> H
  H --> A
```

Las etiquetas visibles estarán en español; se permiten identificadores internos ingleses. Cargas incompletas no integran el universo validado. Un fallo conserva el diagnóstico y no cambia el último cierre. Cada reintento crea un intento identificable; si cambia archivo, manual o regla, se invalida el resultado preliminar y se recalcula. La transición a Confirmado exige versión vigente del borrador y de la cabecera de relación.

PRE se aplica durante el cálculo antes del motor; POST se prepara contra sus remanentes y provoca un nuevo cálculo/versionado del preliminar. El usuario ve disponibles y seleccionados, totales C/D y diferencia antes de guardar un grupo. No se presenta `par_id=-1` ni detalles internos al operador.

Anulado es un estado histórico terminal, no un borrado. Reprocesar crea un nuevo proceso con vínculo al anulado y revisión siguiente del período. Las reglas y archivos del cierre previo permanecen consultables.

## Modelo relacional lógico

No es una migración ejecutable. Los nombres son internos y genéricos. PK `uuid` para agregados; movimientos pueden usar `bigint` identity para inserción masiva. Todas las FK operativas deben comprobar el mismo ámbito mediante claves compuestas `(organization_id, relationship_id, id)` donde corresponda.

| Tabla | Datos principales | Restricciones y propósito |
| --- | --- | --- |
| `organization` | id, nombre, estado | Propietario de datos; no catálogo precargado de clientes |
| `party` | id, organization_id, nombre configurable, tipo entidad/procesadora | Nombre comercial separado del ID durable |
| `reconciliation_relationship` | id, organization_id, financial_entity_id, processor_id, moneda, zona, estado | Dos roles distintos, misma organización; moneda y escala explícitas |
| `relationship_head` | relationship_id PK, last_confirmed_process_id, revision | Punto de serialización, bloqueo y detección de borradores obsoletos |
| `configuration_version` | id, relación, número, estado borrador/publicado, vigencia, hash, actor/fecha | Versión publicada inmutable; agrupa perfiles y reglas |
| `file_profile` | id, configuration_version_id, rol de archivo, delimitador, encoding, columnas, formatos fecha/importe | Parser parametrizado limitado; nada de expresiones SQL ejecutables configurables |
| `normalization_rule` | id, versión, orden, campo, operación, parámetros | Operaciones permitidas y deterministas, valor original conservado |
| `correspondence_rule` | id, versión, descripción procesadora, asiento entidad, estado | Unicidad de pareja dentro de versión, igualdad exacta inicial |
| `cancellation_rule` | id, versión, lado autorizado, asiento, estado | No habilitar el lado procesadora implícitamente |
| `imported_file` | id, ámbito, rol, nombre presentado, storage_key generado, bytes, sha256, estado, actor, fechas | SHA-256 de bytes originales, tamaño, ruta ajena al nombre del usuario, inmutable después de validación |
| `file_control` | file_id, saldo inicial/final nullable, cantidad declarada nullable, sumas y cantidad calculadas, errores | Un cero informado es distinto de NULL; controles por archivo y lado |
| `movement` | id, ámbito, file_id, source_row, lado, tipo C/D, fechas inicial/final, descripción/referencia originales y normalizadas, amount, procedencia inicial/período | Único `(file_id,source_row)`; no deduplicar por referencia/importe. Moneda de la relación |
| `reconciliation_process` | id, ámbito, period_start/end, revision, previous_process_id, reprocesses_id, configuration_version_id, estado, input_hash, draft_revision, actor/fechas | Cadena por relación; proceso identificado antes de cargar; revisiones históricas |
| `process_file` | process_id, file_id, rol | Cardinalidad controlada por perfil; diferencia movimientos actuales de carga inicial |
| `process_item` | process_id, movement_id, procedencia actual/arrastre, estado pendiente/automático/cancelado/manual, resolution_group_id nullable | PK `(process_id,movement_id)`; FK de movimiento en mismo ámbito; único estado por fila |
| `resolution_group` | id, process_id, kind, stage PRE/automática/cancelación/POST, applied_rule_id, totales, motivo, actor | Pareja 1:1 para automática/cancelación; N miembros para manual balanceado. Referencia a regla de la versión del proceso |
| `manual_instruction` | id, process_id, draft_revision, etapa PRE/POST, motivo, actor, estado | Solicitud explícita; miembros por FK a `process_item`, selección única y sin SQL interpolado |
| `pending_snapshot` | process_id, movement_id, saldo/tipo consultable por movimiento, origen original | Remanentes al confirmar; FK al `process_item` pendiente. Se conserva para cada cierre |
| `current_movement_state` | relationship_id, movement_id, estado disponible/resuelto, last_process_id, revision | Proyección mutable bajo lock; impide reusar resueltos en otros procesos vigentes, no sustituye el histórico |
| `process_control` | process_id, lado, tipo, procedencia, cantidades y sumas por disposición, diferencias | Evidencia de las invariantes; no inferir manuales del conteo de parejas |
| `process_attempt` / `processing_job` | process_id, attempt, estado, heartbeat, lease, progreso, error sanitizado | Reintentos durables e idempotentes, sin publicar parciales |
| `export_artifact` | id, process_id, contract_version, clase, storage_key, sha256, bytes, estado | Exportaciones regenerables desde snapshot confirmado, fallos/reintentos visibles |
| `audit_event` | id, ámbito, proceso opcional, UTC, actor ID, acción, motivo, revisión anterior/nueva, datos mínimos | Inserción en la misma transacción contable; aplicación sin UPDATE/DELETE general sobre eventos |
| `reversal_operation` | id, process_id, motivo, autorizador, fecha, head_revision_before/after | Una anulación efectiva por cierre; no borra resultados ni archivos |
| Tablas Identity / SMTP | usuarios, roles, claims, tokens, configuración de correo protegida | Tablas propias y nuevas claves; permisos por recursos, sin dependencia de iMatch |

`process_item.resolution_group_id` apunta a un grupo del mismo proceso con FK compuesta. Un CHECK vincula pendiente ↔ grupo nulo y estado resuelto ↔ grupo no nulo. La cardinalidad, balance, lado, regla y disponibilidad de grupos se validan en la operación transaccional y, para condiciones cruzadas críticas, mediante constraint trigger diferido. No basta un CHECK de una sola fila para probar un balance entre miembros.

El snapshot de pendientes puede implementarse como subconjunto materializado de `process_item`; no se duplican movimientos al arrastrar. La procedencia `arrastre` referencia el mismo movimiento original y conserva archivo/fila, evitando nuevas identidades cada día. La proyección actual se actualiza al confirmar/anular; los snapshots ya confirmados permanecen intactos.

### Tipos e índices

- C# `decimal`, PostgreSQL `numeric(20,4)` como propuesta inicial; no fijar escala funcional de cuatro decimales sin D04. Rechazar exceso de precisión antes de insertar para impedir redondeo silencioso. Si se requiere más de 16 dígitos enteros, ajustar a una combinación dentro de la capacidad de `decimal`.
- Fechas contables `DateOnly`/`date`; instantes `DateTimeOffset` UTC/`timestamptz`. Zona configurada para presentación. Mantener texto original para trazabilidad, no ordenar fechas como texto.
- Referencias como texto, conservando ceros iniciales. Descripciones con longitud suficiente y límites explícitos; no truncar silenciosamente a 50 caracteres.
- Índices para `(relationship_id,estado,period_end)`, `(relationship_id,lado,referencia_normalizada,amount,tipo)`, `(process_id,estado,movement_id)`, `(relationship_id,period_start,period_end,revision)`, `(organization_id,occurred_at)` y hash de archivo.
- Índice único parcial por relación/período exacto para procesos vigentes; revisión histórica única por relación/período/revisión. La definición de estados vigentes incluye borradores activos y confirmados, excluye fallidos abandonados/anulados. Los períodos solapados, aunque no idénticos, se rechazan bajo lock; un índice de igualdad solo no los impide.
- Duplicación de carga: impedir que el mismo archivo validado se asigne dos veces al mismo rol/proceso y detectar `(relación,lado,rol,sha256)` ya aceptado. Una revisión de reproceso puede referenciar el archivo original; no debe sortear controles copiando bytes con otro nombre.

## Confirmación transaccional

1. Calcular en tablas/resultados de borrador aislados por proceso y revisión; no modificar la proyección de pendientes confirmados.
2. Abrir transacción, adquirir `pg_advisory_xact_lock` por relación y `SELECT ... FOR UPDATE` sobre `relationship_head`. El lock cubre **toda la relación**, no solo el período, porque comparte arrastre. Ordenar IDs si una operación necesita más de una relación.
3. Revalidar permiso del actor, estado preliminar, draft_revision, versión de cabecera, hash de entradas, reglas fijadas y disponibilidad actual de movimientos. Verificar que el proceso usa exactamente el snapshot de su predecesor vigente.
4. Rechazar período repetido, solapado, fuera de secuencia o con hueco no autorizado (D07). Validar grupos, balance e invariantes C01–C12.
5. Guardar resultados finales, controles, snapshot de pendientes, proyección actual, evento de confirmación y trabajo de exportación durable; cambiar estado a Confirmado y avanzar head/revisión en **un commit**.
6. Generar archivos después del commit desde snapshot, primero en temporal y después publicar mediante renombrado atómico por artefacto. Un fallo de disco no desconfirma contabilidad; deja exportación fallida/reintentable. Marcar salidas preliminares expresamente y no entregarlas como cierre definitivo.

Para transacciones bajo READ COMMITTED, el lock de cabecera más las constraints y revalidación serializan las mutaciones por relación. Toda ruta que cambie reglas activas, pendientes, cierre o reversión debe participar del mismo protocolo; no es suficiente proteger solo el botón. Controlar timeout y devolver “La relación está siendo procesada” o conflicto de revisión en español. No mantener transacciones abiertas durante carga o interacción humana.

Si hay caída durante cálculo, el lease vencido permite declarar intento interrumpido y reintentar idempotentemente desde las entradas inmutables. Si cae durante confirmación, PostgreSQL confirma todo o revierte todo; consultar estado por ID antes de reintentar. Respuesta HTTP perdida después de commit no debe crear otro cierre.

### Anulación y reproceso de la última conciliación

Bajo el mismo lock, comprobar que el proceso sea el último confirmado, que no haya sucesores ni trabajos dependientes activos y que el solicitante tenga permiso y motivo. Registrar operación, marcar cierre anulado, restituir la proyección desde el snapshot del predecesor y actualizar head/revisión en una sola transacción. No alterar grupos, miembros, hashes o artefactos del cierre anulado. Las descargas deben mostrar su condición de anulado.

Para la primera conciliación, restaurar la posición inicial auditada, no un conjunto vacío arbitrario. El nuevo proceso referencia el anulado; puede conservar sus archivos o importar sustitutos autorizados con nueva trazabilidad. No permitir edición directa del cierre confirmado. Triggers/permisos deben aceptar únicamente la transición de anulación por operación controlada y no UPDATE libre de resultados.

## Seguridad y operación

Identity y autorización del lado servidor; roles iniciales propuestos: administración de usuarios/configuración, operación, confirmación/anulación y consulta de auditoría. Permisos separados aun si una persona acumula algunos según política aprobada. Revisar MFA para roles privilegiados, duración de sesión, recuperación y baja inmediata. D08 determina si se exige doble control antes del cierre.

Cookies Secure/HttpOnly/SameSite, antiforgery en operaciones de navegador, CSP y proxies conocidos. Revalidar ámbito en cada consulta, carga, descarga y trabajo. No considerar suficiente ocultar menús ni conocer un GUID. TUS requiere validar actor, organización, relación, expiración y propietario en cada acceso y finalización; probar protección CSRF equivalente cuando no utilice antiforgery normal.

SQL parametrizado; COPY FROM STDIN mediante Npgsql, nunca rutas aportadas al `COPY FROM '/ruta'` del servidor. Usuario de aplicación sin superuser ni DDL; migraciones con identidad separada. Archivos con nombre generado, límites y validación estructural, cuarentena fuera de raíz web, rechazo de traversal y expansión ZIP excesiva. Inicialmente aceptar solo los formatos requeridos; ZIP no es requisito de compatibilidad por existir en iMatch.

Secretos por configuración externa protegida o servicio de secretos; claves Data Protection nuevas con permisos de sistema y copia segura. No portar ningún almacén o clave del proyecto de referencia. SMTP protegido; TLS y acceso mínimo. Hash de bytes originales y artefactos; manifiesto con hashes, versión de motor/reglas/perfiles, IDs y fecha para reproducibilidad. Hash por sí solo no impide que un administrador de infraestructura manipule datos: permisos, backups y auditoría son controles complementarios.

Auditar importación/rechazo, cambio/publicación de reglas, manuales PRE/POST, cálculo, confirmación, anulación, reproceso, exportación y acceso administrativo. Evitar contraseñas, tokens y filas bancarias completas en logs técnicos. Definir retención y resguardo con el equipo; recuperación mediante backup PostgreSQL y archivos/claves consistentes, y ensayo de restauración en Fase 2. La propuesta no equivale a certificación regulatoria.

## Interfaz de operación

Cabecera con logotipo oficial de `C:\imatchcartera\logo\Logotipo iMatch CARTERA en azul turquesa.png`, nombre de organización y ambiente real; conservar lenguaje visual de iMatch, sin iniciar rediseño completo. Menú breve: Conciliar, Histórico, Configuración y Administración según permisos.

Una página de conciliación con cuatro pasos visibles:

1. **Preparar**: relación, período, dos cargas y pendientes anteriores recuperados; importación inicial solo si la relación no tiene posición previa.
2. **Validar y ajustar**: errores por archivo/fila, controles por lado y grupos PRE.
3. **Revisar**: ejecutar automática/cancelaciones, remanentes, grupos POST, totales y diferencias; cualquier cambio invalida el preliminar.
4. **Confirmar y exportar**: resumen del universo y reglas, confirmación definitiva, descargas e histórico.

Tablas paginadas con filtros de lado/estado/fecha/referencia y sumas del universo completo claramente distintas de la página. Cruces manuales con panel de seleccionados, motivo, etapa y balance; bloquear doble uso. Progreso consultable tras reconexión. Histórico con búsqueda, artefactos, versiones, auditoría y acción restringida “Anular última conciliación” con vista previa del efecto. Mensajes, informes, validaciones y ayuda íntegramente en español.


## Modelo definitivo agregado en Paquete 4

`SettlementProcess` conserva estado y revisión de controles del proceso. `ClosingSnapshot` referencia el preliminar y configuración inmutables y congela evidencia comercial/contable y perfiles. `RelationPosition` identifica cabecera y generación monotónica. `OperatingBalanceChange`, `SettlementAuthorization` y `SettlementReversal` trazan ajustes, decisión por revisión y restitución. `ExportBatch` separa cierre de generación recuperable; `ExportArtifact` conserva metadatos y hashes de archivos privados completos.

Las relaciones y FK incluyen tenant/relación y, donde corresponde, borrador/revisión. Un lock de fila de relación dentro de PostgreSQL serializa avance, anulación y persistencia preliminar. Snapshot, posición y auditoría se confirman juntos. Solo se arrastran referencias de los pendientes vigentes, sin volver a insertar movimientos. Triggers protegen historia, auditoría, autorización y transiciones; el usuario de aplicación carece de DDL. El detalle histórico consulta filas paginadas; exportación y motor cargan el universo de un snapshot por lotes.

El modelo anterior de Fase 0 conserva propuestas para trazabilidad; la implementación y limitaciones efectivas se describen en [PAQUETE_4.md](PAQUETE_4.md). No se aplica el mecanismo destructivo de desconciliación de iMatch a los cierres de CARTERA.
