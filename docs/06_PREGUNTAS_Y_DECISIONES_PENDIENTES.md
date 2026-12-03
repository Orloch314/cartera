# Decisiones aprobadas y pendientes puntuales

Actualización: 3 de diciembre de 2026. El usuario aprobó Fase 0 y paquetes 1–2, y autorizó Paquete 3, ya completado y verificado. Estas aprobaciones sustituyen el estado pendiente original; no se vuelve a solicitar una decisión ya tomada.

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

Configuración/importación del Paquete 2 y motor/operación preliminar del Paquete 3 implementados y verificados. Las operaciones definitivas del Paquete 4 continúan pendientes, sin autorización para iniciarlas en esta sesión.

## PostgreSQL local: instrucción posterior vigente

El usuario reemplazó la reutilización de la instancia existente por una instancia exclusiva de CARTERA. Se creó `imatch-cartera-postgres`, PostgreSQL 18.4, publicado solo en `127.0.0.1:5436`, con volumen `imatch_cartera_postgres_data`. Bases `imatch_cartera` y `imatch_cartera_tests`; roles de migración y aplicación exclusivos. Ningún otro contenedor, volumen o base se modifica. Credenciales externas en .env ignorado y User Secrets. No actualizar versiones ni borrar volúmenes automáticamente.

## Pendientes de implementación/validación, sin reabrir decisiones aprobadas

- Codificación, BOM, escape y detalles no verificables de la biblioteca Shared original: especificación vacía/sintética o validación interna del equipo antes de homologar exportación. No copiar denominaciones comerciales como constantes.
- Paquete 2 resolvió escala monetaria: `numeric(28,8)`, hasta 20 enteros y 0–8 decimales configurables, predeterminado 4; rechazo de exceso significativo sin redondeo. Fechas, codificación y separadores son explícitos por perfil. Carga acotada a 32 MiB; capacidad y retención productivas siguen pendientes.
- Volumen máximo, tiempo de cierre aceptable, retención y RPO/RTO: acordar antes de pruebas de capacidad y producción; no bloquean la base de Paquete 1.
- Datos bancarios reales y comparación histórica: responsabilidad interna de iMatch en Fase 2. No bloquean pruebas sintéticas.
- Estado de los controles de ejecución de Windows: consultar `PAQUETE_1.md`. Un bloqueo del sistema impide validar ejecución y no debe presentarse como pruebas aprobadas.

Al terminar Paquete 3, revisión del usuario antes de Paquete 4. No efectuar push sin autorización.
