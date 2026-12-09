## Context

`OfertaDeBeca` ya guarda `UniversidadId`. Al aceptar, el agregado genera `OfertaAceptada` y la aplicación registra el evento en el outbox dentro de la transacción que confirma la aceptación y vincula la reserva.

## Decisions

- Incluir `UniversidadId` de la oferta en el evento de dominio. El traductor existente proyecta su valor como `universidadId` en `contenido`, con el mismo sobre y los campos que usan los consumidores actuales.
- Conservar la transacción, la bitácora local y el despacho por outbox. `CompromisoAprobado` conserva su contrato y el `becaId` común. La ruta de aceptación conserva el JWT del postulante titular.
- Los mensajes ya persistidos conservan su contenido original. El tratamiento de esos mensajes, la traducción de `periodoAcademicoId` al código de calendario y el origen de `personaId` quedan para el acuerdo del consumidor.
