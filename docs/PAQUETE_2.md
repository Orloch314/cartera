# Paquete 2 — Configuración e importación

Completado el 3 de diciembre de 2026. Paquete 1 aprobado por el usuario. Sin motor de conciliación, cancelaciones efectivas, cruces manuales operativos ni cierres definitivos.

## Resultado funcional

- Entidades y procesadoras activas/inactivas; relaciones independientes por moneda. Sin eliminación física de información operativa.
- Un único agregado de configuración tipado, persistido en JSONB por versión: operación, correspondencias exactas N:M, cancelables por lado, normalización y perfiles. Publicación con usuario/fecha, copia a borrador, revisión optimista y protección de publicaciones en EF y PostgreSQL.
- Administración, filtros, importación y descarga CSV de catálogos. Se aceptan los contratos originales de dos columnas para correspondencias y una para cancelables; el estado es una columna opcional adicional.
- Seis perfiles de entrada, incluidos PRE/POST como configuración; seis plantillas de salida con editor de columnas, constantes, nombres, formatos, orden y vista previa sintética. Se conservaron las estructuras verificadas de 6/9/10/8/11/17 columnas. Los encabezados y nombres externos son parámetros.
- Carga con progreso y límite de 32 MiB; identificador GUID, actor, estado, SHA-256 de bytes recibidos y original privado por tenant/relación. Descarga autorizada y vista paginada de originales/normalizados.
- Movimientos y pendientes iniciales de ambos lados: IDs durables, fila lógica CSV de origen, naturaleza conservada, fechas, textos originales/normalizados e importes `decimal` / `numeric(28,8)`. Precisión configurable 0–8, predeterminada 4; exceso de precisión significativo rechazado, sin redondeo. Referencias textuales y duplicados legítimos conservados.
- Reimportaciones detectadas por tenant/relación/tipo/hash, con índices únicos y aceptación serializada por relación. Una posición inicial aceptada por lado; sin reemplazo ni arrastre automático.
- Períodos abiertos con fecha operativa y rango independiente de las fechas de los movimientos. Controles de cantidad, fechas, campos, débitos/créditos, apertura/cierre informados anulables, cierre calculado y diferencia visible. Ausencia de saldo no equivale a cero.
- Validación completa antes de insertar movimientos; `Npgsql COPY FROM STDIN` y transacción conjunta con estado final y auditoría. Un archivo estructuralmente inválido conserva evidencia y errores, sin movimientos parciales. Una diferencia contable es advertencia.
- Modelos preparados para propuestas de ajuste y snapshots inmutables; no existen operaciones de confirmación en este paquete.

## Reutilización y ambiente

Se conservan Identity, sesiones, autorización fresca por operación, filtros que fallan cerrados, defensa de escrituras, auditoría, almacenamiento privado, configuración externa, logo y Blazor del Paquete 1. Se revisaron en solo lectura los tickets, autorización y carga Tus de iMatch2 y su normalizador histórico. Su cola/finalización y normalización de códigos de cabecera no corresponden a estos movimientos; se adaptó el patrón de ámbito y almacenamiento, usando `InputFile` en flujo acotado, sin añadir Tus ni infraestructura. La transformación histórica de descripción se reproduce con `MovePrefix`, marcador y prefijo configurables, sin constante de cliente.

Se reutilizó exclusivamente `imatch-cartera-postgres` 18.4, `127.0.0.1:5436`, sus dos bases y roles existentes. No se recrearon recursos ni se modificaron políticas de Windows o referencias. Aplicación fuera de Docker; arquitectura compatible con Ubuntu nativo y configuración externa.

Migraciones SQL revisadas y aplicadas por el migrador a `imatch_cartera` e `imatch_cartera_tests`:

1. `20261203024528_ConfigurationAndMovementImports`: ocho tablas nuevas, claves compuestas de tenant/relación, índices, restricciones y ocho triggers que protegen la historia.
2. `20261203030157_PreserveUninformedAdjustmentBalance`: permite apertura informada ausente en propuestas futuras. Su reversión se detiene si hay valores nulos; no los convierte en cero.

