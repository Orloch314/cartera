# Matriz de reutilización de iMatch

Fecha: 2 de diciembre de 2026. Raíz de evidencia `I = C:\iMatch2`. Referencias a fuentes leídas localmente. Evaluación estática; no se compiló ni se ejecutaron pruebas o servicios del proyecto de referencia.

## Reutilización efectiva en Paquete 1

Se incorporaron con namespace y marca propios: `SpanishIdentityErrorDescriber`, `PasswordInput`, `password-visibility.js`, `SecurityHeadersMiddleware`, CSS visual y Bootstrap, `IdentityRedirectManager`, formularios de cambio/recuperación y componentes de verificación en dos pasos. Se adaptaron layout/navegación, configuración Identity/cookies, revalidación de 15 segundos y transporte SMTP. Procedencia y cambios en `PAQUETE_1.md`.

Se conserva el patrón de autorización por ámbito de iMatch, sin su catálogo de bancos ni esquemas legacy. CARTERA usa tenants GUID, columnas `TenantId`, filtros EF cerrados por defecto, guardas de escritura y contexto nuevo por operación. El ámbito procede del usuario y la sesión persistidos. El host administra tenants sin acceso operativo. Varias relaciones por tenant se incorporarán en los paquetes siguientes. No se copiaron seeders, secretos, configuraciones ni datos operativos.

**Directa**: lógica genérica conservable tras cambio de namespace y marca. **Menor**: adaptación localizada a organización y servicios nuevos. **Parcial**: conservar patrón o utilidades, sustituir modelo y flujo. **Descartar**: no trasladar al producto. Los tamaños son relativos y no equivalen a días comprometidos.

## Componentes evaluados

