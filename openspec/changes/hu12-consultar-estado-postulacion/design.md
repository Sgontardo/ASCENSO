# Design: HU-12 Consultar el estado de mi postulación

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Es una consulta sobre el agregado `Postulacion` y su historial `CambioDeEstado`; además incorpora los resultados finales de las Áreas 2 y 3.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (`CambioDeEstado`, transiciones a Otorgada y Rechazada).
- `14-casos-de-uso.md` y `03-bounded-context-y-context-map.md` (eventos que llegan de las Áreas 2 y 3).

## Goals / Non-Goals

**Goals:**
- Consultas `MisPostulaciones` y `DetalleDeMiPostulacion`.
- `PoliticaDeProximaAccion` pura.
- Consumidores de `PostulacionRechazada`, `PostulacionRechazadaPorDobleBeneficio` y `OfertaEmitida`.

**Non-Goals:**
- Mostrar datos de la evaluación (Área 2) o responder la oferta (Área 3).

## Decisions

### 1. Modelo de lectura

- `MisPostulaciones(postulanteId)` proyecta a `PostulacionResumenDto { Id, Numero?, Programa, Ciclo, Periodo, EstadoVisible, UltimoCambio }`.
- `DetalleDeMiPostulacion(postulanteId, id)` resuelve el perfil por `sub` y filtra por su `PostulanteId`; si no hay fila responde 404 (CA-12.5).
- `EstadoVisible` traduce el enum a los nombres del PRD; `EnPreparacion` y `SinEfecto` se muestran como "No enviada" (D-01).
- La línea de tiempo sale de `postulacion_cambios_estado`.
- Los DTO no tienen campos de evaluación; el servicio no los almacena (CA-12.4).

**Patrones:** CQRS (read model), DTO.

### 2. `PoliticaDeProximaAccion` (RD-135)

| Estado | Próxima acción |
|---|---|
| En preparación dentro de la ventana | "Completa y envía tu postulación antes del {cierre}" (con obligatorios faltantes) |
| Recibida | Ninguna: "Espera el cierre del ciclo" |
| En verificación con rechazados en plazo | "Reemplaza {documento} antes del {fecha límite vigente}" |
| En verificación reabierta, con obligatorios faltantes y en plazo | Cargar el documento antes de su fecha propia |
| En verificación sin acciones permitidas, Sin efecto | Ninguna |
| En evaluación, Rechazada, Retirada, No elegible | Ninguna |
| Otorgada | "Responde la oferta de beca" con enlace |

### 3. Resultados de otras áreas

- Se consumen `PostulacionRechazada` (Área 2), `PostulacionRechazadaPorDobleBeneficio` y `OfertaEmitida` (Área 3) con `eventos_procesados`. `OfertaEmitida` origina `PostulacionOtorgada` en el Área 1.
- `Postulacion.Rechazar(ocurridoEn)` y `Otorgar(ofertaId, ocurridoEn)` exigen `EnEvaluacion`; si no, el evento va a `eventos_ignorados` para soporte.
- El enlace a la oferta usa `/programas/mi-oferta/{ofertaId}`, la ruta de Área 3 del portal. `AREA3_OFERTAS_WEB_URL` permite configurar una base web alternativa.
- Los outboxes de Evaluación y Programas envían los resultados a `POST /integracion/eventos/resultados-postulacion` usando `AREA1_CICLOS_URL`. El receptor valida el cliente de servicio según el tipo de evento. Ver `POSTULACIONES_EVALUACION_CLIENT_ID` y `POSTULACIONES_PROGRAMAS_CLIENT_ID` en `.env.example`.
- La deduplicación, la validación de identidad del expediente, el historial, la bitácora y la actualización del estado comparten una transacción. La consulta del postulante muestra el resultado y la fecha sin copiar el contenido de una evaluación.

### 4. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /mis-postulaciones` | `Postulante` | 200 lista |
| `GET /mis-postulaciones/{id}` | `Postulante` | 200 detalle con etapas, documentos, motivo y próxima acción; 404 |

## Risks / Trade-offs

- [Retraso de los eventos de resultado] → Mitigación: la postulación sigue En evaluación hasta recibirlo; es correcto desde el punto de vista del postulante.

## Migration Plan

La migración agrega `eventos_ignorados`, `oferta_id` y `creada_en` en `postulaciones`. Para los borradores existentes recupera la fecha de `PostulacionIniciada` cuando está disponible en el outbox.

## Open Questions

- Validar las cuentas de servicio de los dos emisores en el entorno integrado.
