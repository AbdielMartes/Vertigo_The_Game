# Ejecutar Vértigo

1. Extrae la carpeta completa. En Windows x64 o ARM64, abre `Vertigo.Client.UI.exe` del paquete correspondiente.
   En Apple Silicon usa `osx-arm64` y en Mac Intel usa `osx-x64`. En macOS ejecuta
   `./Vertigo.Client.UI` desde Terminal. Si el archivo perdió los permisos al extraerlo, recupera el permiso
   de ejecución con `chmod u+x Vertigo.Client.UI`.
2. Solicita al administrador el archivo público `vertigo-ca.crt` y la huella SHA-256 de su certificado
   X.509 por otro canal autenticado. Comprueba la huella con
   `openssl x509 -in vertigo-ca.crt -noout -sha256 -fingerprint` donde esté disponible OpenSSL.
   El administrador puede verificar una CA DER con PowerShell mediante
   `(Get-FileHash -Algorithm SHA256 -LiteralPath .\vertigo-ca.crt).Hash`.
   Copia la CA verificada al lado del ejecutable.
3. Abre el engranaje en bienvenida, introduce la IP o el DNS y el puerto que te dio el administrador y
   selecciona **Comprobar conexión** y después **Guardar ajustes**. Inicia sesión cuando aparezca el servidor activo.
   **Cancelar** y Escape descartan las ediciones pendientes. El idioma se puede guardar sin conexión.

El paquete contiene .NET y los recursos de Avalonia. Mantén juntos los archivos al moverlo. Si macOS
Gatekeeper o Windows SmartScreen/Defender bloquean el ejecutable, confirma el origen con el administrador y
usa únicamente la excepción individual que permita la política del equipo. Las preferencias se guardan
en el directorio de datos de aplicación de tu cuenta.
