# Paquete 1 — Infraestructura y multitenancy

Fecha de cierre: 2 de diciembre de 2026. **Paquete 1 completado y verificado**, disponible para revisión funcional. No se inició Paquete 2 y no se efectuó push. Esta entrega continúa el commit de avance `9852e91`; no repite Fase 0 ni reconstruye los componentes reutilizados.

## Ambiente y arranque normal

El usuario confirmó con captura Smart App Control desactivado; la lectura posterior de `VerifiedAndReputablePolicyState` devolvió 0. EF, TestHost y Kestrel pudieron ejecutarse. El agente no modificó políticas ni registro de Windows. Se creó y confió, con autorización, el certificado HTTPS de desarrollo. No confundir ese certificado local con los certificados del futuro VPS.

Instancia reutilizada sin recreación: `imatch-cartera-postgres`, PostgreSQL 18.4, `127.0.0.1:5436`, volumen `imatch_cartera_postgres_data`. Bases existentes `imatch_cartera` y `imatch_cartera_tests`; se conservaron los roles existentes. No se ejecutó el inicializador Docker, ni se tocaron bases de otros proyectos.

Aplicación iniciada mediante el host estándar .NET, fuera de Docker: **https://localhost:7246**. `/health` respondió `disponible`. Se comprobó el arranque con el rol `imatch_cartera_app` y la conexión de migración vacía en el proceso: el inicio normal no necesita credencial migradora ni ejecuta DDL. `UseAppHost=false` elimina la dependencia del lanzador nativo EXE y conserva el mismo modelo de ejecución previsto para Ubuntu.

## Migraciones y revisión de SQL

| Migración | Resultado y revisión |
| --- | --- |
| `20261203015300_InitialIdentityAndTenancy` | Generada con EF y aplicada por `imatch_cartera_migrator`. Crea esquema Identity, tenants, configuración, SMTP, sesiones y auditoría; PK, FK e índices. La operación Up no borra datos |
| `20261203015734_AlignIdentitySchemaVersion3` | Corrige la diferencia entre el modelo Identity de diseño y el de ejecución. Alinea tamaños de claves y agrega la tabla base de passkeys que corresponde al esquema Identity v3, sin habilitar una interfaz nueva de passkeys. Incluye prevalidación SQL que aborta si hay valores demasiado largos; no trunca datos silenciosamente |

Se conserva la primera migración porque ya había sido aplicada en la base de pruebas; la segunda permite actualizar ambas bases sin recrearlas ni reescribir su historial. Los nombres de EF usan timestamp UTC; la fecha de este informe sigue la zona del usuario.

Se revisó el script completo generado por `dotnet ef migrations script 0 AlignIdentitySchemaVersion3 ...`: creación de objetos y alteraciones controladas dentro de `cartera`, sin DROP/DELETE en las operaciones Up. Los métodos Down generados no se ejecutaron. SHA-256 del SQL revisado: `0094877611B5EBD86D9EB9EFCF3136C840AB3517058B29C3FB92ED2CE2C736FF`.

Verificación de catálogo en `imatch_cartera`: **15 tablas** (incluido historial EF), **26 índices**, **15 PK**, **12 FK** y **57 restricciones NOT NULL** reportadas por PostgreSQL. Todas las tablas pertenecen al migrador. El rol de aplicación dispone de DML y USAGE; USAGE del esquema es verdadero, CREATE es falso y superuser/createdb/createrole son falsos. La prueba de intento de CREATE TABLE obtuvo SQLSTATE `42501`. No se encontró ninguna tabla del esquema sin los permisos DML previstos para la aplicación.

`dotnet ef migrations has-pending-model-changes ...`: sin cambios pendientes. La suite también comprueba el modelo de ejecución y el de diseño contra las migraciones, y verifica que la base de pruebas no tenga migraciones pendientes.

## Compilación Release

Comando ejecutado después de las correcciones: `dotnet build iMatch.Cartera.sln --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false`.

