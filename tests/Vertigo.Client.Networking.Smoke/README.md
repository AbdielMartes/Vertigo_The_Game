# Networking Smoke

Ejecuta el ensayo desde la raíz del repositorio contra un servidor NetTCP de laboratorio. Configura
el destino y la CA de laboratorio igual que para los demás Smoke.

Como invitado:

```text
dotnet run --project tests/Vertigo.Client.Networking.Smoke -- guest
```

Para una cuenta registrada de laboratorio, inyecta `VERTIGO_TEST_HOST_USER` y
`VERTIGO_TEST_HOST_PASSWORD` en el entorno del proceso desde Rider o el ejecutor de pruebas.

```text
dotnet run --project tests/Vertigo.Client.Networking.Smoke -- login
```

Ambos modos verifican la autenticación y el cierre de sesión. El modo `guest` verifica que la
creación de salas se rechace. El modo `login` comprueba creación de sala, chat y salida.
La salida indica si recibió un token y omite su valor. Los argumentos adicionales y la falta de
las dos variables de laboratorio producen el código de salida 2.

## Regresión completa de los seis Smoke

Usa el SDK indicado por el repositorio, una instancia de SQL de laboratorio, un host
NetTCP/TLS de laboratorio y Mailpit local para altas y desafíos. Ejecuta la preparación
del esquema con `prepare-database` sobre una base descartable de nombre único. Inicia el
host con el login de aplicación de esa base y con un directorio de recuperación exclusivo.
El puerto NetTCP debe estar libre. Configura `Email__Smtp__Host=127.0.0.1`,
`Email__Smtp__Port=1025` y `Email__Smtp__Security=DevelopmentLoopback` en un host con
`DOTNET_ENVIRONMENT=Development`. Consulta la configuración general en
[la guía del servidor](../../docs/deployment/server.md). El SMTP y la API de Mailpit
deben estar en loopback y disponibles en 1025 y 8025, respectivamente.

Compila primero las dos soluciones. Copia únicamente el certificado público de la CA del
laboratorio con el nombre `vertigo-ca.crt` junto al ejecutable de cada Smoke y de
TestAccounts.Setup. Usa un certificado de servidor emitido para el nombre esperado por el
cliente, `vertigo-server`. Configura `VERTIGO_SERVER_HOST` y `VERTIGO_SERVER_PORT` en el
entorno de los clientes, apuntando al host de laboratorio.

Configura `VERTIGO_TEST_MAILPIT=1` y las siguientes variables con dos cuentas ficticias de
nombres distintos y contraseñas que cumplan la política del proyecto:

- `VERTIGO_TEST_HOST_USER` y `VERTIGO_TEST_HOST_PASSWORD`.
- `VERTIGO_TEST_INVITEE_USER` y `VERTIGO_TEST_INVITEE_PASSWORD`.

Inyecta las contraseñas solo en el entorno del proceso. Usa TestAccounts.Setup para registrar
las dos cuentas y confirmar sus desafíos mediante Mailpit. Con el servidor iniciado, ejecuta
en orden desde la raíz del repositorio:

```text
dotnet run --no-build --project tests/Vertigo.Client.TestAccounts.Setup
dotnet run --no-build --project tests/Vertigo.Client.Networking.Smoke -- guest
dotnet run --no-build --project tests/Vertigo.Client.Multiplayer.Smoke
dotnet run --no-build --project tests/Vertigo.Client.LobbyPreparation.Smoke
dotnet run --no-build --project tests/Vertigo.Client.Reconnection.Smoke
dotnet run --no-build --project tests/Vertigo.Client.MatchBoard.Smoke
dotnet run --no-build --project tests/Vertigo.Client.PrivateInvitations.Smoke
```

| Smoke | Resultado esperado |
|---|---|
| Networking | Invitado conectado y desconectado. Creación de sala rechazada. |
| Multiplayer | Dos participantes entran e intercambian callbacks de sala, chat y salida. |
| LobbyPreparation | La preparación y el estado de los participantes llegan por callback. Se transfiere el anfitrión al salir. |
| Reconnection | Ambos participantes recuperan identidad y partida. |
| MatchBoard | Se comprueban tablero, turnos, cierre de ronda, expulsión, abandono y recuperación del resultado. |
| PrivateInvitations | Se comprueban amistades, invitaciones privadas, permisos y bloqueo. |

Cada ejecutable debe finalizar con código 0. Si falla alguno, conserva su código y la primera
línea de diagnóstico. Al terminar, detén el host de laboratorio y elimina exclusivamente la
base, el login, los archivos de certificado y los directorios generados para esa ejecución.
Si se usaron contenedores de laboratorio existentes, devuélvelos a su estado anterior.
