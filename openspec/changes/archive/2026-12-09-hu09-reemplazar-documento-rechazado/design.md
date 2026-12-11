# Design: HU-09 Reemplazar un documento rechazado

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Reutiliza la carga de HU-06 y cierra el ciclo de rechazo de HU-08.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos, invariante 6).
- `09-procesos-programados-y-verificacion-documental.md` (plazo de subsanación), `13-eventos-de-dominio.md` y las decisiones D-06 y D-08.

## Goals / Non-Goals

**Goals:**
- Método `SubsanarDocumento` con las precondiciones de la subsanación.
- Reutilizar el flujo de subida de HU-06 (validar → subir → transacción).

**Non-Goals:**
- Volver a revisar la versión nueva (HU-08) y la completitud (HU-10).

## Decisions

### 1. `SubsanarDocumento`

- `Postulacion.SubsanarDocumento(tipo, referencia, ahora)` exige estado `EnVerificacion` y `ahora < FechaLimiteVigente`. Acepta una versión vigente `Rechazado` o un obligatorio sin versión durante una reapertura.
- Crea `VersionDocumento(n + 1, Cargado)` y emite `DocumentoReemplazado` si hubo versión anterior. Para la primera carga emite `DocumentoCargado` con la referencia al Coordinador para el aviso.
- El caso de uso `SubsanarDocumento` sigue el mismo orden de HU-06 (RD-122) con el mismo `ValidadorArchivo` y `IAlmacenDeArchivos`.
- Se mantiene separado de `ReemplazarDocumento` (HU-06) porque sus precondiciones son distintas; ambos comparten `AgregarVersion` privado.

**Patrones:** Aggregate, Template Method (flujo de subida compartido).

| Error | HTTP |
|---|---|
| `Subsanacion.PlazoVencido` | 422 |
| `Subsanacion.DocumentoNoRechazado` | 422 |
| `Documento.FormatoNoPermitido`, `Documento.TamanoExcedido` | 400 |

### 2. Notificación al Coordinador

`DocumentoReemplazado` con `eraRechazado = true` lleva `coordinadorId` y `programaId`; Comunicaciones lo usa para "documento subsanado por revisar" y para cumplir el plazo de subsanación (HU-63).

### 3. Endpoint

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /postulaciones/{id}/documentos/{tipo}/subsanacion` (multipart) | `Postulante` (dueño) | 201 versión nueva; 400; 404 ajena; 409 concurrencia; 422; 503 |

## Risks / Trade-offs

- [Subida justo antes del vencimiento] → Mitigación: la hora que cuenta es la del servidor al iniciar la transacción, después de subir el archivo; se recomienda a la interfaz advertir cuando falten menos de 10 minutos.
- [Revisión y reemplazo simultáneos] → Mitigación: bloqueo de fila compartido con HU-08 y nueva comprobación de la versión vigente. Un cambio concurrente de versión devuelve 409.

## Migration Plan

Sin cambios de esquema.

## Open Questions

- Si el archivo subido antes del vencimiento pero confirmado unos segundos después debe aceptarse; se asume que no (RN-14).
