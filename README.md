![Ilustración de una torre de Vértigo sobre un plano azul](docs/assets/vertigo.svg)

# Vértigo The Game

Vértigo es un videojuego de mesa multijugador por turnos. Compite por construir el rascacielos personal más alto mientras compartes torres, administras tus módulos y decides cuándo desmontar o usar un Plan Maestro.

- Salas públicas y privadas, invitaciones y acceso por código.
- Partidas en red local, chat, clasificación y reconexión.
- Interfaz en español e inglés con música y efectos configurables.

El cliente está construido con **C# y Avalonia**. El servidor utiliza **CoreWCF sobre NetTCP con TLS**, **EF Core y SQL Server**. Las pruebas utilizan **xUnit**.

## Compilar y jugar

La entrega académica se ejecuta desde el código fuente. Necesitas el SDK de .NET **11.0.101** o un parche posterior de la misma banda. Para alojar una partida, también necesitas una instancia local de SQL Server, un certificado TLS y correo SMTP con una clave de verificación.

Desde la raíz del repositorio, compila las dos soluciones:

```sh
dotnet build Vertigo.Server.slnx
dotnet build Vertigo.Client.slnx
```

**Servidor.** En una sesión administrativa separada, define `DatabaseSchema__PreparationConnectionString`, `DatabaseSchema__RuntimeLogin` y `DatabaseSchema__RuntimePassword`. Ejecuta `dotnet run --project src/Server/Vertigo.Server.Host -- prepare-database` para aplicar las migraciones y crear la cuenta restringida. El [script SQL](docs/database/VertigoDb.sql) sirve como referencia del esquema.

Para iniciar el host, usa `ConnectionStrings__VertigoDb` con el login restringido. Configura el PFX con `Network__Certificate__Path` y `Network__Certificate__Password`. El certificado debe tener el SAN `vertigo-server`. Puedes usar la [plantilla de OpenSSL](src/Server/Vertigo.Server.Host/Transport/Certificates/openssl.cnf) para emitirlo.

Para el correo, define `Host`, `Port`, `Security`, `Username`, `Password` y `SenderAddress` con el prefijo `Email__Smtp__`. Para Gmail, usa `smtp.gmail.com`, puerto `587` y `StartTls` con una contraseña de aplicación. Define `Email__Verification__HmacKey` con 32 bytes aleatorios en Base64. Guarda los secretos fuera del repositorio. Usa la [configuración de ejemplo](docs/appsettings.example.json) como referencia y ejecuta:

```sh
dotnet run --project src/Server/Vertigo.Server.Host
```

El servidor escucha en `127.0.0.1:8081`. Para jugar en LAN, fija `Network__ListenAddress` a la IP privada del host y permite solo el puerto NetTCP en esa red. Mantén SQL en loopback.

**Cliente.** Coloca la CA pública verificada como `vertigo-ca.crt` en `src/Client/Vertigo.Client.UI/bin/Debug/net11.0/`, junto al ejecutable de la compilación anterior. Inicia el cliente:

```sh
dotnet run --project src/Client/Vertigo.Client.UI
```

En la pantalla de acceso, introduce la dirección y el puerto del servidor, comprueba la conexión y guarda los ajustes. [Reglamento oficial](docs/rules.md)

## Pruebas

Desde la raíz del repositorio:

```sh
dotnet test Vertigo.Client.slnx
dotnet test Vertigo.Server.slnx
```

## Créditos y licencias

Proyecto de [Abdiel Mar (AbdielMartes)](https://github.com/AbdielMartes). La música, los efectos, las fuentes y las bibliotecas conservan sus [atribuciones y licencias](docs/credits.md).
