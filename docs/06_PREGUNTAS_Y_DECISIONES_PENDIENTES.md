# Preguntas y decisiones pendientes

Fecha: 2 de diciembre de 2026. Estado inicial de todas las decisiones: **pendiente de aprobación**. Las recomendaciones no son decisiones ejecutadas. Referencias R/C/T remiten a reglas, invariantes y pruebas de los documentos 02 y 05.

## Decisiones contables antes de fijar el motor y los contratos

| ID | Pregunta que requiere respuesta | Recomendación para revisión | Momento / impacto |
| --- | --- | --- | --- |
| D01 | ¿Se deben rechazar diferencias de saldo final también cuando el saldo informado es cero o negativo? ¿La cantidad informada cero obliga a cero detalles? ¿Qué rol/cabecera puede no informar controles? | Validar todo control informado, cualquiera sea el signo, y representar ausencia como NULL. Bloquear cierre con diferencias no justificadas. No conservar la condición positiva como regla tácita | Antes de validación/aceptación de importación; cambia R04–R06 y T12–T13 |
| D02 | ¿Qué fecha gobierna el orden de prioridad? ¿Se mantiene el cruce entre fechas distintas sin ventana de días? | Conservar ausencia de igualdad de fechas en la clave; usar fecha contable real para prioridad solo tras aprobación. No agregar ventana temporal por inferencia | Antes de motor; la corrección de máscara puede cambiar parejas y pendientes por fecha |
| D03 | En referencias/importes repetidos, ¿se consume primero el más antiguo? ¿Cómo se desempatan pendientes frente a actuales de igual fecha? ¿Un manual ambiguo se rechaza o se selecciona explícitamente? | Orden total propuesto: fecha inicial, arrastre antes de actual en empate, orden original de archivo/fila, ID durable. En UI manual elegir ID explícito; importación manual ambigua se rechaza. No deduplicar operaciones legítimas | Antes de motor; afecta R19–R20 y T04/T11. La prioridad de arrastre es propuesta, no comportamiento histórico demostrado |
| D04 | ¿Moneda única por relación y qué escala/precisión? ¿Importes negativos/cero son válidos? ¿Qué cultura/encoding/cabeceras se aceptan y qué significan los campos no interpretados de cabecera? | Moneda única por relación, decimal exacto y perfil explícito. Propuesta de almacenamiento numeric(20,4) ajustable antes de migración. Sin redondeo automático ni eliminación genérica de puntos/comas; validar límites. Documentar `100` vs `100.00` como diferencia respecto a comparación textual | Antes de esquema/importación; requisito decimal ya solicitado, equivalencia de representación pendiente |
| D05 | ¿Los manuales deben balancear por grupo, por clasificación o solo por archivo? ¿Se confirma rechazo atómico si falta una fila? ¿Se prohíbe seleccionar cancelados y ya conciliados? ¿La descripción identifica o solo informa? | Grupos explícitos balanceados, todos sus miembros disponibles y únicos; rechazo completo del grupo/archivo importado si existe error; descripción como dato visible con selección por ID. PRE/POST con conteos separados. Para compatibilidad de archivo completo, proponer un grupo por archivo si no se acuerda otra agrupación | Antes de manuales; corrige interferencia, estados ambiguos y parciales, pero puede alterar resultados históricos |
| D06 | ¿Se aprueba conservar correspondencia exacta referencia/importe/tipos opuestos más tabla de correspondencias y cancelación solo de entidad? ¿Cómo se recibe y aprueba el catálogo inicial sin datos reales en Git? ¿Qué consumidores externos dependen de los nombres/cabeceras actuales? | Motor específico; catálogos configurables y vacíos de negocio por defecto, posición inicial cargada una vez y autorizada. Exportaciones/entradas con vocabulario genérico y contratos versionados. Equipo interno aporta definición estructural y valida catálogos/consumidores, sin subir información operativa | Antes de reglas/exportación y homologación; ver cambios de contrato en documento 01 |
| D07 | ¿Qué define un período: jornada, rango, días hábiles? ¿Se permiten huecos o cierres sin movimientos? ¿Debe saldo inicial coincidir con cierre previo? ¿Se confirma que solo la última conciliación puede anularse y reprocesarse? | Fechas de inicio/fin explícitas, cadena por relación sin solapamientos, continuidad y huecos controlados por política. Solo última confirmada anulable, con motivo y restitución de snapshot; revisar saldo de apertura como control independiente del arrastre | Antes de confirmar/revertir; aprobación de reglas de continuidad no demostradas por el original |

## Decisiones de arquitectura y operación

| ID | Pregunta relevante | Recomendación / dependencia |
| --- | --- | --- |
| D08 | ¿Instalación separada por cliente o alojamiento compartido? ¿Una relación por instalación o varias? ¿Quién puede configurar, operar, confirmar y anular? ¿Se exige segundo aprobador y MFA? | Una organización por instalación, varias relaciones soportadas por ID, monolito independiente. Permisos separados y soporte de MFA reutilizado. Si se exige doble aprobación, incorporarla antes del cierre, no añadirla después de homologar. Alojar varias organizaciones exige diseño y pruebas de aislamiento explícitos |
| D09 | ¿Volúmenes máximos por archivo/período/pendientes, usuarios simultáneos, tiempo de cierre aceptable y retención de archivos/auditoría? ¿RPO/RTO y responsable de copias? | Medir con datos sintéticos crecientes sin frenar desarrollo. No tomar 250/500 MiB de iMatch como requerimiento contractual. Acordar umbrales y retención antes de homologación/producción; ajustar índices, límites y backups con evidencia |

## Incertidumbres de evidencia que requieren validación interna

- Las bibliotecas Shared del escritorio no están en la ruta referenciada: no se puede concluir la semántica completa del wrapper de transacciones, parámetros o serialización CSV. No es necesario recuperarlas para diseñar el motor nuevo; sí ayuda una especificación sintética del contrato de salida.
- No se ejecutó la máscara SQL anómala en la versión PostgreSQL original. Está comprobado el literal, no su resultado exacto en cada entorno.
- No se dispone del catálogo efectivo de correspondencias/cancelables ni se ha comparado con el ejecutable utilizado actualmente. Los archivos de fuente y el instructivo tienen huellas registradas para evitar atribuir reglas a otra versión.
- Codificación/BOM/escape de CSV y significado de campos de cabecera no usados no se pueden deducir con certeza. Solicitar especificación o plantilla vacía/sintética al equipo interno, sin archivos operativos.
- La equivalencia contable con históricos y las pruebas con datos reales pertenecen al equipo interno en Fase 2. La ausencia de esos datos no bloquea infraestructura, diseño ni pruebas sintéticas.

## Registro de aprobación y control del alcance

Para cada D01–D09 registrar respuesta, responsable, fecha, efecto sobre reglas/pruebas, versión de configuración/motor y si modifica un resultado histórico. Hasta entonces mantener estado pendiente; el silencio no aprueba una corrección.

La Fase 0 propone y documenta; no ejecuta correcciones contables. La autorización para comenzar Fase 1 debe ser explícita y separada de la mera recepción de documentos. Se puede aprobar infraestructura y diferir una regla, dejando su función bloqueada hasta decidir; no inventar una respuesta para completar un flujo contable.

No se solicita autorización de push: el trabajo actual termina con commit local. Cualquier publicación remota requiere una instrucción posterior.
