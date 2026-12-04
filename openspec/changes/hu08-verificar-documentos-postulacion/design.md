# Design: HU-08 Verificar los documentos de una postulación

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Opera sobre las postulaciones En verificación de HU-07 y los documentos de HU-06.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariantes 7 y 8).
- `12-servicios-fabricas-y-repositorios.md` (`ConflictoInteresPort`), `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md` (coordinador aprueba mientras el postulante reemplaza) y la decisión D-09 (conflicto de interés como puerto externo).

## Goals / Non-Goals

**Goals:**
- `AprobarDocumento` y `RechazarDocumento` en el agregado con la fecha límite vigente.
- Bandeja de lectura con conteos.
- Exclusión por conflicto de interés con una proyección local.

**Non-Goals:**
- Reemplazo por el postulante (HU-09) y completitud al vencer (HU-10).
- Declarar conflictos (Área 7, HU-79; Área 2, HU-17).
- Reasignar la verificación a otra persona (punto abierto 3).

## Decisions

### 1. Comportamiento del agregado

- `AprobarDocumento(tipo, numeroVersion, coordinador, ahora)` y `RechazarDocumento(tipo, numeroVersion, motivo, coordinador, ahora)`.
- Precondiciones: estado `EnVerificacion`; `ahora < FechaLimiteVigente` (propia si existe, si no la del ciclo); `numeroVersion` es la vigente (RD-126); la versión está Cargada (RD-127).
- `MotivoRechazo` value object: recortado, 1 a 500 caracteres (RD-128).
- `DocumentacionVerificada` es una propiedad derivada (todos los obligatorios con versión vigente Aprobada); no es un estado.

**Patrones:** Aggregate, Value Object, Specification.

| Error | HTTP |
|---|---|
| `Documento.MotivoObligatorio` | 400 |
| `Postulacion.NoEnVerificacion` | 422 |
| `Verificacion.PlazoVencido` | 422 |
| `Documento.VersionDesactualizada`, `Documento.YaDecidido` | 409 / 422 |
| `Verificacion.ConflictoDeInteres` | 403 |

### 2. Conflicto de interés (D-09, D-A1-10)

- Proyección `conflictos_de_interes (declaranteId, personaId, desde)` alimentada por `ConflictoDeInteresDeclarado` de las Áreas 7 y 2. El consumidor HTTP registra el identificador del evento y la proyección en una transacción. Acepta los clientes internos configurados en `POSTULACIONES_CONFLICTOS_CLIENTES`.
- `IConflictosDeInteres.Existe(coordinadorId, postulanteId)` lee la proyección; la bandeja filtra con un `NOT EXISTS`.
- Se elige proyección y no consulta en línea porque la bandeja lista muchas postulaciones a la vez.

### 3. Concurrencia

La decisión usa el bloqueo de fila de la postulación que ya utiliza la carga documental. Comprueba la versión vigente bajo el bloqueo y devuelve 409 con su número si cambió. La recepción del conflicto y la revisión comparten un bloqueo transaccional por coordinador.

### 4. Eventos

| Evento | Datos |
|---|---|
| `DocumentoAprobado` | postulacionId, tipo, versión, coordinadorId, programaId, personaId |
| `DocumentoRechazado` | postulacionId, tipo, nombre del documento, versión, motivo, fechaLimiteSubsanacion, programaId, personaId |

`DocumentoRechazado` lleva la fecha límite, como pide el Área 6 (`docs/ddd/area-6/15-eventos-de-dominio.md` §4).

### 5. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /verificacion/ciclos` | `CoordinadorDelPrograma` | 200 ciclos a cargo del coordinador con postulaciones en verificación |
| `GET /ciclos/{cicloId}/verificacion` | `CoordinadorDelPrograma` | 200 bandeja |
| `GET /postulaciones/{id}/verificacion` | `CoordinadorDelPrograma` | 200 documentos e historial; 403 conflicto |
| `POST /postulaciones/{id}/documentos/{tipo}/versiones/{n}/aprobacion` | `CoordinadorDelPrograma` | 200, 403, 409, 422 |
| `POST /postulaciones/{id}/documentos/{tipo}/versiones/{n}/rechazo` | `CoordinadorDelPrograma` | 200, 400, 403, 409, 422 |

El rol Miembro del comité no cumple `CoordinadorDelPrograma` (CA-08.6).

## Risks / Trade-offs

- [Proyección de conflictos desactualizada unos segundos] → Mitigación: el comando vuelve a consultar la proyección dentro de la transacción; la ventana es mínima y el Área 7 marca en bitácora lo confirmado antes del conflicto.
- [Programa sin otro responsable cuando hay conflicto] → Mitigación: punto abierto 3; la HU-79 menciona la reasignación del responsable.

## Migration Plan

- Tabla `conflictos_de_interes`, columnas de revisión en `postulacion_versiones_documento` y fecha límite propia nullable en `postulaciones`.

## Open Questions

- Punto abierto 3 del modelo: quién verifica cuando el Coordinador tiene conflicto (¿el alterno del Área 3 o la Dirección?).
