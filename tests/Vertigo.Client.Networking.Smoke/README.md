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
