# Ejecutar el host de Vértigo

Instala el motor SQL Server en el mismo equipo. Provisiona la base y la cuenta de aplicación restringida.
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

Para actualizar un esquema existente, usa la cuenta administrativa exclusivamente para una ejecución
con `DatabaseSchema__UpgradeOnly=true`. Después retira esa variable y restaura la cuenta restringida.
Consulta `TRANSFER.md` para respaldar, trasladar y verificar una instalación.
