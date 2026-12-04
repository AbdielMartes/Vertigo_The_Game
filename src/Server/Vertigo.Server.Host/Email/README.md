# Correo transaccional de Vértigo

El host configura `IEmailSender` en la sección `Email:Smtp`. El envío y la prueba de consola son síncronos. Sin esa sección el servidor arranca con las plantillas
disponibles y sin transporte de correo. Si la sección existe y es inválida, el arranque falla antes de abrir los
endpoints. Reinicia el proceso tras cambiar la configuración. Las variables de entorno usan `__` para delimitar
niveles. [Configuración de .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration)

| Variable | Valor local | Ejemplo para Brevo |
| --- | --- | --- |
| `Email__Smtp__Host` | `127.0.0.1` | `smtp-relay.brevo.com` |
| `Email__Smtp__Port` | `1025` | `587` |
| `Email__Smtp__Username` | Vacío | Login SMTP de la cuenta |
| `Email__Smtp__Password` | Vacío | Clave SMTP inyectada en el proceso |
| `Email__Smtp__SenderAddress` | `vertigo@example.test` | Dirección Gmail verificada en Brevo |
| `Email__Smtp__SenderName` | `Vértigo` | `Vértigo` |
| `Email__Smtp__Security` | `DevelopmentLoopback` | `StartTls` |
| `Email__Smtp__TimeoutSeconds` | `15` | `15` |

