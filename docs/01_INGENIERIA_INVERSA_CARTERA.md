# Ingeniería inversa de CARTERA

Documento privado de trazabilidad. Fecha: 2 de diciembre de 2026. Los nombres históricos de entidades aparecen solamente para localizar el comportamiento de referencia y no constituyen nombres del nuevo producto.

Actualización de Fase 1: Fase 0 aprobada. Se conserva este catálogo como evidencia histórica. Las decisiones aprobadas de 06 prevalecen sobre propuestas de generalización de este documento, especialmente en cancelaciones configurables de ambos lados, manuales atómicos, ajustes de saldos y exportaciones compatibles parametrizadas. No se renombrarán automáticamente cabeceras requeridas por destinatarios externos.

## Evidencia y grado de certeza

Raíz `O = C:\Codigo Fuente\CarteraGNB`. `F = O\FrmPreConcil.cs`. Las referencias `F:inicio–fin` son líneas físicas, numeradas desde 1 en el archivo inspeccionado. Se distinguen **V** (verificado por inspección), **I** (interpretación funcional) y **H** (hipótesis pendiente). No se ejecutó el sistema.

| Evidencia | Identificación |
| --- | --- |
| Fuente central, SHA-256 | `FF7EE3A2B03121D3B2D4425B3FDB6863A3416F856D7F67011F50FA425D594850` |
| Instructivo `O\Doc\Instructivo para utilizar el software CarteraGNB.docx`, SHA-256 | `80AA74727998771CA549B4CA4BED49991FD5DF402E5867B07DFD069D5F59995C` |
| Base iMatch inspeccionada | `C:\iMatch2`; HEAD `af00ccc60f3a071865d49de92c66fbcd0f33749b`. Las referencias son al árbol local leído, no una garantía de limpieza de ese árbol |
| Motor de dominio de iMatch, SHA-256 | `3877AFBE4739EE58BBCF003E44811A8974346FDEBDA2547A66637469B5C40564` |

Se revisaron `Program.cs`, proyecto y solución, ambos formularios y sus diseñadores, `Acumulador.cs`, todos los bloques de `FrmPreConcil.cs`, instructivo, metadatos de dependencias y componentes pertinentes de iMatch. Las imágenes del instructivo contienen ejemplos operativos: no se reproducen ni se extraen datos de sus filas a los entregables.

## Arquitectura original verificada

- C# y Windows Forms sobre `net6.0-windows`, no .NET Framework: `CarteraGNB.csproj:1–20`.
- Entrada en `Program.cs:10–15`, que abre `FrmPreConcil`. Lógica de importación, SQL, motor, exportación y UI concentrada en un formulario de aproximadamente 2.450 líneas: `F:11–2457`.
- Ejecución en `BackgroundWorker`, con cancelación por bandera: `F:688–741,812–834,841–884`. La bandera no garantiza reversión de trabajo confirmado.
- Acceso PostgreSQL mediante `Shared.DB.PostgresDB`: `F:17,61–116`. El manifiesto `bin\Debug\net6.0-windows\CarteraGNB.deps.json:57–61,146–152` declara Npgsql `2.0.11.93`; esto verifica el artefacto disponible, no el proveedor desplegado en producción.
- Tres referencias externas `..\Shared\Shared.DB`, `Shared.Tools`, `Shared.WinUI`: `CarteraGNB.csproj:13–16`. Ese directorio fuente no existe en la ruta relativa esperada. No se pudo auditar su implementación, rollback, codificación de CSV o semántica de parámetros.
- Configuración XML de rutas (`PreConcil.xml`), credenciales cifradas en archivo y dependencia de disco local/compartido: `F:16,42–47,61–116,1873–1897`. Hay valores sensibles en fuente; se documentan ubicaciones sin reproducirlos.

No se encontró en el código de la aplicación un modelo de procesos persistentes, autorización por usuario, cierre contable inmutable o separación de concurrencia entre operadores. Esta conclusión se limita al código disponible; la infraestructura externa puede imponer controles adicionales no visibles.

