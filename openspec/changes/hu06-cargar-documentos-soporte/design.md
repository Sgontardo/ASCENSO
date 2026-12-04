# Design: HU-06 Cargar los documentos de soporte

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Los documentos son parte del agregado `Postulacion` (D-05) creado en HU-05; HU-08 y HU-09 los revisan y reemplazan.

Modelo de referencia:
- `docs/ddd/area-1/08-agregado-postulacion.md` (sección Documentos, invariantes 5 y 6).
- `11-value-objects.md` (`ReferenciaArchivo`, `TipoDocumento`), `12-servicios-fabricas-y-repositorios.md` (`ValidadorArchivo`, puerto `AlmacenArchivos`), `15-consistencia-y-concurrencia.md` (subida de archivo) y la decisión D-06 (las versiones nunca se borran).

## Goals / Non-Goals

**Goals:**
- `DocumentoPostulacion` con `VersionDocumento` 1..n y exactamente una vigente.
- `ValidadorArchivo` (formato por firma y tamaño configurable).
- Puerto `IAlmacenDeArchivos` con adaptador de Firebase Storage y adaptador en memoria para pruebas.
- Descarga por enlace firmado.

**Non-Goals:**
- Aprobar o rechazar documentos (HU-08) y la subsanación (HU-09).
- Antivirus: queda como punto abierto.

## Decisions

### 1. Modelo

- `DocumentoPostulacion { TipoDocumento, Obligatorio, Versiones }`; el estado del documento es el de su versión vigente (`Cargado`, `Aprobado`, `Rechazado`) o `SinCargar` si no tiene versiones.
- `VersionDocumento { Numero, ReferenciaArchivo { Ruta, NombreOriginal, TipoMime, Tamano, Sha256 }, CargadaEn, Estado, Revision? }`.
- Métodos de `Postulacion`: `CargarDocumento(tipo, referencia, ciclo, ahora)` y `ReemplazarDocumento(...)`, que exigen las condiciones de la invariante 6 (`ciclo.AdmiteEnvio(ahora)` en ambos estados; en Recibida solo reemplazo de un documento ya cargado).

**Patrones:** Aggregate (los documentos dentro de `Postulacion`, D-05), Value Object, Specification (`ValidadorArchivo`).

### 2. `ValidadorArchivo` (RD-01, RD-120)

- Lee los primeros bytes: `%PDF-` (PDF), `FF D8 FF` (JPG), `89 50 4E 47 0D 0A 1A 0A` (PNG). La extensión y el `Content-Type` deben coincidir con la firma.
- Tamaño máximo en `Postulaciones:Archivos:TamanoMaximoMb` (variable `POSTULACIONES_ARCHIVO_MAX_MB`, 5 por defecto). Kestrel limita el cuerpo de la solicitud al mismo valor más un margen.

### 3. Orden de subida y transacción (RD-122)

1. Validar el archivo y las reglas del agregado (sin guardar).
2. Reservar la ruta en `archivos_huerfanos` y subir a Firebase en `postulaciones/{postulacionId}/{documentoId}/{version}-{guid}.{ext}`.
3. Bloquear la postulación, revalidar la ventana y el estado, y confirmar la versión, bitácora y outbox. La misma transacción retira la reserva.
4. Si la carga queda sin confirmar, un trabajo diario de Hangfire elimina el objeto pendiente después de 24 h.

Así nunca hay una versión registrada sin archivo, y un archivo sin versión no es visible. Las versiones anteriores nunca se borran (D-06).

**Alternativa descartada:** subir dentro de la transacción. Se descarta porque mantiene abierta la transacción durante una llamada de red lenta.

### 4. Acceso (RD-123)

- `ObtenerEnlaceDeDocumento(postulacionId, tipo, version)` verifica dueño, Coordinador responsable o comité (postulación En evaluación) y devuelve una URL firmada de Firebase con vencimiento de 5 minutos.
- Las reglas de seguridad de Firebase Storage niegan lectura y escritura públicas; solo la cuenta de servicio del backend accede.
- El servicio de Evaluación se identifica con el rol `ServicioInterno` y el cliente configurado en `POSTULACIONES_EVALUACION_CLIENT_ID`. La postulación debe estar En evaluación.
- Una postulación ajena responde 404 al postulante para no revelar su existencia.

### 5. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /postulaciones/{id}/documentos` | `Postulante` (dueño) o `CoordinadorDelPrograma` | 200 tipos, estados, versiones y avance |
| `POST /postulaciones/{id}/documentos/{tipo}` (multipart) | `Postulante` (dueño) | 201 versión; 400 formato o tamaño; 422 tipo no requerido o ciclo cerrado; 503 almacenamiento |
| `GET /postulaciones/{id}/documentos/{tipo}/versiones/{n}/enlace` | dueño, `CoordinadorDelPrograma` o `ServicioInterno` | 200 URL firmada; 404 |

## Risks / Trade-offs

- [Archivos maliciosos] → Mitigación: validación por firma, tamaño limitado, descarga con `Content-Disposition: attachment`; antivirus como punto abierto.
- [Firebase no disponible] → Mitigación: 503 con reintento; el documento no cambia (FA-2).
- [Costos de almacenamiento por versiones conservadas] → Mitigación: aceptado por D-06; tamaño acotado.

## Migration Plan

- Ampliar `postulacion_versiones_documento` y crear `archivos_huerfanos`.
- Variables `FIREBASE_PROJECT_ID`, `FIREBASE_STORAGE_BUCKET`, `FIREBASE_CREDENTIALS_PATH` y `POSTULACIONES_ARCHIVO_MAX_MB` en `.env.example`.

## Open Questions

- Punto abierto 4 del modelo: tamaño máximo por defecto; se propone 5 MB, como en CA-06.1.
- Si se requiere análisis antivirus antes de aceptar el archivo.