Las migraciones anteriores y los datos permanecen. Modelo sin cambios pendientes. Base local final: 23 tablas, 59 índices, 23 PK y 34 FK. Rol de aplicación con DML, sin CREATE de esquema ni privilegios de clúster; el arranque normal usa exclusivamente ese rol y no ejecuta migraciones.

## Verificación efectiva

- Release: cero errores y cero advertencias.
- `tools/Test-Local.ps1`: **40 ejecutadas, 40 aprobadas, cero fallidas u omitidas** en PostgreSQL real: 28 casos del Paquete 2 y las doce regresiones de Paquete 1. Resultado local excluido de Git: `tests/iMatch.Cartera.Tests/TestResults/package2.trx`.
- Cobertura: dos tenants, múltiples relaciones/monedas, CSV y duplicados de configuración, publicación/copia/concurrencia, inmutabilidad mediante EF y SQL, ambos lados, valores positivos/negativos/cero, ocho decimales exactos, formatos explícitos, ceros iniciales, duplicados/reimportaciones concurrentes, fechas/cantidades inválidas, saldos ausentes/negativos/cero/diferencias, pendientes iniciales, exportación sintética, límites/encoding, permisos, archivos y prevención de persistencia parcial.
- Lote sintético de 10.000 movimientos mediante COPY: caso aprobado en aproximadamente 2,04 s, incluyendo preparación y consultas. No constituye una prueba de capacidad productiva.
- `tools/Test-WebPackage2.ps1` / `tests/web/package2.cjs`: **17 comprobaciones aprobadas en Chrome**, HTTPS confiable, datos sintéticos: dos tenants, entidades/relaciones, CSV/filtros, catálogos, perfiles, preview, publicación/copia, cuatro importaciones, controles, duplicados, archivo inválido, aislamiento, auditoría y vista móvil. Sin errores JavaScript ni envíos de correo. Capturas y resumen en `tmp/package2-web`, excluidos de Git.

Defectos corregidos durante la verificación: nombres accesibles incompletos de selectores, nulabilidad del saldo informado en el modelo preparatorio de ajustes, límites CSV en la última fila sin salto de línea y posible redondeo de sumas intermedias grandes de `decimal`. Los controles acumulan exactamente en punto fijo interno y convierten a `decimal` solo tras validar el rango final; las pruebas cubren compensación de importes grandes, saldos exactos a ocho decimales y rechazo atómico de totales fuera de rango. Se corrigieron también esperas del script web y tipos de parámetros de pruebas de saldo antes de contabilizarlas como aprobadas.

## Revisión y límites

Aplicación: **https://localhost:7246**. El Admin Tenant entra por «Entidades y relaciones» y el operador por «Importación y pendientes». Cuentas sintéticas de la última aceptación guardadas externamente: ejecutar `tools/Show-DevelopmentAccess.ps1 -Role Tenant` o `-Role Operator`; sin parámetro muestra el host. Contraseñas fuera de Git.

Carga sin reanudación Tus: hasta 32 MiB, 250.000 registros CSV incluyendo cabecera, 64 columnas y 4.000 caracteres por campo; se muestran hasta 100 errores, 100 archivos recientes y 100 movimientos por página. No se eliminan originales automáticamente. Una interrupción del proceso puede dejar una recepción incompleta visible, nunca aceptada automáticamente; la política de retención y capacidad productiva continúa pendiente. Las codificaciones disponibles son UTF-8, UTF-16 LE y Latin1; no se infieren cultura ni separadores.

Los detalles no verificables de la biblioteca Shared original (BOM, escape y codificación) requieren homologación interna con especificaciones sintéticas. Los informes semiestructurados, exportaciones confirmadas, arrastre, autorizaciones efectivas y cierre pertenecen a paquetes posteriores. VPS fuera de alcance. Commit local, sin push; detenerse para revisión antes del Paquete 3.
