## Context

La aceptación de la oferta persiste el identificador de la beca y la condición de compromiso en Programas. Si la oferta exige compromiso, la misma transacción registra el agregado correspondiente.

## Decisions

- Consultar el requisito que quedó en la oferta aceptada, independientemente de la configuración actual del programa.
- Responder 404 si Programas carece de una oferta aceptada para la beca. Si la oferta exige compromiso, la respuesta es afirmativa solo con un compromiso aprobado.
- Mantener la consulta sin efectos de escritura. El Área 4 sigue verificando el estado de la beca y las demás condiciones de pago.