| Componente | Evidencia exacta bajo I | Reutilización / esfuerzo | Acción concreta y límite |
| --- | --- | --- | --- |
| Arquitectura | `iMatch.sln`; `src/iMatch.Web/Program.cs:27–28,120–157`; `src/iMatch.Worker/Program.cs:1–38` | Parcial / medio | Conservar monolito Blazor servidor y DI. Hay Domain/Application/Infrastructure/Web y Worker, pero numerosos servicios operativos residen en Web; no atribuir separación completa por nombre de proyecto |
| Framework y paquetes | `src/iMatch.Web/iMatch.Web.csproj:4–25` | Menor / bajo | .NET 10, Identity/EF 10.0.7, Npgsql EF 10.0.3, TUS 2.12.0, MailKit 4.17.0, ClosedXML 0.105.0 y PDFsharp 6.2.4 observados. Actualizar parches y comprobar compatibilidad/licencias al incorporarlos |
| Autenticación | `src/iMatch.Web/Program.cs:48–81`; `Components/Account/Pages/Login.razor:85–135` bajo Web | Menor / medio | Identity, cookies y bloqueo. Sustituir filtros específicos por autorización de organización/relación y alta administrada de usuarios |
| Usuarios/roles | `src/iMatch.Application/Security/AppSecurity.cs:3–23`; `src/iMatch.Web/Components/Pages/AdminUsers.razor`; `Data/ApplicationUser.cs` bajo Web | Parcial / medio | Reutilizar formularios y administración, definir permisos separados de importar, cruzar, confirmar, anular y auditar. Los cuatro roles existentes no bastan por sí solos |
| Permisos | `src/iMatch.Web/Program.cs:83–110`; `Services/TenantAccessService.cs` bajo Web | Parcial / medio | Evaluar permisos en servicios y endpoints además de botones. Las políticas actuales excluyen administradores de operación; decidir equivalentes explícitos |
| Sesiones | `src/iMatch.Web/Components/Account/IdentityRevalidatingAuthenticationStateProvider.cs:19–69`; `Program.cs:35–57,112–118` | Menor / medio | Conservar revalidación cada 15 s, usuario activo y security stamp. Adaptar organización; definir expiración, cierre, revocación y MFA antes de producción |
| Cambio de contraseña | `src/iMatch.Web/Components/Account/Pages/Manage/ChangePassword.razor:78`; `PasswordInput.razor` bajo Components | Menor / bajo | Mantener validación Identity y renovación de sesión; comprobar textos españoles y políticas aprobadas |
| Recuperación | `src/iMatch.Web/Components/Account/Pages/ForgotPassword.razor:47–63`, `ResetPassword.razor:71–82`; `Services/ApplicationEmailSender.cs:6–25` | Menor / medio | Flujo de tokens y SMTP reutilizable. Login no exige cuenta confirmada (`Program.cs:67`), pero recuperación sí exige email confirmado: el alta administrada debe contemplarlo |
| Política de claves | `src/iMatch.Web/Program.cs:68–75`; `Data/SpanishIdentityErrorDescriber.cs` | Menor / bajo | Base: 12 caracteres, mayúscula/minúscula/dígito/símbolo, 5 fallos y 15 min. Es una configuración observada, no certificación bancaria |
| SMTP | `src/iMatch.Web/Services/SmtpSettingsService.cs:39–97,99–185`; `Components/Pages/AdminSmtp.razor`; `Services/ApplicationEmailSender.cs` | Menor / medio | MailKit y contraseña protegida con Data Protection. Nuevas claves y purpose/application name; nunca copiar secretos o almacén cifrado. No heredar destinos ni envío automático de información operativa |
| UI y navegación | `src/iMatch.Web/Components/Layout/MainLayout.razor:1–47`, `NavMenu.razor`; `wwwroot/app.css:1–13,57–59` | Menor / medio | Cabecera, menú, tablas, mensajes, Inter/Segoe UI, azules y cian. Usar logotipo CARTERA provisto. Corregir insignia fija “Producción” del layout (línea 9) para que refleje ambiente |
| Formularios/cuenta | `src/iMatch.Web/Components/Account/Pages` y `Components/PasswordInput.razor` | Menor / bajo | Reusar controles; revisar etiquetas, placeholders y mensajes en español; no asumir localización completa por tener cultura es-PY |
| Carga de archivos | `src/iMatch.Web/Components/Pages/Importazione.razor`; `Endpoints/ImportUploadEndpoints.cs:19–75` | Parcial / medio | Conservar carga reanudable/progreso; sustituir selección bancaria por archivos por lado/período y no conciliar automáticamente al terminar de cargar |
| TusDotNet | `src/iMatch.Web/Program.cs:143–157`; `Endpoints/ImportUploadEndpoints.cs:21–40,80–170`; `Services/ImportUploadTicketService.cs:6–36` | Menor / medio | TusDiskStore, expiración, checksum y ticket ligado a actor/ámbito. Aislar rutas y purposes. Revisar CSRF: endpoints deshabilitan antiforgery; no copiar esa excepción sin validar protección equivalente |
| Finalización de cargas | `src/iMatch.Web/Services/TusImportFinalizationService.cs:20–115`; `TusUploadCleanupService.cs` | Parcial / medio | Conserva controles de propietario, offset, nombres y tamaños, pero depende de cola/almacenamiento legacy y encola lotes con conciliación automática. Sustituir orquestación |
| Validación/archivo seguro | `src/iMatch.Web/Services/LegacyImportService.cs:19–21,783–966`; `TusImportFinalizationService.cs:16–18,26–62` | Parcial / medio | Adaptar límites observados de 250 MiB por carga y 500 MiB descomprimidos. Conservar streaming, control de rutas y archivos; parser de seis columnas específico nuevo |
| Parser y normalización | `src/iMatch.Domain/Reconciliation/LegacyBankStatementParser.cs`, `LegacyImportNormalization.cs`; `src/iMatch.Web/Data/ImportNormalizationDefaults.cs` | Parcial / alto | Conservar técnicas de parsing/configuración, sin importar defaults de entidades o reglas particulares. Perfil de fechas/importes y transformaciones versionadas nuevas |
| Informes | `src/iMatch.Web/Services/ReconciliationReportService.cs:15–94,143–178`; `IMatchFontResolver.cs`; `Endpoints/ReconciliationReportEndpoints.cs` | Parcial / medio | Reusar generación ClosedXML/PDFsharp y fuentes Linux; nueva consulta y contenido por proceso confirmado. No heredar columnas ni criterios de conciliado |
| Exportaciones | `src/iMatch.Web/Services/ReconciliationDataService.cs:1618–1623,2150–2189`; `LegacyStorageService.cs` | Parcial / medio | Reusar utilidades de streams/rutas; contratos nuevos genéricos conforme al documento 01. Distinguir CSV interoperable de XLSX/PDF de consulta |
| Auditoría | `src/iMatch.Web/Services/OperatorActivityService.cs:8–43`; `Components/Pages/AdminActivity.razor`, `TenantActivity.razor` | Parcial / medio | Buen punto de partida para actor/hora/acción. SaveChanges autónomo no garantiza atomicidad con negocio ni inmutabilidad. Guardar evento contable en la misma transacción y limitar permisos de borrado |
| Hashes | `src/iMatch.Web/Services/ControlHashService.cs:13–39`; `LegacyImportService.cs:886–920`; `ReconciliationReportService.cs:62` | Menor / bajo | Reusar SHA-256 incremental/streaming. Agregar manifiesto de proceso, versiones de reglas y comprobación de archivo inmutable; hash sin firma no acredita autoría |
| Configuración | `src/iMatch.Web/Services/ImportConfigurationService.cs`; `Data/OperationalModels.cs`; `Program.cs:112–118,161–176` | Parcial / medio | Aprovechar formularios y validadores. Crear versiones publicadas inmutables; no copiar seeders con catálogos particulares ni migraciones de negocio anteriores |
| PostgreSQL | `src/iMatch.Web/Program.cs:59–62`; `Data/ApplicationDbContext.cs`; `Services/LegacyImportService.cs:570–730` | Parcial / medio | EF para metadatos/Identity, Npgsql COPY FROM STDIN para lotes. Nuevo esquema con claves y constraints por proceso; sin tablas por archivo o cliente |
| Bloqueos | `src/iMatch.Web/Services/ReconciliationRelationLock.cs:10–36,40–75,91–130` | Parcial / medio | Patrón de lock por relación válido. El original de iMatch usa lock de sesión y conexión dedicada; CARTERA propone lock de transacción y cabecera con revisión. No copiar suponiendo que el lock cubre toda operación por sí solo |
| Reversión/histórico | `src/iMatch.Web/Services/UnreconciliationService.cs:19–67,158–225`; `ReconciliationDataService.cs:972–1146`; `ReconciliationHistoricalState.cs` | Parcial / alto | Reusar experiencia de previews/snapshots. Implementar anulación de última ejecución en cadena, sin portar cascadas o sustitución de archivos que cambien el alcance |
| Seguridad HTTP | `src/iMatch.Web/Security/SecurityHeadersMiddleware.cs:16–46`; `Program.cs:180–216` | Menor / medio | CSP con nonce, HTTPS, cookies seguras, HSTS, proxies loopback y antiforgery. Validar con Nginx/WebSocket y exportación; agregar autorización de recursos |
| Ambientes | `src/iMatch.Web/Program.cs:19–24,59–62,112–118,149–176,201–209` | Menor / bajo | Conservar opciones y secretos externos; separar desarrollo/pruebas/producción, claves y bases. No copiar appsettings operativos ni credenciales de seeding |
| Despliegue | `docs/DEPLOY_VPS_SENZA_DOCKER.md:6–10,350–505,827–860`; `deploy/imatch-worker.service`; `compose.yaml:5,49` | Parcial / medio | Guía sin Docker ya contempla Ubuntu 24.04, Nginx y systemd. Compose incluye web/worker/Caddy; no trasladarlo: solo PostgreSQL local. Inicialmente una unidad systemd del monolito |
| Pruebas | `tests/iMatch.Tests/iMatch.Tests.csproj:4–32`; carpetas `Security`, `Import`, `Reconciliation` | Parcial / medio | Reusar organización xUnit y controles útiles; nuevos fixtures exclusivamente sintéticos y PostgreSQL aislado. EF InMemory no demuestra constraints, locks ni rollback PostgreSQL |
| Worker/colas | `src/iMatch.Worker/Program.cs`; `src/iMatch.Web/Services/ImportQueueService.cs`, `ImportQueueWorker.cs` | Parcial / medio-alto | Reutilizar manejo de progreso/reintento como patrón. Un BackgroundService y cola persistente en el mismo proceso bastan inicialmente; no portar worker independiente ni motor al finalizar carga |

