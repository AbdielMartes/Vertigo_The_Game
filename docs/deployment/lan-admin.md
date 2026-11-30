# Preparar una demostración LAN de Vértigo

## 1. Preparar el host y los paquetes

Usa `publish/server/win-x64` en un equipo Windows x64 compatible. Instala SQL Server Express
localmente, restaura o prepara la BD Vértigo y asigna al host su cuenta de aplicación restringida.
Mantén SQL accesible solo desde el host. Para cambios de esquema existentes usa el modo
`DatabaseSchema__UpgradeOnly=true` con las credenciales de mantenimiento y retíralo después.

Compara rutas y SHA-256 de los archivos contra el inventario antes de provisionar cada copia.
Verifica la CA pública y el certificado público del host con la [guía de certificados](../../src/Server/Vertigo.Server.Host/Transport/Certificates/README.md).
Con OpenSSL, desde una carpeta que contiene las copias públicas en PEM:

```sh
openssl x509 -in vertigo-ca.crt -noout -sha256 -fingerprint
openssl x509 -in vertigo-server.crt -noout -dates -text
openssl verify -CAfile vertigo-ca.crt -purpose sslserver vertigo-server.crt
```

Verifica la huella por otro canal autenticado. El SAN DNS exacto es `vertigo-server` y el uso
extendido debe incluir autenticación de servidor. Para la CA suministrada en DER, PowerShell puede
calcular la misma huella con `Get-FileHash -Algorithm SHA256 -LiteralPath .\vertigo-ca.crt`.
La huella de un archivo PEM completo es distinta de la huella X.509. Distribuye solo la CA pública
verificada al lado del ejecutable de cada copia cliente. Guarda PFX y secretos aparte.

## 2. Identificar la red autorizada

En Windows identifica el adaptador conectado y confirma el perfil privado con PowerShell:

```powershell
Get-NetIPConfiguration |
    Select-Object InterfaceAlias, IPv4Address, IPv6Address, IPv4DefaultGateway
Get-NetConnectionProfile | Select-Object InterfaceAlias, Name, NetworkCategory
```

En macOS identifica el dispositivo correspondiente al adaptador activo y sustituye `en0` si difiere:

```sh
networksetup -listallhardwareports
ipconfig getifaddr en0
ifconfig en0
```

Confirma con el administrador de la red el SSID o segmento permitido y las IP de los clientes.
Para una primera prueba usa IPv4 privada. Para IPv6 repite con direcciones unicast utilizables
en la red acordada. Evita depender de direcciones IPv6 link-local si los equipos requieren
identificadores de interfaz distintos.

## 3. Iniciar el host, habilitar solo NetTCP y comprobar alcance

En PowerShell ejecutado bajo la cuenta real del host configura estas opciones de ejemplo. Cambia la
IP, el directorio y el puerto por los acordados. Inyecta `Network__Certificate__Password` y
`ConnectionStrings__VertigoDb` mediante el mecanismo de secretos de la cuenta de servicio. Para SMTP
consulta [la guía del host](../../src/Server/Vertigo.Server.Host/Email/README.md).

```powershell
$env:Network__ListenAddress = '192.168.10.20'
$env:Network__Port = '8081'
$env:Network__Certificate__Path = 'C:\VertigoPrivado\vertigo-server.pfx'
$env:Logging__Directory = 'C:\VertigoDatos\Logs'
$env:MatchRecovery__Directory = 'C:\VertigoDatos\Recovery'
& 'C:\Vertigo\Host\Vertigo.Server.Host.exe'
```

El listener predeterminado es loopback. Concede a esa cuenta lectura del PFX y escritura en
los directorios de datos. Comprueba la ACL del PFX con `icacls $env:Network__Certificate__Path`
desde una sesión autorizada y verifica el arranque bajo la cuenta efectiva. Las variables
pertenecen al proceso. Usa rutas privadas acordes a la cuenta y conserva los permisos.

Si está autorizado, en **otra** ventana de PowerShell como administrador crea una regla de
entrada para el programa, dirección y puerto del ejemplo. Sustituye las IP remotas por las
de tus clientes. Mantén fuera de la regla SQL, otros puertos y perfiles públicos.

