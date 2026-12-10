# Design: HU-79 Declarar un conflicto de interés como Coordinador o Dirección

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/conflictos-de-interes/spec.md` (requisitos). Usa `Ascenso.Administracion` (HU-73, PR #30) y el servicio de autorización de la HU-77 (PR #34), todavía no mergeados en develop. El Área 2 ya implementó la declaración del comité (HU-17) dentro de `Ascenso.Evaluacion`.

Modelo de referencia:
- `docs/ddd/area-7/08-agregado-conflicto-de-interes.md` (agregados `ConflictoDeInteres` y `ResponsableAlterno`).
- `09-servicio-de-autorizacion.md` (conflicto como fuera de alcance), `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
- Nota de la HU: el conflicto es entre personas, no entre una persona y una postulación; por eso sigue vigente en los ciclos siguientes.

## Goals / Non-Goals

**Goals:**
- `ConflictoDeInteres` inmutable entre `UsuarioId` (declarante) y `PersonaId` (postulante).
- Exclusión inmediata vía el servicio de autorización y aviso a la Dirección.
- `ResponsableAlterno` por postulante y programa.

**Non-Goals:**
- La declaración del comité (HU-17, Área 2) y la anulación de sus evaluaciones.

## Decisions

### 1. `ConflictoDeInteres`
- Fábrica `Declarar(declarante, postulante, causa, explicacion, ahora)`; `Causa` es un enum cerrado; `Explicacion` no vacía. Evento `ConflictoDeInteresDeclarado`.
- Sin métodos de edición ni retiro (CA-79.3); la API no expone `DELETE` ni `PUT`.
- Índice único `(DeclaranteId, PersonaId)`: un duplicado responde que ya existe (FA-4).
- Ligado a la persona, no a la postulación, así que aplica a ciclos futuros (CA-79.5).

### 2. Exclusión
`ConflictoDeInteresDeclarado` invalida la caché del servicio de autorización; desde la siguiente operación el postulante queda fuera del alcance del declarante (CA-79.1). Las bandejas de las otras áreas filtran con el mismo contexto de autorización.

### 3. Decisiones en curso
El evento sale por outbox con la hora de la declaración; cada área descarta los borradores del declarante sobre ese postulante y marca en su bitácora lo confirmado antes de esa hora (FA-1).

### 4. Responsable alterno
- `ResponsableAlterno(postulante, programa, responsable)`: lo asigna la Dirección (`ResponsableReasignado`).
- Sin otro Coordinador en el programa, el alterno por defecto es la Dirección (FA-3).
- Si declara un usuario de Dirección, el alterno es otro usuario de Dirección Activo; si no hay, la decisión queda pendiente y se informa (FA-2).

### 5. Búsqueda sin expediente
`BuscarPostulanteParaDeclarar(texto)` devuelve solo nombre, cédula y programa desde el Área 1, sin pasar por el permiso de ver expedientes.

### 6. Registro con el comité
La HU-17 guarda los conflictos del comité en `Ascenso.Evaluacion`. Para que el control de acceso los aplique igual, el Área 2 publica su `ConflictoDeInteresDeclarado` y el servicio de autorización lo incorpora a su contexto (FA-5).

## Risks / Trade-offs

- [Dos registros de conflictos (Área 2 y Área 7)] → Mitigación: el servicio de autorización consolida ambos por eventos; alternativa a decidir: un único registro en el Área 7.

## Open Questions

- Unificar los conflictos del comité (HU-17) y del personal (HU-79) en un solo registro o mantener ambos consolidados por eventos.