## Recorrido completo

| Paso | Comportamiento V | Ubicación |
| --- | --- | --- |
| Preparación | Operador elige movimientos, pendientes y cruces; carga opcionalmente correspondencias y cancelables, sustituyendo tablas | `F:120–229,286–324` |
| Lectura | Se exigen archivos existentes de movimientos y de pendientes para ambos lados | `F:926–985` |
| Normalización | Parser común de seis campos, fechas normalizadas y transformación de descripción; acumula importes | `F:328–463,606–658` |
| Área de trabajo | Genera CSV temporales, recrea cuatro tablas y elimina temporales | `F:988–1019,1902–1938` |
| Arrastre | Inserta pendientes en movimientos con identificadores nuevos y `previo=1` | `F:1064–1084` |
| PRE | Marca filas indicadas por archivo con `par_id=-1` | `F:1027–1032,2193–2428` |
| Automática | Recorre procesadora; busca entidad por referencia e importe, tipos opuestos y correspondencia autorizada | `F:1202–1266` |
| Cancelación | Busca pares internos autorizados únicamente en entidad financiera | `F:1037–1042,1113–1197` |
| POST | Ejecuta el mismo método de cruces manuales sobre el resultado restante | `F:1045–1050` |
| Salidas | Calcula sumas por estado, exporta CSV, escribe log y agrega resumen histórico | `F:1052–1057,1271–1830` |
| Jornada siguiente | “Limpiar” deriva nombres de pendientes a partir de archivos de la jornada anterior | `F:1977–2006` |

**I:** la unidad de operación es una jornada, inferida del instructivo y nombres de archivos. **H:** no se puede afirmar que se impida procesar un rango o repetir una jornada; no hay comprobación de período en el flujo inspeccionado.

## Instructivo: coincidencias y diferencias

El instructivo contiene “Precondiciones”, “Recibir los archivos, ajustar la denominación y el formato”, “Archivos de Cruce Manual”, “Casos especiales” y “Procesar los movimientos”. Se extrajo el texto y se inspeccionaron sus 21 imágenes incrustadas; los localizadores son los títulos y los nombres `word/media/imageN.png`, no números de página inventados.

Describe VPN y credenciales externas, nombres de movimientos con fecha `aaaa-mm-dd` y código de entidad, preparación manual mediante Excel y editor de texto, plantilla de nueve columnas, sustitución de tabuladores por `;` y eliminación de separadores de miles. Las imágenes 8, 11 y 12 muestran la plantilla y su conversión; las imágenes 13–21 muestran selección, “limpiar”, PRE, confirmación y fin del proceso. No se copian ejemplos de importes ni referencias de personas.

Coincide con `F:290,1977–2006` en la derivación del segundo nombre y pendientes. Confirma que POST existe pero es poco frecuente. “Casos especiales” tiene un TODO: no aporta reglas adicionales ejecutables. El procedimiento de eliminación de puntos y comas es una preparación humana documentada, no una normalización implementada por el parser de movimientos. Aplicarla automáticamente a cualquier moneda destruiría decimales; requiere un perfil de formato aprobado.

## Contratos de entrada verificados

### Movimientos y pendientes por lado

Fuente: `F:328–463`. Lectura completa del archivo, división por CR/LF, omisión de líneas vacías y espacios periféricos. Cada línea se separa por cualquiera de `;`, `,` o tabulador usando `RemoveEmptyEntries`; **no es un lector CSV con comillas**. No se debe confundir lo aceptado por este parser con lo aceptado por `COPY CSV` de otros archivos.

La primera línea siempre se omite como detalle. Si al dividirla tiene nueve campos no vacíos, interpreta campo 4 como saldo inicial, 5 como saldo final y 9 como cantidad declarada. Los campos 1–3 y 6–8 no se interpretan en este método: su semántica queda pendiente. Si la línea no tiene nueve campos, asigna saldos y cantidad cero; esto permite volver a leer un archivo de pendientes con una cabecera ordinaria de seis campos.

