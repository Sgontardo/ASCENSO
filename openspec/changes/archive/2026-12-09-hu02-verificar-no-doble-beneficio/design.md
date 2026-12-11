# Design: HU-02 Verificar el no doble beneficio al iniciar una postulación

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Depende de HU-01 (perfil y servicio `Ascenso.Postulaciones`) y la usa HU-05 en su paso 2.

Modelo de referencia:
- `docs/ddd/area-1/10-consulta-de-becas-vigentes.md` (Reglas A y B, estados que cuentan como vigentes).
- `12-servicios-fabricas-y-repositorios.md` (`PoliticaDobleBeneficio`, puerto `BecasVigentesPort`), `13-eventos-de-dominio.md` y la decisión D-10 (el historial se consulta por puerto, sin copia local).
- Decisiones transversales D-A1-01 a D-A1-10 (HU-01).

## Goals / Non-Goals

**Goals:**
- Política pura `PoliticaDobleBeneficio` con las Reglas A y B, probada sin infraestructura.
- Servicio de aplicación `VerificadorDeDobleBeneficio` que reúne los datos, aplica la política y registra el bloqueo.
- Consulta previa expuesta al frontend para mostrar el motivo antes de crear la postulación.

**Non-Goals:**
- Crear la postulación (HU-05).
- Volver a verificar la Regla B al emitir y aceptar la oferta (Área 3).
- Mantener una copia local del historial de becas (D-10).

## Decisions

### 1. Política `PoliticaDobleBeneficio`

```
Evaluar(becasVigentes, destino) -> ResultadoDobleBeneficio
  destino = { ProgramaId, PeriodoAcademico, Cobertura (Completa | Parcial), PermiteAcumulacion }
  ResultadoDobleBeneficio = Permitido | PermitidoConAcumulacion(becaId) | Bloqueado(regla, becaId)
```

- Filtra antes por RD-05: solo Otorgada, Activa, Suspendida y Renovada.
- Evalúa primero la Regla B (cualquier periodo, RD-106) y después la Regla A (mismo periodo). Si se violan ambas, el resultado es la Regla B (RD-108).
- Función pura del dominio, sin puertos: se prueba con tablas de casos.

**Patrones:** Specification / Policy, Value Object para el resultado.
**Alternativa descartada:** verificar la regla en el Área 5. Se descarta porque la regla depende del programa destino y de la acumulación, que son del proceso de postulación.

### 2. Puertos

| Puerto | Área | Operación |
|---|---|---|
| `IHistorialDeBecas` | 3 (proyección HU-39 de becas del Área 5 y ofertas emitidas) | `POST /api/programas/beneficios-para-postular` recibe la identificación normalizada en el cuerpo. Devuelve el ID de la beca u oferta, el programa, el ID de periodo, la cobertura y el estado. |
| `IProgramas` | 3 | `GET /api/programas/{programaId}/configuracion-para-postular` devuelve cobertura, acumulación y estado. |
| `ICiclosLectura` | 1 (HU-03) | Lee el programa, el ID y código de periodo y la ventana. Antes de integrar el lector de HU-03, producción devuelve 503. |

Los adaptadores HTTP reutilizan el cliente de servicio de Keycloak con rol `Integracion`. Cada llamada tiene un tiempo de espera de tres segundos. Una respuesta ausente o inválida devuelve `DobleBeneficio.VerificacionNoDisponible` (503, RD-107).

### 3. Servicio `VerificadorDeDobleBeneficio`

- Carga el perfil (identificación) y el ciclo (programa y periodo), consulta los puertos, aplica la política.
- `Verificar(postulanteId, cicloId, registrarBloqueo)`. Si el resultado es `Bloqueado` y `registrarBloqueo` es verdadero (llamada desde `IniciarPostulacion`), escribe `PostulacionBloqueadaPorDobleBeneficio` en la bitácora en su propia transacción (no hay agregado que guardar) y devuelve `DobleBeneficio.Bloqueado` (422) con el mensaje y la beca causante.
- Lo usa `IniciarPostulacion` (HU-05) y la consulta `VerificarElegibilidadParaPostular`.

### 4. Endpoint

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /ciclos/{cicloId}/verificacion-doble-beneficio` | `Postulante` | 200 `{ permitido, conAcumulacion, becaAcumulada? }`, 422 `DobleBeneficio.Bloqueado` con regla, periodo y programa, 503 |

La consulta no deja bitácora; el bloqueo se registra cuando se intenta crear la postulación (HU-05), para no registrar un intento por cada vez que el postulante abre la convocatoria.

## Risks / Trade-offs

- Programas combina las ofertas emitidas que siguen dentro de su plazo con las becas vigentes de la proyección HU-39.
- La vigencia de las becas en HU-39 depende de los eventos del Área 5. Queda pendiente verificar ese recorrido con los servicios conectados.
- [Entre la verificación y el otorgamiento se recibe otra beca] → Mitigación: el Área 3 repite la Regla B al emitir y aceptar la oferta.

## Migration Plan

Sin cambios de esquema; solo nuevas entradas de bitácora.

## Open Questions

- La decisión de la Regla B usa la vigencia que informa Programas en el momento de la consulta, según RD-05 y RD-106. Una cobertura completa que sigue vigente bloquea incluso si su periodo difiere del ciclo destino. Si el cliente requiere comparar intervalos de fechas además del estado, deberá acordarse un cambio de regla y del contrato de beneficios con Programas y Gestión de Becas.

- Si el Área 5 expone la consulta por identificación o por `PersonaId`; se asume identificación normalizada (RD-102).