Resultado: **correcta, cero errores y cero advertencias**. Stack: SDK .NET 10.0.204, Identity/EF 10.0.8, Npgsql EF 10.0.3; dependencias fijadas con lockfiles. La consulta de vulnerabilidades de los cuatro proyectos realizada durante la preparación no reportó paquetes vulnerables tras fijar PKCS 10.0.13.

## Pruebas automatizadas efectivamente ejecutadas

Comando: `./tools/Test-Local.ps1`, base PostgreSQL real `imatch_cartera_tests`. Resultado final del TRX: **12 ejecutadas, 12 aprobadas, 0 fallidas, 0 omitidas**. Son las once pruebas existentes más una regresión por el defecto de modelo Identity descubierto en esta verificación.

| Prueba | Resultado |
| --- | --- |
| `TenantQueriesFailClosedAndScopeIsPerContext` | Aprobada: sin ámbito no devuelve datos; contextos A/B aislados |
| `CrossTenantInsertUpdateAndDeleteAreRejected` | Aprobada: escrituras cruzadas rechazadas |
| `TenantAdminCannotEditForeignUserOrAssignHostRole` | Aprobada: administración y privilegios acotados |
| `TenantClaimTamperingDoesNotChangeScope` | Aprobada: claim alterado no cambia el ámbito autorizado |
| `StorageAndSmtpAreIsolatedAndSecretIsProtected` | Aprobada: directorios/configuración separados, contraseña protegida y permiso SMTP comprobado |
| `DatabaseRuntimeRoleHasNoDdlOrClusterPrivileges` | Aprobada: CREATE rechazado, sin privilegios de clúster |
| `HttpLoginUsesSecureCookieAndEnforcesPoliciesAndCsrf` | Aprobada: login HTTPS, cookies seguras, 401/403 y rechazo CSRF |
| `SessionRevocationAndTenantDisableInvalidateAccess` | Aprobada: revocación propia, rechazo de sesiones ajenas y deshabilitación sin revivir sesiones antiguas |
| `PasswordPolicyRecoveryTokenAndStampAreEffective` | Aprobada: política de clave, token inválido/reutilizado y sello de seguridad |
| `LoginLockoutPreventsFurtherAttempts` | Aprobada: bloqueo tras cinco intentos |
| `FailedTenantCreationRollsBackAndAuditIsScoped` | Aprobada: rollback administrativo y auditoría por tenant no modificable mediante el contexto |
| `RuntimeIdentityModelMatchesDesignTimeAndMigrations` | Aprobada: modelos de diseño/ejecución alineados con schema v3 e historial actualizado |

Se registraron y resolvieron los fallos previos: primero faltaban tablas; después una compilación fue bloqueada por Windows. Esas ejecuciones no se cuentan como aprobadas. El informe final es `tests/iMatch.Cartera.Tests/TestResults/package1.trx`, excluido de Git junto con los datos sintéticos y logs.

## Verificación web efectivamente ejecutada

Chrome con Playwright y HTTPS validado mediante el certificado local; sin desactivar validación TLS. El controlador CUA no pudo inicializarse, por lo que se utilizó esta alternativa de pruebas de navegador. Se inspeccionaron capturas locales de login, administración, usuarios, SMTP y contraseña.

1. Login con logo oficial cargado, identidad visual y textos en español.
2. Host crea tenants y administradores iniciales sintéticos; no ve navegación operativa de tenants.
3. Admin Tenant crea un operador y ve únicamente usuarios de su tenant; no dispone de administración host.
4. SMTP se guarda desde la interfaz para tenant A y permanece vacío en tenant B.
5. Operador sin menús administrativos; solicitud al endpoint de usuarios devuelve 403.
6. Cambio de contraseña desde la web, mensaje de éxito e ingreso posterior con la nueva clave.
7. Auditoría de tenant accesible al administrador, con trazas de las operaciones.

También se verificó recuperación completa: una solicitud web generó **un único correo sintético**, recibido por un servidor de prueba que escuchó exclusivamente en `127.0.0.1:2526`; se siguió el enlace HTTPS local, se restableció la clave y se ingresó con ella. El receptor se cerró al terminar. No se enviaron correos a destinatarios reales ni a un SMTP externo. Capturas y resultados JSON permanecen en `tmp/web-review/`, fuera de Git y sin contraseñas/token en el informe final.

