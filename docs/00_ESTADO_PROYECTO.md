# iMatch CARTERA — Estado del proyecto

Fecha de corte: 3 de diciembre de 2026. Fase 0 y paquetes 1–2 aprobados. **Paquete 3 de Fase 1 completado y verificado**, detenido para revisión funcional antes del Paquete 4. Documentación interna; 01–02 conservan trazabilidad privada del sistema original.

## Resultado del Paquete 3

Motor puro y determinista: PRE → automática exacta 1:1 → cancelaciones por lado/catalogo → POST → pendientes y controles. UI manual de ambos lados con selección persistente entre filtros/páginas, ceros, cardinalidades N:M, importación atómica y resolución explícita de ambigüedades. Revisiones preliminares persistidas e inmutables; concurrencia detectada, conflictos POST conservados, auditoría, saldos visibles y conservación de todos los IDs/importes.

**86/86 pruebas aprobadas**, incluidas las 40 regresiones anteriores; **16 comprobaciones Chrome aprobadas**, incluida reapertura tras reiniciar el proceso conservando huella y seis grupos. Release sin errores/advertencias; migración aditiva `PreliminaryReconciliation` aplicada en ambas bases, sin cambios pendientes de modelo. Usuario de aplicación sin DDL; recursos existentes conservados.

Motor medido con 10.000/100.000/500.000 movimientos: aproximadamente 0,20/1,48/4,35 s en la última suite. Prueba completa de 10.000 en PostgreSQL: 2,22 s antes del commit final. Condiciones y desglose en [PAQUETE_3.md](PAQUETE_3.md); no son garantías productivas. Se corrigió una consulta paginada no traducible por EF, preservación de procedencia y posibles respuestas de búsqueda obsoletas.

Disponible en **https://localhost:7246**, menú «Conciliación preliminar». Acceso sintético: `tools/Show-DevelopmentAccess.ps1 -Role Operator` o `-Role Tenant`, sin claves en Git. Sin confirmaciones, exportaciones bancarias definitivas ni Paquete 4. Commit local solicitado; sin push.

## Resultado del Paquete 2

Configuración por tenant/relación/moneda, correspondencias y cancelables CSV, versiones publicadas inmutables, perfiles de entrada/salida y preview, períodos abiertos, importación de movimientos y pendientes iniciales de ambos lados, normalización parametrizada, originales privados con SHA-256 y controles contables. Sin motor, cruces manuales operativos ni cierres.

Release correcto (cero errores/advertencias), **40/40 pruebas aprobadas** sobre PostgreSQL real (28 casos nuevos y doce regresiones de Paquete 1), **17 comprobaciones web aprobadas en Chrome**. Importación sintética de 10.000 movimientos mediante COPY verificada; archivos inválidos sin persistencia parcial. Aislamiento, inmutabilidad, exactitud en sumas intermedias grandes y permisos comprobados. Índice Git revisado antes del commit local; sin push.

Dos migraciones aditivas aplicadas por el migrador a las bases existentes: `ConfigurationAndMovementImports` y `PreserveUninformedAdjustmentBalance`. Datos y recursos Docker conservados; aplicación con rol sin DDL. No hay cambios pendientes del modelo. Se mantiene la compatibilidad con producción nativa sin Docker.

Registro del cierre anterior, aprobado para iniciar Paquete 3. Resultados, reutilización, migraciones y límites del Paquete 2 en [PAQUETE_2.md](PAQUETE_2.md); commit `ec2231e686548de5f6b2da032c0668f715bdc8af`. Credenciales externas en User Secrets.

## Resultado del Paquete 1

Infraestructura multitenant, autenticación Identity, usuarios/roles/permisos, administración de tenants, configuración/SMTP por tenant, sesiones/revocación, cambio/recuperación de contraseña, layout/navegación y logo. Se conservaron los componentes ya implementados y reutilizados; solo se agregaron migraciones y se corrigieron defectos observados durante las verificaciones.

