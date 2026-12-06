# Límites del logging del servidor

Los destinos Technical y Security escriben archivos de texto `.log` mediante Serilog.
El destino predeterminado es `~/Library/Application Support/Vertigo/Server/Logs` en macOS
y `%LOCALAPPDATA%\Vertigo\Server\Logs` en Windows. `Logging:Directory` permite elegir otro.
Los archivos se llaman `technical-YYYYMMDD.log` y `security-YYYYMMDD.log`. Cada evento
comienza por la fecha UTC y la gravedad, seguidas del componente, identificador, mensaje
y propiedades disponibles. Los directorios Technical y Security son privados en Unix.
En Windows se heredan las ACL de la cuenta que ejecuta el proceso y del destino elegido.
El cliente conserva su proveedor de diagnósticos EventSource.
Los archivos históricos JSONL se conservan por separado de la rotación de los nuevos logs.

- Un fallo de almacenamiento o una interrupción del proceso puede provocar la pérdida de registros.
- Si se interrumpe una escritura, la última línea del archivo puede quedar parcial.
- La retención se mide por cantidad de archivos. Technical conserva hasta 30 y Security hasta 60.
- Ambos destinos rotan por día y por tamaño. El umbral de 10 MiB por archivo es aproximado y un evento puede sobrepasarlo.

El evento técnico `ServerStartupFailed` (2501) identifica un arranque que terminó con error.
El diagnóstico incluye la clave de configuración o la fase del fallo, sin registrar su valor.

El evento `ServerCertificateExpiring` (2502) informa al arrancar si el certificado NetTCP vence
dentro de los próximos 30 días. Registra la fecha en UTC.