## Defectos corregidos

- **Modelo Identity inconsistente**: el factory de diseño no configuraba schema v3. Se alineó la configuración y la creación de contexto de pruebas, se agregó migración correctiva y regresión. No se suprimió `PendingModelChangesWarning`.
- **Entrada anterior a conexión interactiva**: los formularios administrativos permitían escribir antes de estar conectados y podían perder los primeros valores. Ahora sus controles permanecen deshabilitados hasta el primer render interactivo; el recorrido real se repitió sin esperas artificiales de hidratación.
- **Cabecera de cuenta**: nombre y cierre se apilaban y recortaban en la barra heredada. Se corrigió distribución, contraste y adaptación a anchuras pequeñas.
- **Mensaje transitorio en inglés**: se reemplazó el texto predeterminado de autorización por “Verificando acceso…”.
- **Ruido de logs SQL**: categoría de comandos EF configurada en Warning por defecto, con posibilidad de configuración externa.

## Acceso y límites de la entrega

Se dejaron únicamente cuentas y tenants sintéticos de revisión en la base de aplicación. La cuenta host es `revision.host@ejemplo.test`; su contraseña aleatoria está en User Secrets (`Bootstrap:Password`), junto con las credenciales sintéticas de pruebas de navegador. `tools/Show-DevelopmentAccess.ps1` permite consultarla en la consola local sin mostrar conexiones PostgreSQL; no se ejecutó para incorporarla a logs ni a documentación. No hay cuentas/contraseñas predeterminadas en el código.

El servidor queda iniciado para revisión en https://localhost:7246. La preparación del VPS y la configuración de SMTP/certificados/dominio reales siguen fuera de esta entrega. No se acredita equivalencia contable con el escritorio ni aislamiento de tablas de conciliación todavía inexistentes: esas funciones pertenecen a paquetes 2–4. No quedan bloqueos de verificación de Paquete 1.

## Reutilización comprobable

Fuentes tomadas de `C:\\iMatch2\\src\\iMatch.Web` en solo lectura:

| Origen | Destino / adaptación |
| --- | --- |
| `Data/SpanishIdentityErrorDescriber.cs` | `src/iMatch.Cartera.Web/Data`, namespace propio |
| `Components/PasswordInput.razor`, `wwwroot/password-visibility.js` | Control reutilizado de contraseña visible/oculta |
| `Components/Account/IdentityRedirectManager.cs`, `Pages`, `Shared` | Formularios de claves y MFA; cuenta local sin registro público, enlaces, textos y seguridad adaptados |
| `Security/SecurityHeadersMiddleware.cs` | CSP y cabeceras, namespace propio |
| `wwwroot/app.css`, Bootstrap | Identidad visual, estilos y formularios; `cartera.css` agrega adaptación de logo/layout |
| `Program.cs`, proveedor revalidación Identity | Configuración reutilizada; pertenencia por TenantId y sesión persistida en lugar de catálogos particulares |
| `Services/SmtpSettingsService.cs` | Modelo/validación/protección/transporte MailKit adaptados a contexto por operación y SMTP por tenant |
| Guía `docs/DEPLOY_VPS_SENZA_DOCKER.md` | Referencia Ubuntu/Nginx/systemd; no se copiaron configuración ni credenciales operativas |

El logo oficial se incorpora a `wwwroot/images/imatch-cartera.png`; el original de `logo/` se conserva. No hay referencias de proyecto ni ejecución a iMatch o al escritorio original.


## Repositorio

Se actualizan `00_ESTADO_PROYECTO.md`, este informe, README, migraciones, la corrección de modelos/formularios/presentación y la regresión. Secretos, claves, .env, User Secrets, capturas, TRX, logs y temporales quedan fuera del índice. No se versionan datos bancarios. Commit local solicitado: `feat: completar infraestructura y multitenancy de iMatch Cartera`. Su identificador se comunica en la entrega, evitando una referencia circular al propio commit. No se realiza push. Paquete 2 requiere revisión/autorización posterior del usuario.
