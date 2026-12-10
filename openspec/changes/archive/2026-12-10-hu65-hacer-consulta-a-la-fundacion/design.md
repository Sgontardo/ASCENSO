# Design: HU-65 Hacer una consulta a la Fundación

> **Microservicio:** `Ascenso.Comunicaciones` (`src/Comunicaciones`, contexto Comunicaciones). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/consultas/spec.md` (requisitos). Usa el microservicio `Ascenso.Comunicaciones`, su tiempo real y sus notificaciones de la HU-62 (PR #19).

Modelo de referencia:
- `docs/ddd/area-6/08-agregado-consulta.md` (agregado `Consulta`, entidad `Mensaje`, estados y eventos).
- `13-value-objects.md` (`Participante`, `ReferenciaDeExpediente`, `Asunto`) y `19-arquitectura-hexagonal-y-antipatrones.md` (WebSocket con SignalR, Firebase detrás de `IAlmacenDeArchivos`).

Restricciones:
- Los expedientes son de otras áreas: la pertenencia se verifica con un puerto de consulta, no leyendo sus tablas.

## Goals / Non-Goals

**Goals:**
- Agregado `Consulta` con sus estados y reglas, probado sin base de datos.
- Abrir, escribir y cerrar consultas desde el lado del solicitante, con tiempo real y adjuntos.
- Envío idempotente de mensajes tras una reconexión.

**Non-Goals:**
- Bandeja del Coordinador, responder, derivar y consulta sin respuesta (HU-66).
- Pantallas de Next.js.

## Decisions

### 1. Agregado `Consulta`
- Fábrica `Abrir(solicitante, expediente, asunto, texto, adjunto?, ahora)` → Abierta con el primer mensaje; evento `ConsultaAbierta`.
- `EscribirComoSolicitante(texto, adjunto?, idCliente, ahora)`: en Respondida vuelve a Abierta (FA-1); en Cerrada falla con `Consulta.Cerrada` (FA-3).
- `CerrarPorSolicitante(ahora)` → Cerrada; evento `ConsultaCerrada`.
- `Asunto` de 3 a 120 caracteres; `Texto` de 1 a 4.000 caracteres sin contar espacios al inicio y al final (FA-5).

**Patrones:** Aggregate, Factory Method, Value Object, State.

### 2. Pertenencia del expediente
Puerto `IConsultaDeExpedientes` (Cliente/Proveedor con las Áreas 1 y 3 a 5) que responde si una postulación o beca pertenece a la persona y a qué programa. Un expediente ajeno responde 404 (CA-65.5).

### 3. Tiempo real (SignalR)
Hub `ConsultasHub` con un grupo por consulta y otro por bandeja de programa. Al agregar un mensaje se empuja a ambos grupos (CA-65.2). Autenticación con el JWT de Keycloak.

### 4. Reconexión sin duplicados
Cada mensaje lleva un `IdCliente` (Guid generado por el navegador). Índice único `(ConsultaId, IdCliente)`: reenviar el mismo mensaje no lo duplica (FA-4).

### 5. Adjuntos
`IAlmacenDeArchivos` (Firebase). Solo PDF, JPG o PNG (RD-01), con tamaño máximo configurable.

### 6. Notificaciones y bitácora
Consulta nueva → notificación al Coordinador del programa; respuesta → notificación al solicitante (HU-62). `ConsultaAbierta` y `ConsultaCerrada` se escriben en la bitácora local en la misma transacción.

## Risks / Trade-offs

- [Contratos de expedientes con otras áreas] → Mitigación: puerto con un adaptador provisional mientras se acuerda la API.

## Open Questions

- Tamaño máximo del adjunto (propuesta: 10 MB, igual que los documentos del Área 1).