```powershell
$hostExe = (Resolve-Path -LiteralPath 'C:\Vertigo\Host\Vertigo.Server.Host.exe').Path
New-NetFirewallRule -DisplayName 'Vertigo NetTCP LAN demo' -Direction Inbound -Action Allow `
    -Program $hostExe -Profile Private -Protocol TCP -LocalAddress 192.168.10.20 -LocalPort 8081 `
    -RemoteAddress 192.168.10.31,192.168.10.32
Get-NetTCPConnection -State Listen -LocalPort 8081 |
    Select-Object LocalAddress, LocalPort, OwningProcess
```

Retira la regla de la demostración con
`Remove-NetFirewallRule -DisplayName 'Vertigo NetTCP LAN demo'` cuando termine el ensayo.
Para demostrar el caso bloqueado, en esa red de pruebas retira únicamente esta regla y comprueba que
un cliente autorizado pierde el acceso. Restáurala para continuar. Registra cualquier regla
preexistente que también permita el tráfico.

Desde los clientes prueba primero la IP, luego el nombre acordado.

```powershell
Test-NetConnection 192.168.10.20 -Port 8081 -InformationLevel Detailed
Resolve-DnsName vertigo-demo.example.test
```

```sh
nc -vz -G 3 192.168.10.20 8081
dscacheutil -q host -a name vertigo-demo.example.test
```

Sustituye el DNS de ejemplo por el nombre de tu red. Si la IP funciona y el nombre falla, compara
la resolución mediante esos comandos. Si el host escucha y se alcanza desde sí mismo, pero ambos
clientes remotos están bloqueados, revisa la regla y el perfil. Si los mismos equipos se conectan
por cable o por un SSID autorizado distinto, comprueba el aislamiento de clientes del primer Wi-Fi
con su administrador. Test-NetConnection y nc comprueban TCP. Desde bienvenida se comprueba
`CheckAvailability` autenticado por TLS.

### Mac del desarrollador con servidor desde Rider

1. Inicia Docker y el contenedor SQL de desarrollo. Conserva sus credenciales y el PFX que ya
   utiliza la configuración de Rider. Mantén el puerto de SQL publicado únicamente en loopback.
2. Obtén la IPv4 privada del adaptador activo con `ipconfig getifaddr en0`. En **Edit Configurations**
   del host de Rider, guarda el valor anterior y fija temporalmente `Network__ListenAddress` a esa
   dirección y `Network__Port` a `8081`. Reinicia el host. Desde el Mac, comprueba el listener con
   `lsof -nP -iTCP:8081 -sTCP:LISTEN`. El cliente del propio Mac también debe usar la IP LAN si el
   host escucha exclusivamente en ella.
3. En el segundo equipo Windows x64, extrae la carpeta autocontenida. Comprueba que
   `vertigo-ca.crt` esté al lado de `Vertigo.Client.UI.exe` y coteja su huella por un canal autenticado.
   Desde la red privada autorizada, prueba el puerto con `Test-NetConnection`. Abre el cliente y
   usa la misma IP y puerto que el cliente del Mac. Si macOS solicita acceso entrante, atiende la
   regla individual del host de acuerdo con la política del equipo.
4. Al terminar, detén el host y restaura la dirección anterior o elimina la variable para recuperar
   loopback. Conserva la configuración de SQL restringida al Mac.

## 4. Ejecutar la aceptación y registrar TLS

Usa dos equipos físicos y cuentas desechables. Abre cada cliente publicado sin SDK, conecta
desde el engranaje con **Comprobar conexión** y **Guardar ajustes**. Prueba registro e invitado,
cambia el idioma y reinicia para comprobar el destino guardado. Cierra sesión para cambiar de servidor.
Comprueba que el destino nuevo solo aparece como activo al guardar. Introduce un puerto incorrecto
o pulsa **Cancelar** y confirma que el destino anterior sigue activo. Repite con IPv6 si la LAN lo permite.

