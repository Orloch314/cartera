# Decisiones aprobadas y pendientes puntuales

Actualización: 3 de diciembre de 2026. El usuario aprobó Fase 0 y paquetes 1–3, y autorizó Paquete 4 como cierre del MVP. Estas aprobaciones sustituyen el estado pendiente original; no se vuelve a solicitar una decisión ya tomada.

## Registro de decisiones funcionales

| ID | Decisión aprobada / consecuencia |
| --- | --- |
| D01 Saldos | Validar informados positivos, negativos y cero. Distinguir apertura informada/operativa, cierre previo/calculado/informado; advertencias visibles. Ajustes autorizados con motivo y trazabilidad completa, sin mutar movimientos o históricos ni crear asientos. Diferencias tratadas explícitamente antes de confirmar |
| D02 Fechas | Automática sin igualdad de fechas ni ventana máxima; conservar prioridad cronológica corrigiendo la conversión técnica |
| D03 Duplicados | No eliminar filas. Desempate técnico estable documentado: fecha inicial, hash ordinal del archivo, fila original e ID durable. Diferenciar reingreso del mismo archivo de operaciones repetidas legítimas |
| D04 Importes | decimal/numeric exactos, original conservado, admitir negativos y cero sin cambiar naturaleza, sin redondeos silenciosos. La escala máxima se hará explícita en perfil y esquema al implementar importación; numeric(20,4) sigue siendo una propuesta técnica, no una autorización para redondear |
| D05 Manuales | PRE/POST web obligatorios por IDs, búsqueda/filtro, 1:1/1:N/N:1/N:M, clasificaciones/observaciones, ceros seleccionables, archivo compatible. Balance total por defecto o por clasificación configurable; atomicidad y sin reutilizar resueltos |
| D06 Reglas y exportación | Motor específico exacto 1:1, correspondencia autorizada y disponibles. Cancelación por lado/catalogo/version, entidad habilitada y procesadora deshabilitada por defecto. Exportación prioriza formato original, denominaciones mediante parámetros, editor simple y versiones para regeneración histórica |
| D07 Períodos | Conciliación operativamente diaria con fecha de conciliación y rango; admitir varios días tras feriados sin cierres vacíos. No superponer confirmados; pendientes del último snapshot vigente. Anulación controlada de la última y reproceso en Paquete 4 |
| D08 Tenants y permisos | Multitenancy obligatorio; varias relaciones por tenant, configuraciones/datos/archivos/permisos aislados. Directa por defecto o doble autorización por usuarios distintos, invalidada si cambia preliminar. Reutilizar seguridad iMatch con adaptación de ámbito |
| D09 Operación | .NET 10, Blazor Interactive Server, monolito y PostgreSQL 18. Docker solo PostgreSQL local. Producción sin Docker: Ubuntu 24.04, PostgreSQL nativo, Kestrel, Nginx y systemd. VPS fuera de Paquete 1 |

Paquete 4 implementa operaciones definitivas, snapshots, arrastre, autorización, anulación, reproceso y exportación. El equipo debe revisar el MVP antes de utilizar datos reales o iniciar producción.

## PostgreSQL local: instrucción posterior vigente

El usuario reemplazó la reutilización de la instancia existente por una instancia exclusiva de CARTERA. Se creó `imatch-cartera-postgres`, PostgreSQL 18.4, publicado solo en `127.0.0.1:5436`, con volumen `imatch_cartera_postgres_data`. Bases `imatch_cartera` y `imatch_cartera_tests`; roles de migración y aplicación exclusivos. Ningún otro contenedor, volumen o base se modifica. Credenciales externas en .env ignorado y User Secrets. No actualizar versiones ni borrar volúmenes automáticamente.

## Pendientes de implementación/validación, sin reabrir decisiones aprobadas