| Posición de detalle | Nombre interno | Tratamiento |
| --- | --- | --- |
| 1 | `Tipo` | `C` o `D` exactos; solo la palabra de título `tipo` se omite sin distinguir mayúsculas |
| 2 | `Fecha_inicial` | Texto día/mes/año normalizado |
| 3 | `Fecha_final` | Misma normalización; no se exige igualdad con la primera |
| 4 | `Descripcion` | Transformación específica descrita abajo |
| 5 | `Referencia` | Texto; no se trunca ni se convierte a número |
| 6 | `Monto` | Se conserva como texto; `decimal.Parse` se usa para sumas con cultura del proceso |

Control de cantidad solo si la declarada es mayor que cero. Control `saldoInicial + créditos − débitos = saldoFinal` solo si el final declarado es mayor que cero. No hay comprobación de continuidad del saldo inicial con el cierre previo. No hay control explícito de importe positivo, moneda, precisión, fecha de calendario válida o período común entre lados.

Fechas (`F:606–645`): acepta separadores `/`, `-`, `.`, año de dos dígitos prefijado por `20`, u ocho/siete dígitos sin separador (`ddmmaaaa`/`dmmaaaa`). Reconstruye texto; no instancia un tipo fecha. Un texto con aspecto de fecha inválida puede pasar esta etapa.

Descripción (`F:650–657`): si `_PBMOVDIA` aparece en posición mayor que cero, produce `PBMOVDIA_` seguido del prefijo anterior a la marca y descarta el resto. No transforma si aparece en posición cero; comparación sensible a mayúsculas. Es una regla específica que debe convertirse en transformación versionada configurable, con previsualización, sin cargarse como predeterminado del producto.

### Correspondencias y cancelaciones autorizadas

`F:190–223`: CSV con cabecera, delimitador `;`, importado mediante `COPY` del servidor. Correspondencias: dos columnas por posición `descrip,asiento`; cancelables: una columna `asiento`. Columnas `varchar(50)`. `existeCombinacion` exige igualdad de ambos valores; no existen prioridades o comodines en esa tabla (`F:1943–1954`). No se dispone de los contenidos efectivos de las tablas, por lo que no se afirma qué asientos están autorizados en la instalación real.

La UI deriva `cancelables.csv` de la carpeta del archivo de correspondencias; no lo elige mediante un selector independiente (`F:2012–2015`). El nuevo producto necesita una configuración explícita y validada para ambos catálogos.

### Cruces manuales PRE y POST

`F:2203–2258`: nueve columnas por posición, con cabecera y `;`: `fecha;clasif;usuario;descrip;bcd_debitos;bcd_creditos;gnb_debitos;gnb_creditos;obs`. Los cuatro importes nulos se convierten a texto `0`. Se valida balance del **archivo completo**, no por clasificación: total débitos de ambos lados menos créditos de ambos lados igual a cero.

Cada fila debe activar exactamente un importe, los otros tres como cadena `0`; valores como `0.00` no se consideran iguales a esa cadena. Se elige movimiento por fecha inicial, referencia igual a `usuario`, tipo e importe textual. La descripción se normaliza pero su condición de búsqueda está comentada. Se marca una fila con `par_id=-1`; no se registra un grupo de contrapartidas. Fuente: `F:2271–2369`. Los marcados anteriormente se excluyen por `par_id`, los cancelados no se excluyen por `auto_id`.

La rutina de preparación inicial `btnTest_Click` contiene un `return` inmediato (`F:2029–2032`): el SQL que transforma una planilla de cuatro columnas de importes en dos pendientes de seis columnas es código inalcanzable en ese manejador (`F:2034–2188`). No constituye una función de importación inicial vigente. El MVP necesita una operación explícita y auditada para esa carga.