El plazo es de 1 a 120 segundos (15 por defecto) para conexión, autenticación y envío en conjunto.
Al vencer, se cierra el socket. La resolución DNS síncrona depende del sistema y puede retrasar el retorno.
Los modos TLS requieren credenciales y conservan la validación de certificados. `StartTls` exige que el servidor
ofrezca STARTTLS. La configuración de Brevo de esta guía usa `StartTls` en el puerto 587. `DevelopmentLoopback` requiere
el entorno `Development`, una IP literal de loopback y credenciales vacías.
[Modos seguros de MailKit](https://mimekit.net/docs/html/T_MailKit_Security_SecureSocketOptions.htm)

## Prueba local con Mailpit

Desde la raíz del repositorio, en Bash o Zsh:

```sh
docker run --detach --rm --name vertigo-mailpit \
  -p 127.0.0.1:1025:1025 -p 127.0.0.1:8025:8025 axllent/mailpit

(
  . src/Server/Vertigo.Server.Host/Email/Configuration/smtp.env.example
  dotnet run --project src/Server/Vertigo.Server.Host -- --send-email-probe jugador@example.test
)
```

Abre `http://127.0.0.1:8025/` y comprueba el remitente, el asunto y las pestañas HTML y texto del mensaje.
El comando envía un solo correo con el valor ficticio `TEST-ONLY` y termina. La prueba se ejecuta como comando de consola independiente del host NetTCP y de SQL Server. [Imagen oficial de Mailpit](https://mailpit.axllent.org/docs/install/docker/)

Puedes comprobar de forma automatizada los encabezados y ambas representaciones capturadas en la API de Mailpit.
La prueba requiere un Mailpit local en los puertos del ejemplo y se omite en la ejecución ordinaria.
[API de Mailpit](https://mailpit.axllent.org/docs/api-v1/)

```sh
VERTIGO_TEST_MAILPIT=1 dotnet test Vertigo.Server.slnx --filter FullyQualifiedName~MailpitEmailTests
docker stop vertigo-mailpit
```

## Brevo y prueba real controlada

Ten a mano el **Login** de **Settings → SMTP & API → SMTP**, la clave SMTP de Brevo, la dirección Gmail ya
verificada en Brevo y un buzón de prueba bajo tu control. El proceso se autentica directamente con Brevo por SMTP.
Ejecuta este bloque desde la raíz del repositorio en Bash o Zsh, con salida TCP al puerto 587. Primero compila
el host. La terminal oculta la clave al introducirla y las variables se exportan solo para la ejecución de la prueba.
Para desplegar el servidor, inyecta esas mismas variables desde la configuración del entorno de ejecución.
[Configuración SMTP transaccional de Brevo](https://help.brevo.com/hc/en-us/articles/7924908994450-Send-transactional-emails-using-Brevo-SMTP)

```sh
dotnet build src/Server/Vertigo.Server.Host && (
  export DOTNET_ENVIRONMENT=Production
  export Email__Smtp__Host=smtp-relay.brevo.com
  export Email__Smtp__Port=587
  export Email__Smtp__SenderName='Vértigo'
  export Email__Smtp__Security=StartTls
  export Email__Smtp__TimeoutSeconds=15

  printf 'Login SMTP de Brevo: '
  IFS= read -r Email__Smtp__Username || exit 1
  printf 'Dirección Gmail verificada en Brevo: '
  IFS= read -r Email__Smtp__SenderAddress || exit 1
  printf 'Buzón de prueba: '
  IFS= read -r probe_recipient || exit 1
  printf 'Clave SMTP de Brevo: '
  IFS= read -rs Email__Smtp__Password || exit 1
  printf '\n'
  export Email__Smtp__Username Email__Smtp__SenderAddress Email__Smtp__Password

  dotnet src/Server/Vertigo.Server.Host/bin/Debug/net11.0/Vertigo.Server.Host.dll --send-email-probe "$probe_recipient"
)
```

1. **Autenticación y tiempo de respuesta.** La terminal muestra `SMTP authentication succeeded` y la duración de
   esa fase si Brevo acepta las credenciales. El tiempo total en milisegundos abarca la conexión, STARTTLS,
   autenticación y aceptación del mensaje, o el fallo. En Mailpit local se omite la fase de autenticación.
2. **Entrega.** Busca el destinatario y el asunto en **Transactional → Logs** de Brevo y verifica el estado
   `Delivered`. Ese estado confirma que el servidor del destinatario aceptó el mensaje. Confirma por separado que
   aparezca en el buzón y revisa también spam y Promociones. Los tiempos de la terminal miden la respuesta SMTP.
   [Registros transaccionales de Brevo](https://help.brevo.com/hc/en-us/articles/360021533839-Manage-your-transactional-logs-and-email-previews)
   · [Qué significa el estado Delivered](https://help.brevo.com/hc/en-us/articles/35699922048146-View-and-export-your-event-logs)
3. **Formato.** Comprueba el asunto «Verifica tu correo para registrarte», los acentos y el valor ficticio
   `TEST-ONLY` en la plantilla. Para revisar ambas partes en Gmail, abre **Mostrar original** y comprueba
   el MIME `multipart/alternative` con `text/plain` y `text/html`.

Ante una desconexión o un timeout durante el envío, revisa el registro transaccional antes de repetirlo. SMTP puede
haber aceptado el mensaje antes de perderse la respuesta. El comando realiza un intento por invocación. Si falla
en SMTP, devuelve un código de salida distinto de cero e indica la categoría y el código numérico si se conoce.

### Limitaciones del remitente Gmail

La verificación de la dirección Gmail en Brevo confirma acceso al buzón. La autenticación de dominio con DKIM y
DMARC requiere administrar ese dominio. Brevo documenta que sustituye el remitente de cuentas gratuitas como Gmail
por una dirección propia. Su ejemplo para correo transaccional termina en `t-sender-sib.com`. Revisa el encabezado
`From` del mensaje recibido para saber qué dirección se mostró y ten en cuenta que el correo puede filtrarse o
rechazarse. El plan gratuito incluye 300 envíos diarios y puede poner en cola correos transaccionales al alcanzar
la cuota. [Política de remitentes de Brevo](https://help.brevo.com/hc/en-us/articles/14925263522578-Comply-with-Gmail-Yahoo-and-Microsoft-s-requirements-for-email-senders)
· [Límites del plan gratuito](https://help.brevo.com/hc/en-us/articles/208580669-FAQs-What-are-the-limits-of-the-Free-plan)

## Cambiar de proveedor o sustituir una clave

Para otro proveedor SMTP, actualiza host, puerto, credenciales, modo TLS y remitente. Si el proveedor requiere
un transporte distinto de SMTP, registra otra implementación de `IEmailSender` en la composición del host.

Ante una clave comprometida, elimínala de inmediato en **Settings → SMTP & API → SMTP** de Brevo. Genera una clave
nueva, reemplázala en el gestor de secretos, reinicia los procesos afectados y ejecuta la prueba controlada.
[Gestión y revocación de claves SMTP](https://help.brevo.com/hc/en-us/articles/7959631848850-Create-and-manage-your-SMTP-keys)

## Gmail directo y verificación interna

Para una cuenta personal que admita contraseñas de aplicación, usa `smtp.gmail.com`, puerto 587 y modo
`StartTls`, o puerto 465 y modo `TlsOnConnect`. Configura la dirección completa de Gmail en
`Email__Smtp__Username` y `Email__Smtp__SenderAddress`. Activa la verificación en dos pasos en Google y guarda
una contraseña de aplicación para Vértigo en el gestor local de secretos como `Email__Smtp__Password`.
Algunas cuentas o políticas de seguridad restringen esa opción. Google revoca estas claves si cambias la contraseña
de tu cuenta. [Contraseñas de aplicación de Google](https://support.google.com/accounts/answer/185833)

Para habilitar el componente interno, configura `Email__Verification__HmacKey` con 32 bytes aleatorios
codificados en Base64 y conservados como un secreto dedicado al servidor. Si omites la sección de verificación,
el componente queda desactivado. Una sección incompleta, una clave inválida o la falta de SMTP impiden el arranque.
Cambiar la clave invalida los desafíos pendientes y reinicia efectivamente el historial de límites vinculado a la clave.

Los ajustes opcionales bajo `Email__Verification__` son `ValidityMinutes` (5), `MaximumAttempts` (5),
`ResendSeconds` (60), `HourlySendLimit` (5) y `SourceHourlyLimit` (20). La limpieza conserva cada registro
durante al menos 24 horas después de su vencimiento y elimina hasta 1 000 por ciclo horario, incluidos los
consumidos, revocados y fallidos. Un envío fallido también cuenta para los límites. Las futuras integraciones
deben resolver en el servidor la operación, la identidad, la sesión y la IP de origen confiable antes de llamar
al componente. El parche deja los flujos públicos en su estado actual.

## Activación de cuentas verificadas

A partir de 10.5.2, el host requiere `Email:Verification` y `Email:Smtp` para iniciar los servicios
NetTCP. Conserva una clave HMAC distinta por servidor o despliegue. Usa el mismo cliente y servidor
de esta versión. El registro anterior y el inicio de sesión en una sola llamada devuelven una
indicación de actualización.

Programa la activación entre partidas. La migración marca como pendientes de verificación los
correos históricos y revoca las sesiones registradas ya emitidas. Cada jugador conserva su cuenta y
verifica su dirección en el siguiente acceso. Las sesiones nuevas pueden reconectarse según su
vigencia y el cierre de sesión conserva la confianza elegida.

Las solicitudes pendientes duran 30 minutos. Cada código mantiene su propia vigencia y su
presupuesto de reenvíos. La confianza de dispositivo vence siete días después de verificar un código
y no se prolonga al iniciar sesión. Cambiar la contraseña revoca la confianza y las sesiones
existentes. Cambiar los datos de credenciales invalida los desafíos y verificadores vinculados a los
datos anteriores. El cliente guarda la confianza por servidor en el Llavero de macOS o el
Administrador de credenciales de Windows.
