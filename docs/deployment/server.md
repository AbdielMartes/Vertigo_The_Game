# Ejecutar el host de Vértigo

Instala el motor SQL Server en el mismo equipo. Sigue la [guía de SQL Server](../../src/Server/Vertigo.Server.DataAccess/Sql/README.md) para preparar la base y el login restringido.
Custodia el PFX fuera de la instalación y consulta `CERTIFICATES.md` para verificar su identidad.
La plantilla `appsettings.example.json` documenta opciones sin secretos. Copia las opciones no sensibles
que necesites a `appsettings.json` junto al ejecutable. Inyecta en el proceso las variables
`ConnectionStrings__VertigoDb`, `Network__Certificate__Path` y `Network__Certificate__Password` mediante
el mecanismo de secretos de la cuenta de servicio. Si habilitas SMTP, configura `Email__Smtp__*`.

En Windows inicia `Vertigo.Server.Host.exe` con la cuenta de servicio. El host escucha en loopback
por defecto. Configura `Network__ListenAddress` con la IP privada del equipo para habilitar LAN de
forma explícita. Limita el firewall al puerto TCP configurado en `Network__Port` y a los jugadores
autorizados. Mantén SQL Server accesible solo localmente.

`Logging__Directory` y `MatchRecovery__Directory` designan directorios escribibles por la cuenta.
Las rutas relativas se resuelven en sus datos locales en `Vertigo/Server`. Las rutas relativas del
PFX se resuelven junto al ejecutable. Usa rutas absolutas en despliegues administrados.

Para actualizar el esquema, sigue la [guía de SQL Server](../../src/Server/Vertigo.Server.DataAccess/Sql/README.md) con una identidad de mantenimiento.
Consulta la [guía de respaldo y traslado](transfer.md) para preservar la base y el diario.
