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
| `IHistorialDeBecas` | 5 (becas) y 3 (ofertas Otorgadas) | `BecasPorIdentificacion(identificacion) -> [{ BecaId, ProgramaId, NombrePrograma, Periodo, Cobertura, Estado }]` |
| `IProgramas` | 3 | `Programa(programaId) -> { Cobertura, PermiteAcumulacion, Estado, ... }` |

Adaptadores HTTP con tiempo de espera corto (3 s) y sin reintentos dentro de la solicitud; cualquier falla devuelve `DobleBeneficio.VerificacionNoDisponible` (503, RD-107).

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

- [Becas Otorgadas que todavía son ofertas del Área 3 y no becas del Área 5] → Mitigación: el adaptador consulta ambos orígenes y une los resultados por identificación.
- [Falla cerrada impide postular si el Área 5 está caída] → Mitigación: mensaje claro con reintento; monitoreo del tiempo de respuesta del puerto.
- [Entre la verificación y el otorgamiento se recibe otra beca] → Mitigación: el Área 3 repite la Regla B al emitir y aceptar la oferta.

## Migration Plan

Sin cambios de esquema; solo nuevas entradas de bitácora.

## Open Questions

- Confirmar con el cliente cuáles estados de beca bloquean en cada regla y si dos coberturas completas sin vigencia simultánea bloquean. El PRD usa «activa» y «simultáneas»; RD-05 y RD-106 son supuestos por confirmar con Programas y Becas.

- Si el Área 5 expone la consulta por identificación o por `PersonaId`; se asume identificación normalizada (RD-102).
