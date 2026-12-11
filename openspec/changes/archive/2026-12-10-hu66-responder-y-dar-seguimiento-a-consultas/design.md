# Design: HU-66 Responder y dar seguimiento a las consultas

> **Microservicio:** `Ascenso.Comunicaciones` (`src/Comunicaciones`, contexto Comunicaciones). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/consultas/spec.md` (requisitos). Amplía el agregado `Consulta` de la HU-65 (PR #22) y usa las notificaciones y el tiempo real de la HU-62 (PR #19). Ninguna está mergeada todavía en develop.

Modelo de referencia:
- `docs/ddd/area-6/08-agregado-consulta.md` (métodos `Responder`, `Cerrar`, `DerivarA`).
- `07-agregado-plazo-y-politica-de-comunicacion.md` §1 (`TiempoMaximoSinRespuesta`) y `14-servicios-fabricas-y-repositorios.md` (`DetectorDeConsultasSinRespuesta`, `CalendarioDeDiasHabiles`).
- `docs/ddd/area-7/08-agregado-conflicto-de-interes.md` (responsable alterno).

## Goals / Non-Goals

**Goals:**
- Bandeja del Coordinador por alcance, con filtro por estado y tiempo real.
- Responder, cerrar y derivar al Administrador financiero.
- Detección de consultas sin respuesta en días hábiles.
- Exclusión del Coordinador con conflicto y envío al responsable alterno.

**Non-Goals:**
- El lado del solicitante (HU-65).
- Indicadores de consultas para la Dirección.

## Decisions

### 1. Métodos nuevos de `Consulta`
- `Responder(autor, texto, adjunto?, ahora)`: solo desde Abierta; pasa a Respondida; evento `ConsultaRespondida`.
- `CerrarPorCoordinador(autor, ahora)` → Cerrada; evento `ConsultaCerrada`.
- `DerivarA(RolInterno.AdministradorFinanciero)`: guarda `DerivadaA`; el Administrador financiero queda autorizado a responder esa consulta.

### 2. Bandeja (lado de lectura)
Consulta `BandejaDeConsultas(usuario, estado?)` con proyección por programa: estado, expediente, último mensaje y `UltimoMensajeDelSolicitanteEn`. El alcance sale del Área 7 (`IServicioDeAutorizacion`); las consultas de solicitantes con conflicto declarado se excluyen y se muestran al responsable alterno.

### 3. Consulta sin respuesta
Trabajo de Hangfire `DetectarConsultasSinRespuesta` cada hora hábil. `CalendarioDeDiasHabiles` cuenta de lunes a viernes con feriados configurables. Al superar `TiempoMaximoSinRespuesta`, marca la consulta y registra `ConsultaSinRespuestaDetectada`, que genera el aviso al Coordinador. Una consulta reabierta reinicia el contador.

### 4. Tiempo real
El hub `ConsultasHub` de la HU-65 empuja las consultas nuevas al grupo de la bandeja del programa y las respuestas al grupo de la consulta.

### 5. Bitácora
`ConsultaRespondida` y `ConsultaCerrada` se escriben en la bitácora local en la misma transacción.

## Risks / Trade-offs

- [Feriados no cargados] → Mitigación: tabla configurable; sin feriados, cuenta solo fines de semana.

## Open Questions

- Si el Administrador financiero también debe tener una bandeja propia para las consultas derivadas.
