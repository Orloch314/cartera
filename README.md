# iMatch CARTERA

Monolito modular .NET 10 / Blazor Interactive Server, PostgreSQL 18 y multitenancy. Interfaz en español. El MVP reúne infraestructura/seguridad, configuración/importación, motor automático/manual y cierre con snapshots, autorizaciones, arrastre, anulación, reproceso y exportaciones.

Paquete 4 verificado: 122 pruebas .NET aprobadas (86 regresiones + 36 casos nuevos) y 12 comprobaciones Chrome (11 del recorrido completo y una de compatibilidad con Paquete 3), sin errores JavaScript. Resultados y mediciones en [PAQUETE_4.md](docs/PAQUETE_4.md); recorrido de revisión en la [guía de pruebas internas](docs/GUIA_PRUEBAS_INTERNAS.md). Aplicación: [https://localhost:7246](https://localhost:7246). Credenciales sintéticas en User Secrets; no compartirlas ni incorporarlas a Git. Pendiente homologación interna de consumidores bancarios y detalles de Shared; no se ha utilizado información bancaria real ni configurado el VPS.

El proyecto usa el host `dotnet` (`UseAppHost=false`) en desarrollo y producción; no necesita un lanzador nativo EXE propio.

## Desarrollo local

1. Instalar SDK .NET 10 y disponer de Docker Desktop. La solución fija SDK 10.0.204 con roll-forward dentro de .NET 10.
2. `dotnet restore iMatch.Cartera.sln --locked-mode` y `dotnet tool restore`.
3. En este entorno la instancia CARTERA ya existe: usar `./tools/Verify-LocalPostgres.ps1`. No ejecutar el inicializador ni recrear recursos para continuar el proyecto. `Initialize-LocalPostgres.ps1` se conserva únicamente para preparar una instalación nueva expresamente autorizada.
4. `dotnet build iMatch.Cartera.sln --configuration Release --no-restore`.
5. En PowerShell, establecer `$env:ASPNETCORE_ENVIRONMENT='Development'` y ejecutar `dotnet run --project src/iMatch.Cartera.Web --configuration Release --no-launch-profile -- --migrate` para aplicar migraciones con el rol migrador.
6. `./tools/Create-InitialAdmin.ps1 -Email administrador@su-dominio` solicita la clave de forma oculta y ejecuta `--bootstrap` con variables temporales. Alternativamente configurar `Bootstrap:Email` y `Bootstrap:Password` mediante User Secrets/entorno y ejecutar `--bootstrap`. Solo crea el primer administrador general; no reemplaza contraseñas ni crea cuentas predeterminadas. Las contraseñas requieren 12 caracteres y mayúscula/minúscula/dígito/símbolo. El correo de alta debe haber sido verificado por el administrador.
7. Confiar en el certificado HTTPS de desarrollo mediante el procedimiento .NET habitual si el equipo aún no lo tiene configurado. `./tools/Start-Local.ps1` inicia Kestrel en [https://localhost:7246](https://localhost:7246), fuera de Docker.
8. El administrador general crea tenants con un Admin Tenant inicial. Este administra usuarios, roles, SMTP y configuración de su tenant. La cuenta host no tiene acceso operativo a los datos de los tenants.

El contenedor es `imatch-cartera-postgres`, imagen PostgreSQL 18.4, puerto `127.0.0.1:5436`, volumen `imatch_cartera_postgres_data`. Bases `imatch_cartera` e `imatch_cartera_tests`. Roles específicos `imatch_cartera_migrator` y `imatch_cartera_app`; el de aplicación no es propietario, superusuario ni creador de bases/esquemas. `.env` y User Secrets contienen las claves; nunca ejecutar `docker inspect` mostrando todas las variables en logs compartidos. No usar `compose down -v` ni apuntar las pruebas a una base operativa.

## Configuración externa

| Clave .NET | Variable de entorno | Uso |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | Credencial del rol de aplicación |
| `ConnectionStrings:MigrationConnection` | `ConnectionStrings__MigrationConnection` | Solo comando `--migrate`, rol propietario de esquema |
| `Imports:MaximumUploadBytes` | `Imports__MaximumUploadBytes` | Predeterminado 33554432; entre 1024 y 536870912 bytes, sin quitar límites del parser |
| `Storage:Root` | `Storage__Root` | Directorio privado de archivos, fuera de wwwroot |
| `DataProtection:KeyPath` | `DataProtection__KeyPath` | Claves propias, persistentes y con permisos restringidos |
| `PublicBaseUrl` | `PublicBaseUrl` | URL HTTPS pública usada en recuperación; no derivada del Host recibido |
| `AllowedHosts` | `AllowedHosts` | Dominios admitidos |
| `Smtp:*` | `Smtp__Host`, `Smtp__Port`, etc. | SMTP externo para cuentas de administración host |
| `Logging:LogLevel:*` | `Logging__LogLevel__Default`, etc. | Nivel de logs |
| `Kestrel:Certificates:Default:*` | `Kestrel__Certificates__Default__Path`, `...__Password` | Certificado local si se necesita; en VPS termina TLS en Nginx |

SMTP de cada tenant se configura desde su interfaz y se guarda en la base con contraseña protegida por Data Protection y purpose por tenant. Host SMTP se configura externamente. No existe un servidor/destinatario real preconfigurado. Las pruebas de correo deben dirigirse a un receptor sintético local. Sin SMTP configurado la recuperación mantiene respuesta genérica y registra un aviso, sin revelar si existe la cuenta.

## Pruebas

`./tools/Test-Local.ps1` ejecuta pruebas xUnit con PostgreSQL real en `imatch_cartera_tests`; rechaza cualquier otra base para migraciones de prueba. Usa usuarios/correos sintéticos, contextos nuevos, solicitudes HTTP contra TestServer y rol de aplicación sin DDL. Resultados efectivos en [PAQUETE_1.md](docs/PAQUETE_1.md), [PAQUETE_2.md](docs/PAQUETE_2.md) [PAQUETE_3.md](docs/PAQUETE_3.md) y [PAQUETE_4.md](docs/PAQUETE_4.md).

`./tools/Test-WebPackage2.ps1` ejecuta la aceptación en Chrome instalado; requiere Node y Playwright disponibles (se pueden indicar `-NodePath` y `-PlaywrightPath`), servidor local y credenciales sintéticas externas en User Secrets. Crea solo tenants/usuarios `@ejemplo.test` y guarda capturas en `tmp/package2-web`, excluido de Git. No envía correos.

## Configuración e importación

El Admin Tenant administra «Entidades y relaciones», configura un borrador, importa correspondencias/cancelables, define perfiles y publica una versión inmutable. El operador entra por «Importación y pendientes», crea un período abierto, selecciona una versión publicada y carga los archivos de ambos lados. Debe revisar errores y advertencias contables. Las filas repetidas se conservan; la reimportación del mismo archivo se detecta por relación y tipo. No se ejecutan conciliaciones ni cierres.

Para revisar la instancia sintética ya preparada, `./tools/Show-DevelopmentAccess.ps1 -Role Tenant` o `-Role Operator` muestra las credenciales locales; sin parámetro muestra el host. No incorporar su salida a Git.

## Conciliación preliminar

«Conciliación preliminar» permite al operador abrir un período con archivos/posición inicial y una configuración publicada. PRE puede reservar IDs antes del cálculo automático; POST utiliza remanentes. Los grupos se validan por balance exacto total o por clasificación, incluidos ceros. Cada cambio genera una revisión nueva; un conflicto POST se conserva hasta resolverlo explícitamente. Filtros/páginas mantienen la selección. Solo los grupos y resultados guardados sobreviven al reinicio.

La importación manual revisa candidatos antes de aplicar todo el archivo; las ambigüedades requieren IDs explícitos. Los originales quedan privados. El menú muestra resultados, integrantes, saldos y diferencias. El cierre se realiza en «Cierres e histórico». `tools/Test-WebPackage3.ps1` ejecuta el recorrido Chrome; `-Resume` comprueba el resultado después de reiniciar el servidor. Requiere las mismas herramientas y credenciales externas que la aceptación web del Paquete 2.

## Cierres, autorización e histórico

En «Cierres e histórico» revise saldos, archivos, grupos y advertencias; registre su tratamiento y prepare. El operador confirma directamente o solicita autorización, según la versión fijada. El autorizador debe ser otra persona y no haber ejecutado el resultado ni sus ajustes. Un cambio de preliminar o controles invalida la solicitud. Los ajustes de apertura/cierre requieren Admin Tenant y motivo; no alteran movimientos ni cierres anteriores.

La confirmación conserva snapshot, auditoría y posición en una transacción. El período siguiente recupera automáticamente solo sus pendientes, con los mismos IDs. La posición inicial no se vuelve a importar después de cualquier cierre histórico. Cambios de cabecera vuelven obsoletos los preliminares anteriores; recalcular antes de confirmar. Rangos superpuestos se rechazan y los huecos se advierten.

El histórico es de solo lectura, con filtros, partidas paginadas, evidencias y descargas. Las exportaciones utilizan datos y perfiles congelados. «Regenerar con perfil histórico» agrega otro lote reproducible; una alternativa publicada se identifica y no reemplaza el original. Un fallo deja el cierre confirmado y permite reintentar. Solo se anula la última cabecera vigente, con motivo y confirmación explícita; si era doble requiere otro usuario. La anulación interna no revierte archivos bancarios externos. «Reprocesar» crea una revisión nueva vinculada al snapshot anulado.

`tools/Test-WebPackage4.ps1` ejecuta el recorrido sintético de tres períodos en Chrome. Requiere servidor local, Node/Playwright y las credenciales de revisión externas de los paquetes anteriores; no envía correos. Guarda capturas y resultados bajo `tmp/package4-web`, fuera de Git, y solo después de pasar guarda las cuentas de revisión. Consultar `tools/Show-DevelopmentAccess.ps1 -Role Approver` para el segundo usuario. `tools/Test-StagedSecrets.ps1` revisa el contenido del índice contra las credenciales locales conocidas y rutas operativas prohibidas, sin imprimirlas.

## Producción futura

Ubuntu Server 24.04 LTS; PostgreSQL 18 nativo, sin exposición pública; base/usuarios exclusivos; Kestrel en loopback, Nginx HTTPS y systemd. No Docker. Mismo código, conexiones/rutas/SMTP/URL/certificados/claves/logs externos. La instalación del VPS queda fuera de Paquete 1. Migraciones antes de iniciar la aplicación con identidad separada; el inicio normal no migra automáticamente. La guía de iMatch sin Docker se reutilizó como referencia de arquitectura, sin copiar configuraciones o secretos operativos.

## Seguridad y procedencia

Contextos EF por operación, ámbito de tenant validado en servidor, filtros cerrados por defecto y control de escrituras. Sesiones persistidas, cookies Secure/HttpOnly/SameSite, antiforgery, CSP, bloqueo por intentos, sello de seguridad y revalidación del circuito cada 15 segundos. MFA TOTP opcional. Datos Identity son un almacén de autenticación global; las consultas administrativas de usuarios exigen tenant y permisos, sin endpoint global de usuarios para tenants.

Reutilización y alcance en [matriz de componentes](docs/03_MATRIZ_REUTILIZACION_IMATCH.md). Decisiones aprobadas en [documento 06](docs/06_PREGUNTAS_Y_DECISIONES_PENDIENTES.md). No se usan fuentes de referencia durante la ejecución, ni conexiones a sus bases, ni datos bancarios reales.