Las rutas abreviadas de la tabla que dicen “bajo Web” se resuelven bajo `I\src\iMatch.Web`. Los módulos localizados por nombre completo son puntos de extracción; no se afirma que todo el archivo sea copiable sin inspección de dependencias durante Fase 1.

`src/iMatch.Infrastructure/Class1.cs:1–7` es un contenedor vacío, y sus paquetes declarados son Dapper/MailKit (`iMatch.Infrastructure.csproj`). El acceso EF/Npgsql efectivo y los servicios operativos se encuentran en Web. Conviene reutilizar componentes concretos, sin copiar una estructura de capas suponiendo que ya contiene todas las responsabilidades separadas.

## Decisión sobre el motor

Recomendar **motor específico para CARTERA**, conservando ideas de indexación y conjuntos de disponibles. Evidencia principal: `src/iMatch.Domain/Reconciliation/LegacyReconciliationEngine.cs:5–32,37–85,90–131`; uso efectivo desde `src/iMatch.Web/Services/ReconciliationDataService.cs:1553–1594`.

| Aspecto | Motor iMatch observado | Necesidad de CARTERA |
| --- | --- | --- |
| Orden | Cruces internos de ambos lados antes del cruce entre lados | PRE, cruce entre lados, cancelación autorizada de entidad, POST |
| Referencia | Sufijos configurables por cantidad de dígitos | Referencia completa en comportamiento verificado |
| Autorización | Candidatos de importe/referencia sin descripción en `MatchCandidate` | Correspondencia procesadora/asiento y catálogo de cancelables |
| Cancelación | Etapas para negativos e internos de ambos lados | Catálogo explícito y un solo lado inicialmente |
| Clave monetaria | Construye clave textual con formato `F2` en línea 126 | Exactitud `decimal` según escala aprobada, sin redondeo implícito |
| Duplicados | Colas ordenadas por ID | Política de prioridad aprobada que contemple fecha y procedencia |