- Codificación, BOM, escape y detalles no verificables de la biblioteca Shared original: especificación vacía/sintética o validación interna del equipo antes de homologar exportación. No copiar denominaciones comerciales como constantes.
- Paquete 2 resolvió escala monetaria: `numeric(28,8)`, hasta 20 enteros y 0–8 decimales configurables, predeterminado 4; rechazo de exceso significativo sin redondeo. Fechas, codificación y separadores son explícitos por perfil. Carga con valor predeterminado de 32 MiB; `Imports:MaximumUploadBytes` admite de 1 KiB a 512 MiB. El parser sigue limitado a 250.000 registros, 64 columnas y 4.000 caracteres por campo. Capacidad y retención productivas siguen pendientes.
- Volumen máximo, tiempo de cierre aceptable, retención y RPO/RTO: acordar antes de pruebas de capacidad y producción; no bloquean la base de Paquete 1.
- Datos bancarios reales y comparación histórica: responsabilidad interna de iMatch en Fase 2. No bloquean pruebas sintéticas.
- Estado de los controles de ejecución de Windows: consultar `PAQUETE_1.md`. Un bloqueo del sistema impide validar ejecución y no debe presentarse como pruebas aprobadas.

Al terminar Paquete 4, detener implementación para revisión interna del MVP. Sin push ni despliegue VPS.


## Decisiones técnicas del cierre del MVP

- Snapshot lógico inmutable: referencia al preliminar, filas normalizadas, plan manual y configuración publicados, más nombres, moneda, saldos, ajustes y perfiles congelados. No duplicar todas las filas.
- Cabecera por tenant/relación con generación monotónica. Bloqueo de la fila de relación en PostgreSQL y transacción común para snapshot, autorización, auditoría y posición. Ningún bloqueo solo en memoria decide un cierre.
- La aprobación se liga a revisión, configuración, controles, huella y generación. El autor del preliminar, solicitante o responsable de ajustes/grupos no se autoaprueba. Una revisión nueva descarta los ajustes operativos de la revisión anterior; los eventos anteriores permanecen auditados.
- La anulación usa la política fijada al confirmar, requiere otro usuario si era doble y restaura solo la cabecera anterior. La generación continúa aumentando para detectar obsolescencia incluso al volver al mismo snapshot. Reproceso con revisión nueva y vínculo al snapshot anulado.
- Exportación posterior al commit con lote durable pendiente. Un fallo conserva el cierre, deja el lote fallido y permite otro intento. Artefactos listos y hashes son inmutables; una regeneración agrega un lote y conserva el anterior. Intentos en generación tienen una concesión de diez minutos; un intento interrumpido puede retomarse después de su vencimiento.
- CSV originales verificados de 6/9/10/8/11/17 columnas, nombres comerciales parametrizados, log y salida de incidencias manuales revisados contra el código original. En cierres válidos no hay filas manuales inexistentes: ese archivo de incidencias queda vacío. Las ambigüedades resueltas se trazan en el plan y manifiesto; no se fabrican incidencias bancarias.
- El log compatible conserva los contadores automáticos del original, que excluían manuales; no confundirlos con la partición completa. Los controles de conservación incluyen PRE/POST y se muestran en UI y manifiesto. Las sumas monetarias conciliadas del log sí incluyen manuales, como el original. Homologar estas particularidades con el equipo.
- TUS de iMatch requiere tickets, almacén, finalización, expiración y autorización/CSRF adaptados. Se difiere la incorporación para evitar cambiar la infraestructura verificada. Se mantiene InputFile con streaming acotado, validación y COPY; no se promete una carga reanudable ni memoria constante del parser/motor.
- Sin retención automática de revisiones, snapshots, archivos ni exportaciones. Un fallo de almacenamiento puede dejar archivos privados sin metadatos listos; no se descargan como artefactos definitivos. Definir limpieza segura, backups consistentes con claves y pruebas de restauración antes de producción.

- Compatibilidad con Paquete 3: `{}` y JSON `null` recuperan entradas desde la evidencia anterior; el array vacío `[]` conserva su significado de solo arrastre. Se fija un DEFAULT explícito mediante `ExplicitLegacyInputDefaults`, sin actualizar filas inmutables. Verificado con regresión y recálculo Chrome del preliminar sintético anterior.
