# Publicar y desplegar Vértigo

Para una demostración LAN, consulta la [guía del administrador](lan-admin.md), la
[guía del jugador](lan-player.md) y la [matriz de aceptación](verification-07.md).

## Compilar y publicar

La máquina que publica requiere un SDK para `net11.0`. Desde la raíz ejecuta los comandos siguientes.
Desde otro directorio, invoca el script por su ruta absoluta. Los cuatro RID admitidos por script son
`win-x64`, `win-arm64`, `osx-x64` y `osx-arm64`.

```bash
bash scripts/publish.sh client osx-arm64
bash scripts/publish.sh client osx-x64
bash scripts/publish.sh client win-x64
bash scripts/publish.sh client win-arm64
bash scripts/publish.sh server win-x64
```

```powershell
./scripts/publish.ps1 -Application client -Runtime win-x64
./scripts/publish.ps1 -Application server -Runtime win-x64
```

La salida `publish/<application>/<runtime>` incluye .NET para ejecutar sin Rider ni un SDK instalado.
Los scripts publican en Release, sin recorte, archivo único ni AOT. La carpeta final se obtiene por
renombrado de una carpeta de preparación hermana. Una ruta final existente se conserva. Muévela o
archívala explícitamente antes de publicar de nuevo. Si hay una interrupción abrupta, comprueba que no
quede otro publicador y retira solo la carpeta de preparación y `publish/.lock`. Ambos scripts
usan ese bloqueo para evitar que restauraciones de distintos RID compartan `obj/` simultáneamente.

[Publicación de .NET](https://learn.microsoft.com/dotnet/core/tools/dotnet-publish) ·
[Catálogo de RID](https://learn.microsoft.com/dotnet/core/rid-catalog) ·
[CoreWCF](https://github.com/CoreWCF/CoreWCF)

## Cliente

Entrega la carpeta de la arquitectura correcta con la [guía breve](client.md). Provisiona la CA pública
`vertigo-ca.crt` junto al ejecutable tras cotejar la huella SHA-256 X.509 con una fuente autenticada.
Un paquete sin esta CA puede abrir bienvenida y editar ajustes. La conexión requiere la CA verificada.

El ejecutable macOS funciona desde una carpeta autocontenida. Una estructura `.app` mejoraría el
lanzamiento desde Finder, pero incorpora metadatos y un proceso de firma. Esta distribución usa carpetas.
macOS aplica Gatekeeper y Windows puede consultar Defender y SmartScreen al abrir una descarga. Valida
la procedencia y sigue la política del equipo. La firma local ad hoc puede identificar una compilación
local para pruebas, pero no equivale a Developer ID ni a notarización.

[Plataformas de Avalonia](https://docs.avaloniaui.net/docs/supported-platforms) ·
[Gatekeeper](https://support.apple.com/en-us/102445) ·
[SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation)

## Host y motor SQL

Sigue la [guía del host](server.md), la [guía de certificados](../../src/Server/Vertigo.Server.Host/Transport/Certificates/README.md)
y la [guía SMTP](../../src/Server/Vertigo.Server.Host/Email/README.md). Para una puesta en servicio o
mudanza con datos existentes, aplica el [procedimiento de respaldo, traslado y reversión](transfer.md).

En Windows, para habilitar LAN, abre **Firewall de Windows Defender con seguridad avanzada**,
crea una regla de entrada personalizada para el ejecutable del host y limita el protocolo a TCP
y el puerto local a `Network:Port`. En **Ámbito**, indica las IP o la subred privada autorizadas.
Activa la regla solo en el perfil **Privado**. Revisa que la IP configurada en
`Network:ListenAddress` pertenece al equipo y que SQL Server conserva acceso exclusivamente local.
Si solo se juega en el mismo equipo, conserva el listener en loopback.

Para el despliegue académico en servicio, SQL Server 2025 Express en Windows x64 es la opción sin costo
de licencia adicional si el tamaño de la BD y la carga caben en los límites de Express. Las ediciones
Developer se licencian para desarrollo y pruebas. Evaluation tiene vigencia limitada. LocalDB se ejecuta
en una cuenta interactiva y no se adopta como motor del servicio. Conserva el motor SQL y el host en el
mismo equipo con SQL accesible únicamente de forma local. La [guía de SQL Server](../../src/Server/Vertigo.Server.DataAccess/Sql/README.md) cubre
la instalación desde cero y la adopción de bases anteriores mediante migraciones EF Core.

El ejecutable del host se puede compilar para macOS. Microsoft admite contenedores de SQL Server solo
en Linux sobre Intel o AMD x86-64 y excluye la emulación o traducción de ese soporte. Azure SQL Edge,
usado en pruebas locales desechables del proyecto, fue retirado en septiembre de 2025. La validación
NetTCP con ese fixture no certifica un despliegue SQL soportado en macOS.

[Ediciones de SQL Server 2025](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2025) ·
[Requisitos de SQL Server en Windows](https://learn.microsoft.com/sql/sql-server/install/hardware-and-software-requirements-for-installing-sql-server-2025) ·
[Soporte de contenedores](https://learn.microsoft.com/sql/linux/quickstart-install-connect-docker) ·
[Retiro de Azure SQL Edge](https://learn.microsoft.com/lifecycle/announcements/azure-products-retirement-september-2025)

## Archivos y diagnóstico

| Contenido | Ubicación |
| --- | --- |
| Ejecutables, dependencias, recursos y traducciones | Instalación de solo lectura |
| `vertigo-ca.crt` pública | Al lado del cliente |
| Preferencias | Datos locales de aplicación de la cuenta, `Vertigo/settings.json` |
| Logs y recuperación | Datos locales de la cuenta del host, `Vertigo/Server/Logs` y `Vertigo/Server/Recovery` |
| PFX, secretos y respaldos | Ubicaciones externas y privadas, administradas separadamente |

La ruta relativa del PFX y `appsettings.json` se resuelven desde el ejecutable del host. Las rutas
relativas de logs y recuperación se resuelven desde los datos locales del host. Para preservar datos
de un despliegue anterior que resolvía una ruta desde el directorio de trabajo, identifica la ubicación
efectiva anterior y configúrala con una ruta absoluta antes de actualizar. La plantilla
`appsettings.example.json` documenta opciones no confidenciales. Los secretos se inyectan al proceso
con variables de entorno. `Email__Smtp__*` se configura cuando se usa correo.

Una configuración inválida, un PFX ausente, dañado o inaccesible, un puerto ocupado, una dependencia
de ejecución faltante o un fallo al abrir la recuperación impiden arrancar. Un destino de logs
inutilizable deriva el diagnóstico a stderr. SMTP sin configurar deja el correo inactivo. Una cadena
SQL ausente impide el arranque. Si el motor cae o la cuenta pierde permisos, fallan las operaciones
que dependen de SQL y el host puede seguir respondiendo a operaciones en memoria. Comprueba la salud
completa iniciando sesión bajo condiciones representativas después de comprobar TLS.

Las plantillas y las guías se guardan en Git. `output/`, `publish/`, `backups/`, salidas de build y
pruebas, configuraciones privadas y material criptográfico generado quedan fuera de Git y de Repomix.
Para un respaldo SQL local usa `backups/` o la extensión `.sql.bak`.
