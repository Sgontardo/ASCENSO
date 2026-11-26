# Proposal: HU-65 Hacer una consulta a la Fundación

## Why

Hoy un postulante o becario con una duda sobre su postulación o su beca depende del correo, sin saber si alguien lo leyó ni poder ver el historial. RF-32 pide un canal de consultas dentro de la plataforma, ligado al expediente de la persona y con respuesta casi al instante. Esta HU cubre el lado del solicitante; la HU-66 cubre la bandeja y las respuestas del Coordinador.

## What Changes

- El Postulante o Becario abre una **consulta** desde su postulación o su beca, con asunto, mensaje y un archivo adjunto opcional (guardado en Firebase). La consulta queda **Abierta**, ligada a esa postulación o beca y a su programa, y se registra `ConsultaAbierta` (CA-65.1).
- Solo puede abrir consultas sobre expedientes propios (CA-65.5).
- El mensaje aparece de inmediato en su conversación y en la bandeja del Coordinador del programa, sin recargar la página (CA-65.2), y el Coordinador recibe una notificación de consulta nueva.
- Cuando el Coordinador responde (HU-66), la respuesta aparece al instante y el solicitante recibe una notificación.
- En una consulta **Respondida**, el solicitante puede escribir otro mensaje y la consulta vuelve a Abierta (FA-1, CA-65.3).
- El solicitante puede marcarla como resuelta; queda **Cerrada** y se registra `ConsultaCerrada` (FA-2). Una consulta Cerrada no admite mensajes y el sistema ofrece abrir una nueva sobre el mismo expediente (FA-3, CA-65.4).
- Sin conexión, el mensaje queda como "enviando" y se envía al recuperarla, sin perder lo escrito ni duplicarlo (FA-4).
- Un mensaje vacío no se envía (FA-5).

## Capabilities

### New Capabilities

- `consultas`: consultas de postulantes y becarios ligadas a su expediente, con su conversación, estados y seguimiento (Área 6, BC Comunicaciones). Esta HU agrega el lado del solicitante; la HU-66 agregará la bandeja y las respuestas del Coordinador a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-32 (consultas).
  - HU-65: CA-65.1 a CA-65.5 y FA-1 a FA-5.
  - Reglas RN-03 (bitácora), RN-13 (archivos en Firebase), RD-01 (formatos de archivo); RNF de actualizaciones en tiempo real.
  - Bitácora: `ConsultaAbierta`, `ConsultaCerrada`.
- **Microservicios:**
  - `Ascenso.Comunicaciones` (**modificado**; lo crea la HU-62). Cambios en el dominio:
    - Agregado `Consulta` con la entidad `Mensaje`.
    - Value objects `Participante`, `ReferenciaDeExpediente` y `Asunto`.
  - Postulaciones (Área 1) y Becas (Áreas 3 a 5): se consulta que el expediente exista y sea del solicitante.
  - Identidad y Acceso (Área 7): identidad y rol del solicitante desde el JWT.
- **Documentación de referencia:** `docs/ddd/area-6/08-agregado-consulta.md`, `13-value-objects.md`, `14-servicios-fabricas-y-repositorios.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