- **Compilación Release:** correcta, cero errores y cero advertencias.
- **Migraciones:** `InitialIdentityAndTenancy` y `AlignIdentitySchemaVersion3`, revisadas y aplicadas con el migrador a las bases existentes. Sin cambios pendientes de modelo.
- **PostgreSQL:** contenedor existente `imatch-cartera-postgres`, versión 18.4, `127.0.0.1:5436`; bases `imatch_cartera` / `imatch_cartera_tests`. No se recrearon contenedores, bases, roles ni volúmenes. Esquema comprobado: 15 tablas, 26 índices, 15 PK y 12 FK. Usuario de aplicación sin DDL ni privilegios de clúster.
- **Pruebas:** 12 ejecutadas y aprobadas, cero fallidas/omitidas; once originales y una regresión del modelo Identity. PostgreSQL real y HTTP, con datos sintéticos.
- **Web:** login, logo, host, creación de tenants, usuarios por tenant, SMTP aislado, permisos, cambio de clave y auditoría comprobados en Chrome. Recuperación completa mediante un correo capturado solo por SMTP localhost, sin destinatarios reales.
- **Arranque normal:** https://localhost:7246, rol de aplicación y sin conexión migradora. Servidor iniciado para revisión.

Defectos corregidos: divergencia del modelo Identity de diseño/ejecución, pérdida de valores antes de conectar Blazor, recorte de cuenta en cabecera y mensaje transitorio en inglés. Informe y resultados detallados en [PAQUETE_1.md](PAQUETE_1.md).

El usuario confirmó Smart App Control desactivado y el registro posterior devolvió 0; el bloqueo previo dejó de impedir la verificación. El agente no modificó políticas de Windows. Se preparó el certificado HTTPS local con autorización. No quedan verificaciones de Paquete 1 bloqueadas.

Acceso de revisión: cuenta host sintética guardada en User Secrets; consultar localmente `./tools/Show-DevelopmentAccess.ps1`. Las contraseñas no se incorporan a Git ni a este documento. SMTP/dominio/certificados productivos y despliegue VPS no forman parte de este paquete.

Commit local de Paquete 1: `4bae075ed20d92de239b9513648cd7b034160f1e`, sin push. Este apartado registra su cierre anterior a la aprobación de Paquete 2. Decisiones aprobadas y pendientes de paquetes posteriores en 06; arranque/configuración en [README](../README.md).

## Registro histórico de cierre de Fase 0

El contenido siguiente describe la entrega original de Fase 0; sus solicitudes de aprobación y propuestas fueron sustituidas por la aprobación posterior registrada arriba y en 06.

## Resultado y límites

Se inspeccionaron el código de la aplicación de escritorio, su instructivo de Word (texto y 21 imágenes), los componentes relevantes de iMatch y su guía de despliegue. Se reconstruyeron formatos, orden de ejecución, condiciones de cruce, cancelaciones, cruces manuales, pendientes, exportaciones y controles. Cada regla verificada tiene localización en el documento 02.

No se ejecutaron las aplicaciones de referencia, compilaciones, migraciones ni pruebas que pudieran abrir conexiones. No hubo conexiones a bases bancarias ni cambios en los directorios de referencia. No se copiaron fuentes, configuraciones operativas, claves ni archivos bancarios al índice Git. Las imágenes del instructivo se inspeccionaron en un temporal excluido y se eliminaron.

El análisis verifica el código disponible, no la equivalencia con el ejecutable utilizado actualmente ni con resultados históricos. Faltan las bibliotecas fuente compartidas del escritorio y la validación interna con datos reales. No se ejecutaron pruebas funcionales: las pruebas sintéticas del documento 05 son un plan para las fases siguientes.

## Recomendaciones para aprobación

- Monolito ASP.NET Core con Blazor Interactive Server, PostgreSQL y motor específico de conciliación, independiente de iMatch en ejecución.
- Reutilizar selectivamente Identity, presentación, SMTP, carga TUS, hashing, patrones de acceso y utilidades de informes; adaptar sus dependencias, permisos y persistencia.
- .NET/ASP.NET Core/EF Core 10 y proveedor Npgsql 10; PostgreSQL 18. Versiones menores soportadas y probadas al iniciar la Fase 1. Fundamentación y fuentes oficiales en el documento 04.
- Docker únicamente para PostgreSQL local. Producción en Ubuntu Server 24.04 LTS, Nginx y systemd, sin Docker.
- Conservar el orden PRE → automática → cancelaciones autorizadas de la entidad → POST. No ampliar las reglas por similitud, truncamiento o tolerancia sin decisión funcional.
- Resolver las decisiones contables D01–D07 del documento 06 antes de fijar el comportamiento de aceptación. Ninguna corrección contable queda aprobada por la generación de estos documentos.

