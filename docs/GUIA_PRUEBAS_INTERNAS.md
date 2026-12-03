# Guía de pruebas funcionales internas — MVP

Preparada el 3 de diciembre de 2026. Esta guía permite revisar el MVP; no constituye una homologación bancaria ni inicia el despliegue productivo. Conservar archivos reales, resultados y capturas fuera de Git. La aceptación automatizada utiliza únicamente datos sintéticos.

## Acceso local

Abrir [iMatch CARTERA](https://localhost:7246). Consultar las cuentas sintéticas con `tools/Show-DevelopmentAccess.ps1 -Role Tenant`, `-Role Operator` o `-Role Approver`. El comando muestra claves locales: no copiar su salida al repositorio ni a informes. El administrador general se consulta con `-Role Host` y administra tenants; no opera conciliaciones.

Las cuentas del último recorrido aprobado pertenecen al tenant «Cierre sintético P4». Hay cuatro snapshots: primero directo, segundo con autorización, tercero anulado y su reproceso confirmado. Los archivos de entrada y resultados sintéticos permanecen disponibles para revisión.

## Recorrido recomendado

1. Como Admin Tenant, revisar entidades, relación, moneda y versión publicada. La autorización directa es predeterminada. Para cambiar reglas, perfiles o autorización, copiar a un borrador y publicar otra versión. Un proceso abierto conserva su configuración hasta actualizarla expresamente en el preliminar.
2. Como operador, crear un período con fecha de conciliación y rango. Importar ambos lados; usar archivos iniciales solo para el primer cierre de la relación. Revisar controles de estructura, cantidad, débitos, créditos y saldos. Saldo no informado es distinto de cero. No reimportar un archivo ya aceptado para simular operaciones nuevas.
3. Abrir «Conciliación preliminar», seleccionar relación, período, versión y entradas. En el primer proceso se incorpora la posición inicial; en los siguientes se recuperan solo los pendientes del último snapshot vigente. Sus IDs, fecha y archivo/fila de origen se conservan.
4. Crear un grupo PRE mediante selección explícita. Revisar automática y cancelaciones. Crear un grupo POST con los remanentes, incluyendo ceros cuando corresponda. Probar filtros, paginación y consulta de grupos. La importación manual exige revisar candidatos y resolver ambigüedades antes de aplicar el archivo completo.
5. Abrir «Revisar saldos, autorizaciones y cierre». Comparar cierre anterior, apertura informada/operativa, débitos/créditos, cierre calculado/informado/operativo y diferencias. Abrir los detalles de archivos, grupos y ajustes. El autorizador puede consultar partidas y descargar originales, sin editar grupos.
6. Como Admin Tenant, registrar un ajuste de apertura o cierre del período actual con motivo. Comprobar valor anterior, nuevo, diferencia, actor y fecha. Verificar que el snapshot anterior conserva sus saldos y que no aparezcan movimientos compensatorios.
7. Como operador, registrar el tratamiento de todas las advertencias y preparar. Para confirmación directa, marcar la confirmación explícita y confirmar. Para doble autorización, remitir la solicitud y entrar en otra sesión con el autorizador. El solicitante y quienes ejecutaron el resultado o ajustaron sus saldos no pueden aprobarlo.
8. En la bandeja, revisar la solicitud y sus evidencias; aprobar con la confirmación de revisión o rechazar con motivo. Probar una modificación del preliminar o de sus controles mientras una solicitud está pendiente: debe invalidarse y requerir otra solicitud. Una configuración publicada posteriormente no cambia la política fijada silenciosamente.
9. En el snapshot, revisar saldos, archivos, huella, perfil y exportaciones. Descargar y comprobar nombres, columnas, orden, fechas, importes y codificación frente a una especificación interna aprobada. Regenerar con el perfil histórico: los bytes y SHA-256 deben coincidir. Una alternativa publicada se identifica por su nombre y versión, y no sustituye los originales.
10. Crear el período siguiente y comprobar que solo arrastre pendientes. Probar un rango de varios días después de un hueco: advertencia visible, sin cierres inventados. Los períodos superpuestos no pueden confirmarse. Un preliminar cuya cabecera cambió exige recálculo.
11. Anular únicamente el último cierre vigente, con motivo y confirmación de la advertencia sobre sistemas externos. Con doble autorización debe intervenir otra persona. Comprobar restitución del snapshot anterior y sus pendientes, conservación de artefactos y rechazo al anular un cierre con sucesores vigentes.
12. Reprocesar el cierre anulado: revisar una nueva revisión, ajustes y reglas, preparar y confirmar nuevamente. Verificar el vínculo «Reprocesa», IDs sin duplicación y conservación del snapshot anulado. Revisar histórico, filtros y auditoría desde cada rol y tenant.

## Resultados e incidencias

Registrar período, tenant/relación sintéticos o identificadores internos privados, versión, acción, resultado esperado/obtenido y hora. Reproducir defectos con datos sintéticos antes de incorporarlos a pruebas. Nunca adjuntar contraseñas, cookies, tokens, claves SMTP, extractos ni filas bancarias al repositorio.

No presentar el perfil original como homologado antes de comprobar los consumidores externos. La biblioteca Shared original no está disponible para verificar BOM, escape, codificación y formatos dependientes de cultura. El log compatible conserva los contadores originales basados en los CSV automáticos; los controles completos de manuales PRE/POST y conservación de IDs están en pantalla y en el manifiesto JSON.

La anulación interna no revierte archivos ya importados por sistemas bancarios externos. Un fallo de exportación conserva el cierre: utilizar «Generar / reintentar exportaciones», sin repetir la conciliación. Las cargas no son reanudables; el límite seguro predeterminado es 32 MiB, configurable y siempre acotado. Retención, capacidad, backups/restauración y operación productiva se validarán antes de producción. El VPS todavía no se configura.
