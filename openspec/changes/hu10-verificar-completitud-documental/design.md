# Design: HU-10 Verificar automáticamente la completitud documental

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Cierra la verificación iniciada en HU-07 y entrega las postulaciones al Área 2.

Modelo de referencia:
- `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md` (proceso de completitud, flag `subsanacionProcesada`).
- `12-servicios-fabricas-y-repositorios.md` (`PoliticaCompletitudDocumental`), `08-agregado-postulacion.md` (invariante 11), `03-bounded-context-y-context-map.md` y las decisiones D-02, D-04 y D-08.
- Contrato consumido por el Área 2 (`src/Evaluacion`, adaptadores `AREA1_POSTULACIONES_URL` y `AREA1_EXPEDIENTES_URL`).

## Goals / Non-Goals

**Goals:**
- Política pura `PoliticaCompletitudDocumental` (D-04: no hay agregado de verificación).
- Caso de uso `ResolverCompletitud(postulacionId)` y trabajo de Hangfire.
- Endpoints internos con el contrato que ya usa el Área 2.

**Non-Goals:**
- Verificar promedio, ingreso u otro criterio (D-02).
- Anular un No elegible (HU-11).

## Decisions

### 1. `PoliticaCompletitudDocumental`

```
Evaluar(documentosRequeridos, documentosDeLaPostulacion) -> Completa(sinRevisar[]) | Incompleta(faltantes[])
  obligatorio presente = versión vigente en Cargado o Aprobado
  faltante            = sin versión o versión vigente Rechazada
```

La misma política responde "obligatorios cargados" al enviar (HU-05) con la regla de presencia.

**Patrones:** Specification / Policy, Value Object (`MotivoNoElegible { Motivo, Documentos[] }`).

### 2. Disparo y procesamiento

- Trabajo recurrente `ResolverCompletitudVencida` cada minuto:
  - ciclos Cerrados con `CierreProcesado = true`, `LimiteSubsanacion <= ahora` y `SubsanacionProcesada = false`: resuelve sus postulaciones En verificación sin fecha propia y, al final, marca el flag y publica `CompletitudDelCicloResuelta` (resumen);
  - postulaciones En verificación con `FechaLimitePropia <= ahora` (RD-130): resuelve cada una sin resumen de ciclo.
- Una transacción por postulación con `SELECT … FOR UPDATE` (serializa con el retiro de HU-13) e idempotencia por estado, como en HU-07.
- `Postulacion.ResolverCompletitud(politica, ahora)` exige `EnVerificacion` y fecha límite vigente vencida; emite `PostulacionEnEvaluacion` o `PostulacionNoElegible`.

### 3. Eventos

| Evento | Datos |
|---|---|
| `PostulacionEnEvaluacion` | postulacionId, cicloId, programaId, personaId, documentosSinRevisar[] |
| `PostulacionNoElegible` | postulacionId, cicloId, programaId, personaId, motivo, documentos[] |
| `CompletitudDelCicloResuelta` | cicloId, programaId, coordinadorId, totalEnEvaluacion, totalNoElegible, documentosSinRevisar[] |

### 4. Contrato con el Área 2

| Método y ruta | Política | Respuesta |
|---|---|---|
| `GET /ciclos/{cicloId}/postulaciones?estado=EnEvaluacion` | `ServicioInterno` | 200 `[{ Id, PostulanteId, CicloId, ProgramaId, NombreDelPostulante, RecibidaEn, Universidad, Carrera }]` |
| `GET /postulaciones/{id}/expediente` | `ServicioInterno` | 200 `{ Datos: [{ Nombre, Valor }], Documentos: [{ Nombre, Tipo, Enlace }] }`; 404 si no está En evaluación |

- El filtro por estado es obligatorio en el servidor: solo se acepta `EnEvaluacion` para el Área 2 (invariante 11).
- `Datos` sale de la `CopiaPerfil` (RD-03), incluidos los datos socioeconómicos que el comité necesita (RD-103); `Enlace` es una URL firmada de 5 minutos (RD-123).
- La política `ExpedientesDeEvaluacion` requiere el rol `ServicioInterno` y el cliente autorizado del token. Evaluación obtiene el token con credenciales de servicio.
- El perfil actual no contiene un nombre. `NombreDelPostulante` usa el tipo y número de identificación de la copia del perfil.

**Patrones:** Open Host Service / Published Language hacia el Área 2.

## Risks / Trade-offs

- [El Área 2 consulta antes de terminar el proceso] → Mitigación: el Área 2 reacciona a `PostulacionEnEvaluacion` y a `CompletitudDelCicloResuelta`; la lista es consistente por postulación.
- [Coordinador que no revisó nada] → Mitigación: FA-2 avisa los documentos sin revisión en el resumen.

## Migration Plan

- Columnas `subsanacion_procesada` en `ciclos` y `motivo_no_elegible` (jsonb) en `postulaciones`. Se reutiliza `fecha_limite_propia` y se agregan índices para ciclos pendientes y postulaciones con plazo propio.

## Open Questions

- Punto abierto 1 del modelo: si el cliente confirma que RF-04 se limita a la completitud documental.
