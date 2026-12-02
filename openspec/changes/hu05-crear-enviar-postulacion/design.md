# Design: HU-05 Crear y enviar una postulación dentro de la ventana

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Usa el perfil (HU-01), la verificación de doble beneficio (HU-02) y el ciclo (HU-03); la carga de documentos es HU-06.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (agregado `Postulacion`, etapas en preparación y sin efecto, invariantes 1 a 4).
- `11-value-objects.md` (`NumeroPostulacion`, `CopiaPerfil`), `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md` y las decisiones D-01 y D-03.

## Goals / Non-Goals

**Goals:**
- Agregado `Postulacion` con la fábrica `Iniciar`, `Enviar` y el historial `CambioDeEstado`.
- Invariante RD-02 respaldada por un índice único parcial.
- Numeración secuencial sin huecos visibles por concurrencia.
- Eventos `PostulacionIniciada` y `PostulacionRecibida` por outbox.

**Non-Goals:**
- Validar y almacenar archivos (HU-06).
- Dejar sin efecto las no enviadas al cierre (HU-07).
- Enviar el correo (Comunicaciones, Área 6).

## Decisions

### 1. Agregado `Postulacion`

- Identidad `PostulacionId` (Guid); `PostulanteId`, `CicloId`, `ProgramaId`, `Estado` (`EnPreparacion`, `SinEfecto`, `Recibida`, `EnVerificacion`, `EnEvaluacion`, `NoElegible`, `Otorgada`, `Rechazada`, `Retirada`), `Acumulacion?` (beca con la que se acumula), `Numero?`, `RecibidaEn?`, `CopiaPerfil?`, `Documentos`, `CambiosDeEstado`.
- `Postulacion.Iniciar(postulante, ciclo, resultadoDobleBeneficio, ahora)`: exige `ciclo.AdmiteEnvio(ahora)` y elegibilidad; crea un `DocumentoPostulacion` por cada documento requerido del ciclo (sin versiones).
- `Enviar(ciclo, perfil, numero, ahora)`: exige `EnPreparacion`, ventana (RD-113), `PoliticaCompletitudDocumental.ObligatoriosCargados` y elegibilidad (RD-118); fija `Numero`, `RecibidaEn`, `CopiaPerfil` y agrega `CambioDeEstado(—, Recibida, ahora, actor)`.
- La máquina de estados vive en `EstadoPostulacion` con una tabla de transiciones permitidas; cualquier otra devuelve `Postulacion.TransicionNoPermitida` (RN-26).
- `CopiaPerfil` es un value object inmutable con identificación, contacto, universidad, carrera, periodo, condición académica y datos socioeconómicos (estos cifrados como en el perfil).

**Patrones:** Aggregate, State, Factory Method, Memento/Snapshot (`CopiaPerfil`), Specification (`PoliticaCompletitudDocumental`).
**Alternativa descartada:** crear la postulación directamente Recibida en un solo paso. Se descarta porque los documentos se cargan antes del envío y FA-6 exige conservar el avance.

### 2. Una postulación vigente por ciclo (RD-02, RD-116)

Índice único parcial `ux_postulaciones_vigente ON postulaciones (postulante_id, ciclo_id) WHERE estado NOT IN ('Retirada', 'SinEfecto')`. La violación se traduce a `Postulacion.YaExisteEnElCiclo` (409) con el id de la existente (FA-2).

### 3. Número de postulación (RD-117)

- Un contador PostgreSQL por año se incrementa dentro de la transacción del envío. El año se toma en la zona horaria de Caracas. Formato `POS-2026-000123`.
- Si el envío se revierte, también se revierte el incremento. La base de datos garantiza la unicidad del número.

### 4. Concurrencia (RD-119)

- `EnviarPostulacion` carga la postulación con `SELECT … FOR UPDATE` para serializarse con el cierre del ciclo (HU-07) y el retiro (HU-13); además `xmin` para ediciones concurrentes de documentos.
- Si ya está Recibida, devuelve `Postulacion.YaRecibida` (422).

### 5. Eventos

| Evento | Datos (sin datos socioeconómicos) | Consumidores |
|---|---|---|
| `PostulacionIniciada` | postulacionId, cicloId, programaId, personaId, cierre del ciclo | Comunicaciones (plazo HU-63) |
| `PostulacionRecibida` | postulacionId, número, cicloId, programaId, personaId, nombre del programa, recibidaEn, documentos enviados, próximo paso, universidad, carrera | Comunicaciones (correo), Reportería |

`PostulacionIniciada` atiende la solicitud del Área 6 (`docs/ddd/area-6/15-eventos-de-dominio.md` §4); no es un evento de bitácora del PRD.

### 6. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /ciclos/{cicloId}/postulaciones` | `Postulante` | 201 en preparación; 409 ya existe (con id); 422 doble beneficio, fuera de ventana, no elegible, sin perfil; 503 |
| `GET /mis-postulaciones/{id}` | `Postulante` (dueño) | 200 con avance de obligatorios (detalle completo en HU-12) |
| `POST /postulaciones/{id}/envio` | `Postulante` (dueño) | 200 Recibida con número; 422 `FueraDeVentana`, `FaltanObligatorios` (lista), `YaRecibida`, `NoElegible`; 404 si no es suya |

## Risks / Trade-offs

- [Pico de envíos minutos antes del cierre] → Mitigación: transacción corta por postulación, sin llamadas externas (la revalidación de RD-118 usa la elegibilidad heredada guardada en el ciclo); notificación por outbox en segundo plano.
- [Un convenio vence durante la ventana] → Mitigación: la elegibilidad del ciclo es la heredada al publicar (HU-03); el Área 3 controla el convenio al otorgar.
- [Postulaciones en preparación abandonadas] → Mitigación: quedan sin efecto al cierre (HU-07).

## Migration Plan

- Tablas `postulaciones`, `postulacion_cambios_estado`, `postulacion_copias_perfil` y el índice único parcial.
- Documentos y versiones se crean aquí y se completan en HU-06.
- La página de postulación muestra el avance guardado y permite enviar. Las operaciones de carga y reemplazo quedan en HU-06.

## Open Questions

- Si el número de postulación debe reiniciar por año o ser global; se asume por año.
