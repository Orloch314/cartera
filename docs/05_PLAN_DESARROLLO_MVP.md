# Plan de desarrollo aprobado

Actualización del 2 de diciembre de 2026. Fase 0 aprobada; Fase 1 autorizada exclusivamente hasta completar el Paquete 1 para revisión. No efectuar push. Referencias de reglas originales en 01–02 y decisiones aprobadas en 06.

## Fase 0 — Ingeniería inversa y planificación

Completada en commit `92f8068`. La evidencia estática y los hashes permanecen como trazabilidad histórica; no constituyen equivalencia comprobada con datos reales. No se abre otra fase de análisis general.

## Fase 1 — Cuatro paquetes operativos

| Paquete | Alcance aprobado | Puerta de salida |
| --- | --- | --- |
| 1. Infraestructura y multitenancy | Solución .NET 10/Blazor servidor; PostgreSQL exclusivo local; migraciones iniciales; tenants, autenticación, usuarios/roles/permisos, SMTP, sesiones, cambio/recuperación de claves, layout, navegación, logo y pruebas de aislamiento | Compilación, base migrada, pruebas pertinentes ejecutadas, estado actualizado y commit local. Revisión antes de Paquete 2 |
| 2. Configuración e importación | Entidades/relaciones; correspondencias y cancelables por lado; configuración versionada; carga; perfiles y normalización; validaciones/saldos; perfiles de exportación | Importación sintética trazable y aislada, sin redondeos ni duplicaciones accidentales |
| 3. Motor de conciliación | Motor específico exacto 1:1; cancelaciones configurables; PRE/POST web y archivo; 1:N/N:M manual; preliminares, controles y pruebas | Invariantes verificadas con fixtures sintéticos y reglas aprobadas |
| 4. Cierre e integración | Confirmación directa/doble; snapshots; histórico/pendientes; ajustes de saldo; última anulación/reproceso; exportaciones, auditoría, integración y concurrencia | Recorrido completo y cierres atómicos reproducibles, sin cambios históricos silenciosos |

Orden contable aprobado: importar/validar → recuperar pendientes → PRE → automática → cancelaciones habilitadas → POST → controles → confirmación/autorización → snapshot → persistir pendientes → exportar. No se implementan paquetes 2–4 durante esta sesión.

Estimación orientativa previa de Fase 1: 9–14 semanas-persona; revisar con evidencia de cada paquete. Multitenancy compartido obligatorio, doble autorización y editor configurable de exportaciones amplían la propuesta inicial y pueden incrementar ese esfuerzo. No es un compromiso de calendario.

## Pruebas

Paquete 1 usa xUnit y PostgreSQL real en una base exclusiva de pruebas sintéticas. Cubrir lectura/escritura entre tenants, contexto sin ámbito, cambios de rol, escalamiento al host, usuarios de otro tenant, archivos/rutas, SMTP protegido, cookies/CSRF, sesiones y revocación, claves/tokens, bloqueo por intentos y rollback administrativo. El código de pruebas no es evidencia de ejecución; comandos y resultados reales se registran en `PAQUETE_1.md`.

Mantener para paquetes 2–4 los 26 escenarios sintéticos previstos en el plan de Fase 0, ajustados a las decisiones aprobadas: 1:1 permitido/prohibido, referencia/importe repetidos, fechas distintas, cancelación habilitada/deshabilitada por lado, prioridad cronológica/desempate, PRE+POST, grupos desbalanceados/ambiguos/reutilizados, importe cero/negativo y representaciones equivalentes, precisión y desbordamiento, saldos positivos/cero/negativos/ausentes, arrastre en varios períodos, archivo repetido, reproceso, partición exacta, rollback/caída de exportación, concurrencia, versiones, permisos y contratos de salida. Agregar doble autorización con usuarios distintos e invalidación al cambiar preliminar, ajustes de saldo con snapshots inmutables, y balance manual configurable por clasificación.

No copiar datos ni capturas bancarias a fixtures. Identificadores y direcciones sintéticos; base de pruebas distinta de la aplicación. No sustituir restricciones/locks PostgreSQL por EF InMemory. Registrar comandos, versiones, cantidades y fallos efectivamente observados; no declarar homologación por pruebas unitarias.

## Fase 2 — Validación y producción

Equipo iMatch compara internamente datos reales/resultados históricos, sin incorporarlos al repositorio. Clasificar diferencias y registrar decisiones; reproducir incidencias con datos sintéticos cuando sea posible. Comprobar contrato de salida, codificación/escape, orden, saldos, pendientes, manuales y cancelaciones. Validar seguridad, rendimiento con volúmenes acordados, restauración y operación.

Despliegue futuro: Ubuntu Server 24.04 LTS, PostgreSQL 18 nativo, Kestrel en loopback, Nginx HTTPS y systemd. Sin Docker. Misma aplicación con configuración externa. Instalar/configurar el VPS no pertenece a Paquete 1.

Estimación orientativa previa: 3–5 semanas-persona, más disponibilidad de validación interna. La compatibilidad definitiva exige evidencia interna de aceptación y diferencias explicadas; no se inventan resultados.


Estado al 3 de diciembre de 2026: los cuatro paquetes del MVP están implementados y verificados. Resultados efectivos en [PAQUETE_4.md](PAQUETE_4.md). Se detiene la implementación para revisión del equipo; esta sesión no inicia Fase 2 ni configura el VPS.