## Entregables

| Documento | Uso inmediato |
| --- | --- |
| [01_INGENIERIA_INVERSA_CARTERA.md](01_INGENIERIA_INVERSA_CARTERA.md) | Arquitectura, instructivo, contratos de archivos, dependencias y anomalías |
| [02_REGLAS_FUNCIONALES_Y_CONTABLES.md](02_REGLAS_FUNCIONALES_Y_CONTABLES.md) | Catálogo trazable de reglas verificadas y cambios propuestos |
| [03_MATRIZ_REUTILIZACION_IMATCH.md](03_MATRIZ_REUTILIZACION_IMATCH.md) | Componentes, ubicaciones, esfuerzo y condiciones de reutilización |
| [04_ARQUITECTURA_Y_MODELO_DATOS.md](04_ARQUITECTURA_Y_MODELO_DATOS.md) | Diseño del producto, estados, integridad, seguridad y despliegue |
| [05_PLAN_DESARROLLO_MVP.md](05_PLAN_DESARROLLO_MVP.md) | Tres fases, paquetes de trabajo, aceptación y pruebas sintéticas |
| [06_PREGUNTAS_Y_DECISIONES_PENDIENTES.md](06_PREGUNTAS_Y_DECISIONES_PENDIENTES.md) | Decisiones que requieren respuesta y recomendación explícita |

## Repositorio

La inspección inicial encontró únicamente `logo/`, con el logotipo oficial; no existían `.git`, documentos ni cambios previos de código. No se sustituyó ningún archivo previo. `git ls-remote https://github.com/Orloch314/cartera` finalizó correctamente sin referencias anunciadas. Se inicializó la rama local `main` y se configuró ese URL como `origin`; no se descargó código ni se hizo push.

El commit de Fase 0 incluye exclusivamente los siete documentos y `.gitignore`. El logotipo preexistente permanece fuera de este commit para mantener el alcance documental; su incorporación al producto corresponde a Fase 1. El archivo se encuentra en `C:\imatchcartera\logo\Logotipo iMatch CARTERA en azul turquesa.png`.

Mensaje del commit: `docs: completar fase 0 de analisis y planificacion de iMatch Cartera`.

El identificador se obtiene con `git log -1 --format=%H` y se comunica en la entrega; no se incluye aquí para evitar una referencia circular al propio commit. No hay configuración sensible de ejecución ni implementación del MVP.

`.gitignore` excluye secretos, configuraciones locales, material criptográfico, datos operativos, formatos bancarios, temporales, compilaciones y copias de los proyectos de referencia. Es una barrera preventiva: antes de cada commit se debe revisar el contenido del índice. Las futuras excepciones para fixtures deberán limitarse a datos sintéticos identificados.

## Verificación documental realizada

Se comprobaron los siete documentos, 35 reglas trazables, 26 casos de prueba planificados y nueve decisiones. Pasaron la comprobación de enlaces locales, estructura de tablas, límites de referencias a líneas del fuente, ausencia de nombres históricos fuera de los documentos privados 01–02 y ausencia de los literales sensibles seleccionados del original. Las tres huellas de evidencia registradas en 01 se volvieron a calcular sin diferencias. También se comprobó que las rutas representativas de secretos, datos y temporales quedan excluidas por `.gitignore`, y que la documentación permanece incluible.

Estos controles verifican los entregables y su alcance. No son pruebas funcionales, contables, de rendimiento ni de equivalencia del producto, y no sustituyen la revisión interna ni una auditoría exhaustiva de secretos.

## Puerta de salida

Complejidad estimada media-alta: el algoritmo 1:1 es acotado; el esfuerzo principal está en contratos de archivos, estados contables, reversión, concurrencia y permisos. Estimación orientativa: 9–14 semanas-persona para Fase 1 y 3–5 para Fase 2, condicionadas a decisiones y disponibilidad del equipo interno. No es un compromiso de calendario ni una medición de rendimiento.

Se detiene el trabajo al finalizar esta fase. La aprobación debe autorizar expresamente el inicio de Fase 1 e indicar qué decisiones contables quedan aceptadas o diferidas.
