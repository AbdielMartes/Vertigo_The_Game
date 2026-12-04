# Visualizador local de bitácoras

Abre `index.html` directamente en el navegador. Selecciona uno o más archivos JSONL de
`Technical/technical-*.jsonl` y `Security/security-*.jsonl`. El servidor usa el directorio
`Logging:Directory`. Si no está configurado, usa `Vertigo/Server/Logs` bajo
`LocalApplicationData` del usuario que ejecuta el host.

El filtro de origen distingue eventos técnicos, de seguridad y de transporte. La búsqueda
incluye el identificador del evento, el mensaje y `CorrelationId` o `ConnectionId` cuando
existen. Expande un evento para ver sus propiedades. El visor muestra los 5,000 eventos
más recientes y cuenta las líneas ilegibles, incluida una última línea parcial.

El cliente emite los eventos `Vertigo-Client` mediante EventSource. Para visualizarlos,
abre una exportación JSONL con `Timestamp` o `TimeStamp`, `Level`, `EventId`,
`EventName` y `Payload` como objeto de propiedades nombradas. Incluye
`ProviderName: Vertigo-Client` cuando el identificador de evento no esté disponible.
Las operaciones `ApplyMatchUpdate` y `Validate` con el evento 3105 aparecen como
fallos locales. El visor lee archivos seleccionados y no recopila eventos del proceso.
