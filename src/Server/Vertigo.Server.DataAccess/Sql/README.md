# Preparar SQL Server para Vértigo

Se necesita una instancia de SQL Server local accesible por TCP, con autenticación SQL habilitada y
una base dedicada a Vértigo. Usa una cuenta de preparación con permiso para crear la base cuando
no existe, aplicar DDL y DML sobre esa base, administrar el login de ejecución y conceder los permisos
de objetos. Mantén esa cuenta en una sesión de mantenimiento separada de Rider y del servicio.

## Base nueva

1. Elige un nombre de base y un login de ejecución exclusivos de esta instalación. En una terminal
   de mantenimiento, inyecta estas variables desde tu almacén de secretos:

   | Variable | Valor |
   | --- | --- |
   | `DatabaseSchema__PreparationConnectionString` | Cadena SQL administrativa con `Initial Catalog` de Vértigo. Para conexión cifrada usa validación de certificado adecuada al servidor. |
   | `DatabaseSchema__RuntimeLogin` | Nombre de un login SQL dedicado, por ejemplo `VertigoRuntime`. |
   | `DatabaseSchema__RuntimePassword` | Contraseña nueva que cumpla la política de SQL Server, o la contraseña vigente si ya se creó el login. |

2. Desde la raíz del repositorio ejecuta:

   ```sh
   dotnet run --project src/Server/Vertigo.Server.Host -- prepare-database
   ```

   Con el host publicado, ejecuta `./Vertigo.Server.Host prepare-database` en macOS o
   `.\Vertigo.Server.Host.exe prepare-database` en Windows. El comando crea la base cuando falta,
   aplica las migraciones de EF Core, crea o valida el login y le concede permisos sobre las tablas concretas.
   No requiere datos iniciales. El éxito indica que el esquema y la identidad están listos.
3. Retira las tres variables de preparación y cierra la sesión administrativa. En la configuración de ejecución
   de Rider o de la cuenta de servicio, establece `ConnectionStrings__VertigoDb` con el login dedicado.
   Conserva la configuración del certificado y, si aplica, del SMTP según la [guía del host](../../../../docs/deployment/server.md).
4. Arranca CoreWCF y verifica TLS, registro e inicio de sesión. El arranque consulta el historial oficial y valida
   la compatibilidad de la versión inicial usando la misma conexión SQL restringida. Ante un diagnóstico de
   historial o esquema incompatible, vuelve a la preparación con una cuenta administrativa.

## Bases anteriores y recuperación

Detén el host y deja que terminen las escrituras. [Haz y verifica el respaldo completo y copia el diario](../../../../docs/deployment/transfer.md).
Aplica primero la preparación a una restauración aislada. Ejecuta después el mismo comando sobre la base objetivo
cuando su actualización esté autorizada.

La migración inicial acepta las seis tablas del catálogo reconocido. Admite `Username` de 32 o 20,
`Email` de 120 o 70 y presencia u omisión histórica de `CountryCode`. Verifica los demás metadatos antes de transformar
el esquema. Conserva el contenido existente, los identificadores, las relaciones, los hashes y los estados de sesión.
También reconoce la variante con las longitudes vigentes, las claves de nombres históricos, cuatro
índices ausentes y tres valores predeterminados equivalentes. El verificador exige que el catálogo
coincida con esa variante antes de normalizarlo. EF Core conserva el mismo identificador de migración inicial.
Si algún valor excede los límites, una intercalación de columna difiere de la intercalación de la base, o hay DDL
histórico no reconocido, detén la actualización y comprueba el diagnóstico sobre el respaldo restaurado. El comando
deja el contenido original y no recorta valores.

EF Core registra en `dbo.__EFMigrationsHistory` solo una vez que valida el resultado. Las modificaciones de tablas,
restricciones e índices y el registro aplicado se confirman juntos. Tras un fallo puede quedar creada la base o
una tabla de historial vacía. Corregida la causa, puede ejecutarse el comando otra vez. La creación del login
en `master` es una fase administrativa separada y el mapeo y los permisos en la base se aplican en otra transacción.
Si el login existe, el comando reutiliza su contraseña actual y verifica el mapeo. Para una base restaurada con
un usuario huérfano, selecciona un login dedicado nuevo o pide a su administrador que restablezca el mapeo
antes de reintentar. La reversión consiste en restaurar el respaldo previo junto con su diario.

### Permisos de ejecución

| Objeto | Permisos concedidos |
| --- | --- |
| `Players`, `PlayerStats`, `SessionTokens` | SELECT, INSERT, UPDATE |
| `Friendships` | SELECT, INSERT, UPDATE, DELETE |
| `BlockedPlayers` | SELECT, INSERT, DELETE |
| `MatchHistory` | SELECT, INSERT |
| `__EFMigrationsHistory` | SELECT |

El login debe ser exclusivo de la instalación y carecer de roles administrativos y de concesiones adicionales.
El arranque rechaza cuentas elevadas detectadas. Consulta [permisos del motor](https://learn.microsoft.com/sql/relational-databases/security/permissions-database-engine).

## Cambiar el modelo en el futuro

Tras editar el mapeo, desde la raíz restaura la herramienta local y crea una migración con un nombre en inglés
que describa el cambio. Revisa su SQL, prueba el comando de preparación sobre una base limpia y sobre una
restauración de la revisión anterior, y guarda la migración, sus metadatos y el `ModelSnapshot` de EF Core.

```sh
dotnet tool restore
dotnet ef migrations add DescribeSchemaChange --project src/Server/Vertigo.Server.DataAccess --output-dir Migrations
dotnet ef migrations script --project src/Server/Vertigo.Server.DataAccess
dotnet ef migrations has-pending-model-changes --project src/Server/Vertigo.Server.DataAccess
```

Aplica las migraciones con `prepare-database`. Crea un archivo nuevo para cada cambio posterior y conserva
las migraciones ya distribuidas. Los archivos SQL 001–004 se cargan como parte de la migración inicial y no
son pasos manuales. El arnés SQL usa `VERTIGO_TEST_SCHEMA_SQL` con una instancia desechable.

[Creación de DbContext en diseño](https://learn.microsoft.com/ef/core/cli/dbcontext-creation) ·
[Migraciones de EF Core](https://learn.microsoft.com/ef/core/managing-schemas/migrations/) ·
[Aplicación de migraciones, scripts y bundles](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying) ·
[Resiliencia de conexiones](https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency)
