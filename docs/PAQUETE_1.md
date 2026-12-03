# Paquete 1 — Infraestructura y multitenancy

Estado de trabajo del 2 de diciembre de 2026: código compilable; ejecución bloqueada por Control de aplicaciones de Windows. No declarar paquete completo hasta aplicar migración y ejecutar pruebas. Este registro se actualizará con los resultados reales cuando el equipo permita cargar los ensamblados.

## Implementación

Solución `iMatch.Cartera.sln` con Core, Infrastructure, Web y Tests. .NET 10, ASP.NET Core/Identity/EF 10.0.8, Npgsql EF 10.0.3, MailKit 4.17.0 y dependencia PKCS corregida 10.0.13. Versiones de NuGet fijadas y lockfiles. Monolito Blazor Interactive Server; no hay contenedores web ni worker.

Tenant GUID y pertenencia única de la cuenta, con correo de acceso único global. Administración general crea/habilita tenants y su administrador inicial; no accede a datos operativos. Admin Tenant crea usuarios y modifica rol/estado dentro de su ámbito, sin poder asignar rol host. Roles Operador, Autorizador y Auditor disponen de permisos iniciales acordes al Paquete 1; las acciones de conciliación se incorporan con sus paquetes. Contexto EF nuevo por operación, filtros por TenantId cerrados si falta ámbito y guardas contra escritura cruzada. Almacén Identity global restringido a servicios de autenticación y consultas administrativas explícitamente autorizadas.

Cookie HTTPS Secure/HttpOnly/SameSite Strict, antiforgery, CSP/headers reutilizados, límite de cinco fallos y bloqueo de 15 minutos, clave mínima de 12 caracteres. Sesiones persistidas con 30 minutos de inactividad y máximo de ocho horas; revocación propia desde interfaz, revocación al cambiar rol/estado/clave y al deshabilitar tenant. Acceso de servidor revalida usuario/sello/sesión/tenant; circuito revalida cada 15 segundos. Recuperación por tokens Identity con caducidad de una hora y respuesta genérica. MFA TOTP reutilizado opcional.

SMTP separado por tenant, contraseña cifrada por Data Protection con propósito vinculado al tenant; la UI nunca devuelve el secreto. Host SMTP externo. Directorios por GUID del tenant bajo raíz externa, sin aceptar nombres o rutas del cliente. Base y permisos exclusivos. Auditoría de administración y sesiones inicial; eventos solo insertables por servicios del dominio de aplicación. Las futuras tablas de relaciones/procesos/snapshots incorporarán el mismo ámbito en paquetes 2–4; no se afirma que estén implementadas.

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

## PostgreSQL local comprobado

Instancia exclusiva autorizada posteriormente por el usuario: `imatch-cartera-postgres`, PostgreSQL **18.4**, imagen `postgres:18.4-alpine`, volumen nuevo `imatch_cartera_postgres_data`, publicación **127.0.0.1:5436 → 5432**. No se modificó el contenedor inicialmente inspeccionado ni ningún otro volumen/base.

`imatch_cartera` y `imatch_cartera_tests` creadas y propiedad de `imatch_cartera_migrator`. Roles migrador y aplicación con superuser/createdb/createrole deshabilitados. Aplicación solo CONNECT, USAGE de esquema y DML/USAGE sobre tablas/secuencias presentes/futuras del esquema. No tiene CREATE en public ni cartera. Credenciales aleatorias en .env ignorado y conexiones guardadas en User Secrets; no se imprimieron claves.

La comprobación de catálogo realizada antes de poder ejecutar EF devolvió **cero tablas** en esquema cartera: bases creadas, esquema funcional aún no migrado. No confundir creación de base con validación del esquema de la aplicación.

## Verificaciones realizadas

- `dotnet restore`: completado con acceso a NuGet. Se corrigieron los dos avisos de vulnerabilidad de PKCS transitivo de MailKit fijando 10.0.13; [aviso oficial](https://github.com/advisories/GHSA-846f-f764-76mx).
- `dotnet restore iMatch.Cartera.sln --locked-mode --force --disable-parallel -m:1` y `dotnet build iMatch.Cartera.sln --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false`: repetidos después de los ajustes de código, compilación correcta con cero errores y cero advertencias.
- `dotnet list iMatch.Cartera.sln package --vulnerable --include-transitive --no-restore`: los cuatro proyectos sin paquetes vulnerables reportados por los orígenes consultados.
- Versión, puerto, volumen, bases, propietarios y flags de roles: consultados mediante psql en el contenedor exclusivo.
- `tools/Verify-LocalPostgres.ps1`: conexión TCP autenticada como `imatch_cartera_app` a `imatch_cartera`, versión 18.4; USAGE de esquema verdadero, CREATE falso y superuser/createdb/createrole falsos. Contraseña transmitida por stdin, sin incorporarla a argumentos o salida.
- `.gitignore`: .env, almacenamiento, claves, bin/obj, resultados y temporales excluidos; fuentes de `Data/` incluibles. Se corrigió el patrón raíz `/data/` para no ocultar fuentes por diferencia de mayúsculas.

## Verificaciones pendientes por bloqueo de Windows

`dotnet ef migrations add InitialIdentityAndTenancy ...` no pudo cargar Infrastructure, incluso al compilar fuera del sandbox. Registro CodeIntegrity/Operational, evento 3077: `0x800711C7`, DLL que no cumple requisitos de firma de Control de aplicaciones. No es un error de compilación ni de conexión PostgreSQL. No se desactivó Smart App Control ni se cambiaron políticas de seguridad. Solo hay distro WSL de Docker Desktop, no un entorno Linux de desarrollo alternativo configurado.

Por ese bloqueo todavía no se generó/aplicó la migración inicial, no se iniciaron con éxito Kestrel/Blazor ni se ejecutaron las pruebas de integración. No hay equivalencia ni aislamiento dinámico acreditado. El archivo `tests/iMatch.Cartera.Tests/Package1Tests.cs` define once pruebas para PostgreSQL real y HTTP: filtros cerrados, escrituras cruzadas, ámbito falsificado, roles/usuarios ajenos, SMTP/directorios aislados, privilegios DB, cookies/CSRF, sesiones/tenant deshabilitado, políticas/tokens/bloqueo, rollback y auditoría. Son pruebas escritas y compiladas, aún no resultados ejecutados.

Después de autorizar legítimamente la ejecución del código de desarrollo en Windows: generar migración, compilar, ejecutar `--migrate`, probar `tools/Test-Local.ps1`, inspeccionar interfaz y actualizar este registro/estado. No iniciar Paquete 2 ni presentar commit de paquete completo antes de esa validación.

## Producción futura

Mismo código con configuración externa de conexión, almacenamiento, SMTP, URL/dominio, certificados, claves Data Protection y logs. PostgreSQL nativo sin puerto público; Kestrel loopback; Nginx y systemd en Ubuntu 24.04. Migración con identidad separada y arranque normal sin DDL. No se instala ni configura VPS en Paquete 1. Instrucciones locales y claves de configuración en README.
