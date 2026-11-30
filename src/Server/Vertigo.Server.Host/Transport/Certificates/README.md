# Certificados NetTCP de Vértigo

El host usa TLS 1.2 o 1.3 según lo que negocien .NET y los sistemas operativos. El cliente autentica al
servidor con una CA exclusiva de Vértigo y el SAN DNS exacto `vertigo-server`. El nombre DNS o la IP que
se configura para conectar solo sirve para localizar el host. Las cuentas y tokens de Vértigo siguen
autenticando a los jugadores.

## Generar la CA y el certificado del servidor

Usa OpenSSL o LibreSSL con los comandos indicados. En Windows se pueden ejecutar en Git Bash con
OpenSSL disponible. En macOS se pueden ejecutar en Terminal. `openssl.cnf` tiene las extensiones
de la CA y del certificado de servidor. Guarda la ruta absoluta de esa plantilla en `template`.

Primero prepara un directorio privado en el equipo que custodiará la CA. En Windows, configura la
ACL de la carpeta NTFS antes de generar cualquier clave privada. Guarda la CA privada fuera
del repositorio y desconectada cuando no se use. Usa frases de paso diferentes para la CA, la clave
del servidor y el PFX. Los comandos solicitan esas frases de manera interactiva.

```bash
template="$PWD/openssl.cnf"
if [ ! -f "$template" ]; then
  template="$PWD/src/Server/Vertigo.Server.Host/Transport/Certificates/openssl.cnf"
fi
ca_dir="$HOME/vertigo-ca-offline"

umask 077
mkdir -m 700 "$ca_dir"
cd "$ca_dir"
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -aes-256-cbc -out vertigo-ca.key
openssl req -new -x509 -sha256 -days 1825 -key vertigo-ca.key -out vertigo-ca.crt \
  -subj '/CN=Vertigo Private CA' -config "$template" -extensions vertigo_ca
```

En el equipo que custodiará la clave del servidor, genera la clave cifrada y la solicitud. Transfiere
únicamente el CSR al equipo de la CA.

```bash
umask 077
mkdir -m 700 "$HOME/vertigo-server-certs"
cd "$HOME/vertigo-server-certs"
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -aes-256-cbc -out vertigo-server.key
openssl req -new -sha256 -key vertigo-server.key -out vertigo-server.csr -subj '/CN=vertigo-server'
```

En el equipo de la CA, comprueba que la solicitud corresponde al servidor autorizado y fírmala. La
plantilla aplica el SAN y el uso de clave en la firma. Conserva el archivo de serie de la CA para las
emisiones posteriores.

```bash
cd "$ca_dir"
openssl req -in vertigo-server.csr -verify -noout
openssl x509 -req -sha256 -days 365 -in vertigo-server.csr -CA vertigo-ca.crt \
  -CAkey vertigo-ca.key -CAcreateserial -out vertigo-server.crt \
  -extfile "$template" -extensions vertigo_server
openssl verify -CAfile vertigo-ca.crt -purpose sslserver vertigo-server.crt
openssl x509 -in vertigo-server.crt -text -noout
openssl x509 -in vertigo-ca.crt -noout -fingerprint -sha256
```

Comprueba que la salida de X.509 contiene `DNS:vertigo-server` y el uso de autenticación de servidor.
Devuelve `vertigo-server.crt` y la CA pública `vertigo-ca.crt` al equipo del servidor. Genera allí el
PFX y guarda la contraseña de exportación por separado.

```bash
cd "$HOME/vertigo-server-certs"
openssl pkcs12 -export -inkey vertigo-server.key -in vertigo-server.crt -out vertigo-server.pfx \
  -keypbe AES-256-CBC -certpbe AES-256-CBC -macalg SHA256
chmod 600 vertigo-server.key vertigo-server.pfx
```

En Windows, usa una carpeta con NTFS y limita su ACL a la cuenta propietaria y a la cuenta que ejecuta
el host, con solo lectura para esta última si es distinta. Revisa la ACL con `icacls <carpeta>`.
En macOS, usa directorios privados (modo 700) y archivos de clave y PFX con modo 600. Haz copia
cifrada de la CA privada y restringe por separado el acceso a esa copia. Los certificados generados
para xUnit y Smoke se desechan al terminar las pruebas.

## Distribuir la confianza

Distribuye solamente `vertigo-ca.crt` a los clientes junto con el binario. Verifica su huella SHA-256
por un canal autenticado distinto de la transferencia del archivo. La aplicación lee
`vertigo-ca.crt` junto al ejecutable, incluso si arrancó desde otro directorio. En Rider, cópialo al
directorio de salida de cada ejecutable cliente que vas a usar. Mantén esa carpeta protegida contra
escritura de otros usuarios. El cliente usa un almacén de confianza privado del proceso y no requiere
instalar la CA en el sistema.