## Salidas y compatibilidad

Fuente: `F:1440–1830`. `GrabarConsultaComoCSV` delega el formato a la biblioteca compartida y usa `;` por defecto (`F:1835–1845`). No se ha verificado su codificación, BOM, escape o terminador de línea. Se deben fijar mediante contratos sintéticos e información interna antes de declarar compatibilidad a nivel de bytes.

El prefijo es la coincidencia inicial de los nombres de ambos archivos, no una fecha calculada (`F:906–909,1850–1867`). Los nombres y columnas históricas siguientes se documentan por trazabilidad; los exportadores nuevos usarán nombres genéricos.

| Salida histórica | Columnas en orden | Particularidad y referencia |
| --- | --- | --- |
| `Cancelados_GNB.csv`, `Cancelados_Bancard.csv` | `a_id,b_id,igual_referencia,igual_descripcion,igual_monto,a_tipo,b_tipo,a_fecha,b_fecha` | Una fila por pareja, `a.id < b.id`; exportación de ambos lados aunque el motor solo cancela entidad. `F:1455–1498` |
| `Conciliados.csv` | `bcd_id,gnb_id,igual_referencia,igual_monto,bcd_descripcion,gnb_asiento,bcd_tipo,gnb_tipo,bcd_fecha,gnb_fecha` | Join por `b.par_id=a.id`; los manuales `-1` no aparecen como parejas. `F:1501–1523` |
| `Pendientes_GNB.csv`, `Pendientes_Bancard.csv` | `tipo,fecha_inicial,fecha_final,descripcion,referencia,monto` | Sin pareja ni cancelación; orden por ID. Reentrada del día siguiente. `F:1526–1543,1616–1633` |
| `PENDIENTES.csv` | `fecha,clasif,referencia,descripcion,bancard_debito,bancard_credito,gnb_debito,gnb_credito` | Cuatro bloques, columnas no aplicables vacías; sin orden global declarado. `F:1546–1613` |
| `Movim_UNIFICADO.csv` | `origen,id,fecha,movim,descripcion,referencia,monto,credito,debito,estado,par` | Actual/previo y estados; prefijos y valores de origen específicos. `F:1636–1703` |
| `<prefijo>_log.csv` | Secciones de cantidades, saldos y sumas | Formato de informe semiestructurado; no tabla homogénea. `F:1721–1799` |
| `Resumen_historico.csv` | 17 campos: ejecución, prefijo, saldos iniciales y finales por lado, cancelados/conciliados/pendientes por lado, créditos/débitos pendientes por lado, archivos involucrados | Append, fecha del entorno, no historial transaccional. Orden literal en `F:1802–1827` |
| `<prefijo>_CruceManual_log.txt` | Fecha, referencia, descripción, tipo, monto, secciones por lado | Solo incidencias; ruta fija y mismo nombre para PRE/POST, puede sobrescribirse. `F:2390–2409` |

### Cambios externos identificados antes de implementar

1. Renombrar archivos por lado a `Cancelados_EntidadFinanciera`, `Cancelados_Procesadora`, `Pendientes_EntidadFinanciera`, `Pendientes_Procesadora`. Sustituir columnas `bcd_*` por `procesadora_*` y `gnb_*` por `entidad_*`, así como valores de origen/prefijos. Es un cambio de contrato aunque se mantengan posiciones y tipos; requiere coordinar consumidores.
2. Mantener `Conciliados`, `PENDIENTES`, `Movim_UNIFICADO` si son útiles, pero versionar sus cabeceras genéricas. Los cruces manuales internos conservarán PRE/POST y pertenencia a grupo; cualquier exportación adicional de grupos se acuerda, sin alterar silenciosamente el archivo de parejas.
3. Los IDs persistentes nuevos no serán los números recreados cada jornada. Para consumidores que requieran números locales, ofrecer secuencia por proceso y mantener el ID durable en manifiesto separado.
4. Definir cultura de importes, precisión, fecha, escape, BOM y orden determinista. Ninguna mejora se declara compatible sin prueba. No incluir denominaciones originales como opción predeterminada de configuración.
5. Recuperar pendientes desde PostgreSQL cambia el procedimiento del operador; preservar exportación de seis columnas para interoperabilidad y restringir la importación inicial al inicio de una relación.