Adaptarlo exigiría reemplazar sus decisiones centrales y podría incorporar cruces indebidos. El motor específico debe ser pequeño, puro y probado; agrupar candidatos por referencia/importe/tipo, mantener colas estables por prioridad aprobada y registrar versión/regla por pareja. No trasladar las rutinas de SQL por fila del escritorio.

## Procedimiento de extracción en Fase 1

Copiar únicamente archivos genéricos seleccionados al repositorio nuevo, revisar licencias y dependencias, renombrar namespaces, quitar seeders/defaults operativos y escribir adaptadores contra el modelo propio. No crear referencias de proyecto a `C:\iMatch2`, enlaces simbólicos, llamadas HTTP a iMatch ni base compartida. Nuevas claves Identity/Data Protection, almacenamiento, roles y SMTP independientes.

Orden recomendado: Identity/layout → seguridad/configuración/SMTP → carga/hashing → utilidades de informes. Motor, estado contable y persistencia se desarrollan con contratos nuevos. No se ha copiado código en Fase 0.


## Aplicación en Paquete 4

Se revisaron en solo lectura `ReconciliationRelationLock`, `ReconciliationHistoricalState`, `UnreconciliationService` y `TusImportFinalizationService`. Se adapta el patrón de serializar una relación y verificar dependencias históricas: CARTERA usa lock transaccional de fila, generación monotónica, snapshots inmutables y eventos de anulación. No se copian eliminación de archivos, reconstrucción de bancos/servicios ni reglas interbancarias. Se conserva el motor propio aprobado del Paquete 3.

TUS necesita tickets, expiración, almacén y finalización autorizada propios; se difiere para validación posterior y se conserva carga limitada configurable. La generación de CSV adapta los contratos verificados del original y los perfiles del Paquete 2; no requiere las aplicaciones de referencia en ejecución. Detalle efectivo en [PAQUETE_4.md](PAQUETE_4.md).
