# Vértigo en LAN para jugadores

1. Pide al administrador el paquete de tu equipo y la IP o el nombre del servidor. Usa `win-x64`
   en Windows Intel o AMD de 64 bits, `win-arm64` en Windows ARM64, `osx-arm64` en un Mac con
   Apple Silicon y `osx-x64` en un Mac Intel. En Windows consulta **Configuración → Sistema →
   Acerca de → Tipo de sistema**. En macOS consulta **Acerca de este Mac**.
2. Extrae la carpeta completa. El administrador debe incluir `vertigo-ca.crt` junto al ejecutable
   y confirmar su huella SHA-256 X.509 por otro canal autenticado. Usa el paquete de tu administrador
   y conserva todos sus archivos juntos.
3. En Windows, abre `Vertigo.Client.UI.exe`. En macOS, abre Terminal en la carpeta extraída y
   ejecuta `./Vertigo.Client.UI`. Si la extracción perdió el permiso de ejecución, usa
   `chmod u+x Vertigo.Client.UI`. Si Gatekeeper, Defender o SmartScreen bloquean el archivo,
   pide al administrador verificar la procedencia y sigue la política del equipo.
4. Abre el engranaje de bienvenida. Escribe la IP o el DNS y el puerto que te dieron, por defecto
   `8081`. Selecciona **Comprobar conexión** y luego **Guardar ajustes**. Cuando aparezca el servidor
   activo, inicia sesión, registra una cuenta o entra como invitado. Vértigo comprueba el destino guardado
   al reiniciar. En **General** puedes guardar solo el idioma. **Cancelar** o Escape descartan la edición.

El jugador solo necesita la carpeta autocontenida. La base de datos y el PFX del servidor los gestiona
el administrador.

## Si no conecta

- Confirma que estás en la red privada acordada y usa la IP facilitada por el administrador. Dos
  dispositivos en una red Wi-Fi de invitados pueden estar aislados entre sí.
- Comprueba puerto y destino. Si funciona con la IP y falla con el nombre, comunica la diferencia
  al administrador para revisar DNS.
- Para un aviso de certificado o identidad, pide verificar la CA y la huella acordadas. Mantén el
  certificado y las protecciones del sistema.
- Si ya estabas jugando y pierdes la conexión, vuelve a la red autorizada y usa la acción de
  reconexión. Para cambiar de servidor intencionadamente, cierra sesión primero y configura el
  nuevo destino. Si la comprobación falla, se conserva el destino anterior.

[Plataformas de Avalonia](https://docs.avaloniaui.net/docs/supported-platforms) ·
[Gatekeeper](https://support.apple.com/en-us/102445) ·
[SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation)