## Anomalías verificadas y alcance

| ID | Evidencia V | Clasificación y efecto posible |
| --- | --- | --- |
| A01 | `saldoFinal > 0`, `F:443`; cantidad declarada `>0`, `F:437` | Control funcional incompleto para cero/negativos; puede admitir archivo inconsistente. No demuestra que haya ocurrido |
| A02 | Máscara `DD/MM/YYYYMM` en `F:1208,1231` | Defecto técnico en el literal de ordenación. Efecto exacto depende de PostgreSQL; no se ejecutó. Corregir prioridad puede cambiar parejas duplicadas |
| A03 | POST reutiliza `par_id=-1` y cuenta todos los marcados, `F:1049,2413–2420` | Si PRE marcó N y POST M, compara N+M contra M. Interferencia verificada por el flujo, sin reproducción dinámica |
| A04 | Búsqueda y update manual solo filtran `par_id`, `F:2330–2355` | Un cancelado puede recibir también marca manual; estados ambiguos y doble clasificación |
| A05 | Commit por pareja automática/cancelación y por fila manual; helper confirma cada DML, `F:260–273,1179–1192,1247–1260,2355–2369` | Consistencia parcial de ejecución/lote; no hay transacción global. El wrapper externo impide afirmar todos los detalles del rollback |
| A06 | Interpolación de fecha, referencia e importe en manual; rutas interpoladas en COPY, `F:2330–2337,202–204,2226–2228` | Riesgo de inyección y errores con apóstrofes. Hay consultas parametrizadas en el motor, por lo que no todo SQL es concatenado |
| A07 | Secretos y material de cifrado literales, `F:63–75`; `FrmCredenciales.cs:17–24` | Defecto de seguridad confirmado. No se reproducen valores, no se abre ni descifra el archivo de credenciales |
| A08 | Sin desempate por ID en automático; cancelación y manual sin orden, `F:1122–1123,1160–1163,1208,1231,2330–2337` | Selección no determinista en duplicados; no hay deduplicación explícita |
| A09 | Fechas/importes persistidos como `varchar`; monto comparado como texto, `F:1911–1916,1231` | `100` y `100.00` pueden sumar igual y no cruzarse. La colación de PostgreSQL y formatos efectivos no se conocen |
| A10 | Helper muestra error y no relanza, `F:270–273`; retornos de archivos ausentes sin excepción, `F:941–954` | Flujo puede continuar tras DML fallido o notificar fin sin proceso completo; ver interacción `F:698–734` |
| A11 | Log de cantidades no agrega manuales, pero sumas incluyen `par_id NOT NULL AND auto_id IS NULL`, `F:1375–1432,1706–1714,1739–1745` | Totales de cantidades pueden omitir manuales. La diferencia de saldo se informa, no bloquea, `F:1794–1799` |
| A12 | Recreación de tablas permanentes globales y secuencias, `F:1905–1926,2204–2209` | Riesgo de interferencia concurrente, pérdida de histórico y falta de aislamiento por ejecución |
| A13 | Sufijo de ruta manual con espacio antes de comilla, `F:2227`; composición duplicada de carpeta temporal, `F:911–912` | Literales frágiles verificados; no se afirma fallo universal sin entorno de ejecución |

Cambios de seguridad, parametrización y aislamiento se incluyen en el diseño. Cambios en saldos, tipos monetarios, fechas, desempates, elegibilidad manual y reglas de agrupación requieren aprobación contable antes de implementarse. No se ha modificado ninguna regla del original.
