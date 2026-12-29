## ADDED Requirements

### Requirement: Reserva remota antes de confirmar otorgamiento

Gestión de la Beca MUST confirmar una oferta solo después de verificar la reserva efectiva de Programas. Debe recuperar los intentos interrumpidos sin crear reservas duplicadas.

#### Scenario: La respuesta se pierde después de confirmar la reserva

- **WHEN** la llamada vence y el proceso desconoce si Programas reservó
- **THEN** recupera el resultado con la identidad de la operación original antes de confirmar o compensar

#### Scenario: Confirmación local fallida con reserva efectiva

- **WHEN** existe reserva efectiva y la oferta no se confirmó localmente
- **THEN** Gestion de la Beca reintenta la liberación con una identidad de compensación estable sin publicar la emisión

### Requirement: Conmutación de Otorgamiento con identidades persistidas

El sistema MUST preservar oferta, beca, compromiso, reserva, estado e historial durante una conmutación ensayada y mantener un único escritor por operación.

#### Scenario: Comparación previa al corte

- **WHEN** se importan los datos al ensayo de traslado
- **THEN** concuerdan los identificadores, estados, referencias y saldos antes de habilitar el nuevo escritor

#### Scenario: Reversión del ensayo

- **WHEN** se revierte el corte tras una escritura en Gestión de la Beca
- **THEN** se reconcilian los cambios y se reanuda Programas solo después de verificar el estado y los movimientos emitidos

### Requirement: Emisión pública independiente del ensayo

Gestión MUST conservar la identidad de la reserva y el rol del emisor al recuperar una carta y entregar el evento de emisión al receptor de la bandeja.

#### Scenario: Fallo al guardar el PDF

- **WHEN** Programas reservó y la escritura del PDF de Gestión falla temporalmente
- **THEN** Gestión recupera la misma operación sin repetir la reserva ni publicar antes de guardar la carta

#### Scenario: Reentrega a la bandeja de Programas

- **WHEN** el cliente autorizado de Gestión entrega dos veces la misma oferta con Programas pausado
- **THEN** Programas marca la selección atendida y encola el mismo evento una sola vez para Evaluación y Postulaciones

#### Scenario: Compensación de archivos

- **WHEN** Gestión compensa una emisión con el escritor anterior pausado
- **THEN** la operación de borrado solo alcanza la referencia de Gestión y conserva la carta histórica del mismo identificador