Para medir TLS, en un entorno desechable con el host o el cliente publicado, identifica su PID
y usa el proveedor de .NET `System.Net.Security`. El administrador puede usar `dotnet-trace`
instalado en el equipo de diagnóstico. Limita la duración y ejecuta únicamente **Comprobar conexión**
durante la traza. Por ejemplo, con el PID real del host:

```powershell
dotnet-trace collect --process-id 1234 --providers System.Net.Security:0xFFFFFFFFFFFFFFFF:4 `
    --duration 00:00:15 --output vertigo-lan.nettrace
```

Inspecciona `HandshakeStop` en un visor EventPipe y conserva solo fecha, plataforma y versión
negociada. En el evento de .NET, `3072` corresponde a TLS 1.2 y `12288` a TLS 1.3.
Evita registrar datos de aplicaciones y elimina la traza después de extraer la evidencia mínima.
Si Windows y macOS negocian TLS 1.2 con la configuración estándar, registra el resultado.
Para un ensayo aislado del **cliente macOS** contra un host compatible, puedes probar:

```sh
DOTNET_SYSTEM_NET_SECURITY_USENETWORKFRAMEWORK=1 ./Vertigo.Client.UI
```

Mantén el backend predeterminado del host para la demostración. El ensayo de activación global
de Network.framework en el host Mac negoció TLS 1.3 en NetTCP, pero produjo un fallo al conectar
a SQL del fixture. Microsoft documenta TLS 1.3 en Schannel a partir de Windows 11 y Windows Server 2022.
La aceptación de Windows requiere medir la negociación en la pareja física.

## 5. Partidas, fallos, respaldo y cierre

- Con dos jugadores, registra login e invitado, sala pública y privada, ingreso por código, invitaciones,
  solicitudes de amistad, bloqueo y desbloqueo, perfiles, clasificación y paginación con más de una
  página. Comprueba chat de sala y partida, listo, colocación, desmontaje, Master Plan y revisiones.
- Completa dos partidas, una de dos y otra de seis participantes. Compara tablero y resultado final
  en todos los clientes. Cada jugador comprueba su propia mano sin compartir su contenido. Con
  cuentas registradas verifica estadísticas después de terminar y también después de reiniciar.
- Desconecta un cliente durante su turno en una partida desechable. Comprueba que los demás siguen
  conectados, que la reconexión recupera la revisión y que las acciones mutables no se duplican.
  Prueba inactividad y expulsión con los tiempos y reglas vigentes. Repite con apagado controlado.
- Para el traslado, sigue [respaldo, restauración y reversión](transfer.md). El ensayo utiliza una BD
  desechable y el diario del mismo corte. Restaura en un segundo equipo con SQL local y cuenta
  restringida, conserva el SAN y la CA, cambia la IP desde el engranaje y vuelve a autenticar.
  Valida cuentas, estadísticas, relaciones y recuperación. Mantén un solo host activo y ensaya
  la reversión antes de abrir a los jugadores.
- Consulta los logs Technical y Security en los datos del host. Guarda ID de evento, categoría,
  fecha y resultado observado. Excluye credenciales, tokens, PFX, cartas, contenidos de peticiones
  y datos identificativos innecesarios. Usa la [matriz de aceptación](verification-07.md).

[Test-NetConnection](https://learn.microsoft.com/powershell/module/nettcpip/test-netconnection) ·
[Firewall de Windows](https://learn.microsoft.com/windows/security/operating-system-security/network-security/windows-firewall/configure-with-command-line) ·
[Diagnóstico de .NET](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace) ·
[TLS en macOS](https://github.com/dotnet/core/blob/main/release-notes/10.0/preview/preview7/libraries.md) ·
[Schannel](https://learn.microsoft.com/windows/win32/secauthn/protocols-in-tls-ssl--schannel-ssp-) ·
[CoreWCF](https://github.com/CoreWCF/CoreWCF) ·
[Restaurar SQL Server con SSMS](https://learn.microsoft.com/sql/relational-databases/backup-restore/restore-a-database-backup-using-ssms)
