# Respaldar y trasladar un servidor Vértigo

## Preparación y respaldo

1. Instala en el destino una edición local compatible de SQL Server y el paquete del host de la arquitectura
   correcta. Usa una versión de SQL Server igual o posterior compatible con la copia de origen. Revisa el espacio
   para la restauración y prepara directorios privados de recuperación, logs y respaldo.
2. Anota versión de host y esquema, IP y puerto, cuenta de servicio y proveedor SMTP. Registra un conjunto de
   cuentas y estadísticas de control y las partidas recuperables. Programa una ventana sin jugadores e impide
   nuevas conexiones sin interrumpir una escritura en curso.
3. Espera a que el host procese el trabajo pendiente de estadísticas y revisa los logs. Detén el host con el
   mecanismo normal del servicio o con Ctrl+C si está en consola. Espera que finalice el proceso. Conserva los
   diarios de partidas completas y los marcadores de estadísticas aunque una tarea no haya terminado. El host
   reintenta los resultados pendientes al recuperar el diario.
4. Con el host detenido, usa SSMS para hacer un respaldo **completo** con suma de comprobación. Verifica la copia
   y conserva la original. Copia el directorio de recuperación completo del mismo punto de corte, manteniendo su
   estructura. `host.lock` se recrea si falta y su presencia en disco no significa que el host esté vivo.
5. Transfiere cifrados el respaldo y los diarios. Transfiere el PFX y su contraseña por canales separados. Mantén
   la CA privada en custodia. Conserva el SAN DNS `vertigo-server` y la CA existente si sigue vigente. La IP puede
   cambiar sin emitir otro certificado.

[Respaldos completos en SSMS](https://learn.microsoft.com/sql/relational-databases/backup-restore/create-a-full-database-backup-sql-server)

## Restauración y verificación

1. Restaura en el motor del equipo de destino mediante SSMS, usando el dispositivo de respaldo y las rutas de
   datos de destino. Comprueba `DBCC CHECKDB` antes del servicio. Si procede actualizar el esquema, ejecuta el
   modo `DatabaseSchema__UpgradeOnly=true` con una cuenta de mantenimiento y retírala al finalizar.
2. Crea o vincula el login al usuario restaurado con SSMS. Da a la cuenta de la aplicación solo acceso a esa BD y
   las operaciones de datos requeridas sobre `Players`, `PlayerStats`, `SessionTokens`, `Friendships`,
   `BlockedPlayers` y `MatchHistory`. Verifica que no tenga permisos de administración ni de DDL. Si utilizas
   autenticación integrada, concede permisos a la identidad efectiva del servicio.
3. Restaura el diario de recuperación y configura las rutas escribibles de recuperación y logs. Da a la cuenta del
   host solo lectura del PFX en su ubicación privada. Configura la conexión SQL local, la contraseña del PFX y
   SMTP con los secretos inyectados en el proceso. Comprueba el envío SMTP si el despliegue lo utiliza.
4. Configura IP/puerto. Habilita solo ese puerto TCP en el perfil privado y para las IP o subredes autorizadas.
   Mantén SQL local y desconecta el host de origen del servicio. Arranca el host de destino bajo su cuenta real.
5. En un cliente que ya confía en la CA correcta, abre el engranaje, configura la nueva dirección, ejecuta la
   comprobación TLS y guarda. Verifica autenticación, cuentas, estadísticas, reconexión y recuperación de una
   partida de control cuando corresponda. Revisa los logs por reintentos y comprueba que el resultado de una
   partida recuperada se registra una sola vez.
6. Reabre el servicio para los jugadores después de validar el destino. Conserva cifradas las copias y el registro
   del corte hasta cerrar el traslado.

[Restaurar con SSMS](https://learn.microsoft.com/sql/relational-databases/backup-restore/restore-a-database-backup-using-ssms) ·
[DBCC CHECKDB](https://learn.microsoft.com/sql/t-sql/database-console-commands/dbcc-checkdb-transact-sql)

## Reversión

Detén y aísla el destino antes de levantar el origen. Si el destino todavía no recibió escrituras, usa la BD y
el diario originales conservados en el corte. Si ya hubo escrituras, congela el destino y respalda su base y
diario juntos. Restaura esa copia en un motor compatible y verifica la consistencia antes de redirigir jugadores.
Si el motor anterior no admite el nuevo respaldo, conserva ambas copias y resuelve la recuperación con un motor
compatible antes de abrir el servicio. Usa un solo host activo para el despliegue en todo momento.