## Ejecutar y verificar

| Variable del host | Uso |
|---|---|
| `Network__ListenAddress` | IP literal. El valor por defecto es `127.0.0.1`. Para LAN, usa la IP de la interfaz deseada y permite solo ese puerto en el firewall de la red privada. |
| `Network__Port` | Puerto TCP. El valor por defecto es `8081`. |
| `Network__Certificate__Path` | Ruta del PFX. Las rutas relativas se resuelven desde el ejecutable del host. |
| `Network__Certificate__Password` | Secreto del PFX. Proporciónalo en la configuración local del proceso, fuera del repositorio. |
| `ConnectionStrings__VertigoDb` | Cadena de conexión de la cuenta restringida de Vértigo. |

El host conserva la instancia de certificado cargada durante toda la vida de CoreWCF y la libera al
cerrar. Usa el almacenamiento predeterminado de .NET para el PFX. Schannel puede rechazar claves
efímeras en Windows y el proveedor de macOS puede necesitar un llavero para la clave privada.
La cuenta que ejecuta el host debe poder leer el PFX y acceder a su almacenamiento de claves.

En macOS, desde la raíz y con la conexión SQL configurada:

```bash
export Network__ListenAddress=127.0.0.1 Network__Port=18081
export Network__Certificate__Path="$HOME/vertigo-server-certs/vertigo-server.pfx"
read -rs 'Network__Certificate__Password?Contraseña del PFX: '   # zsh
export Network__Certificate__Password
dotnet run --project src/Server/Vertigo.Server.Host
unset Network__Certificate__Password
```

En Windows, desde la raíz, con PowerShell 7.2 o posterior y la conexión SQL configurada:

```powershell
$env:Network__ListenAddress = '127.0.0.1'
$env:Network__Port = '18081'
$env:Network__Certificate__Path = Join-Path $HOME 'vertigo-server-certs/vertigo-server.pfx'
$env:Network__Certificate__Password = Read-Host 'Contraseña del PFX' -MaskInput
try { dotnet run --project src/Server/Vertigo.Server.Host }
finally { Remove-Item Env:Network__Certificate__Password }
```

En otra terminal, configura `VERTIGO_SERVER_HOST` como IP o DNS de destino y `VERTIGO_SERVER_PORT`
con el puerto del host. En ambos sistemas, ejecuta los siguientes comandos desde la raíz del repositorio:

```text
dotnet build Vertigo.Client.slnx
dotnet build Vertigo.Server.slnx
dotnet test Vertigo.Client.slnx
dotnet test Vertigo.Server.slnx
```

Copia la CA pública verificada a `bin/Debug/net11.0` de cada Smoke después de compilar. En zsh
usa `export VERTIGO_SERVER_HOST=127.0.0.1 VERTIGO_SERVER_PORT=18081`. En PowerShell usa
`$env:VERTIGO_SERVER_HOST = '127.0.0.1'` y `$env:VERTIGO_SERVER_PORT = '18081'`. La comprobación
de LAN requiere cambiar el listener y el destino a la IP LAN del host y ejecutar el cliente en el otro
equipo. Ejecuta los Smoke y comprueba que completan la autenticación de invitados y la reconexión.

```text
dotnet run --no-build --project tests/Vertigo.Client.Networking.Smoke
dotnet run --no-build --project tests/Vertigo.Client.Reconnection.Smoke
```

## Renovación e incidente de claves

El host emite el evento `ServerCertificateExpiring` al arrancar dentro de los últimos 30 días de
vigencia. Para renovarlo, genera una clave nueva, repite la firma con la CA vigente y prueba el
nuevo PFX antes de sustituir el anterior. Programa la expiración del nuevo certificado dentro de
la vigencia de la CA. Reinicia el host para que use el nuevo certificado.

La CA offline carece de CRL u OCSP que los clientes puedan consultar. El cliente sigue verificando
vigencia, firma, cadena, CA e identidad. Ante el compromiso de una clave de servidor, retirar el PFX
del host no invalida la copia robada. Rota la CA y el certificado, distribuye la nueva CA pública por
un canal confiable, elimina la confianza anterior y reinicia los clientes para cerrar sesiones TLS
existentes. Ante el compromiso de la CA, aplica la misma rotación a todos los despliegues que confían
en ella. Conserva un registro de certificados emitidos y de su fecha de expiración fuera del
repositorio.
