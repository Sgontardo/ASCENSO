# Design: HU-04 Consultar las convocatorias abiertas

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Es una consulta (CQRS, lado de lectura) sobre los ciclos de HU-03 y el perfil de HU-01.

Modelo de referencia:
- `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md`, sección Lectura (HU-04): `ConvocatoriaAbiertaView`.
- `14-casos-de-uso.md`.

## Goals / Non-Goals

**Goals:**
- Consulta `ListarConvocatorias` y `DetalleConvocatoria` sin pasar por el agregado ni por transacción.
- Indicador de elegibilidad calculado en el servidor con el perfil del postulante.

**Non-Goals:**
- La verificación de no doble beneficio (HU-02) y la creación de la postulación (HU-05): el indicador no garantiza que se pueda postular.
- Evaluar criterios adicionales (D-02).

## Decisions

### 1. Modelo de lectura

- Lectura con EF Core `AsNoTracking` sobre `ciclos`, que contiene los documentos y la elegibilidad en columnas JSON. Se proyecta a `ConvocatoriaResumenDto` y `ConvocatoriaDetalleDto`.
- Filtro `estado IN (Programado, Abierto) AND apertura <= ahora AND ahora < cierre` con `IReloj`, para no mostrar un ciclo vencido mientras el planificador no corrió (RD-113).
- La cobertura con monto o porcentaje y la elegibilidad vienen de la copia guardada al publicar (HU-03), así la consulta no depende del Área 3.
- El contrato de publicación guarda también el nombre del programa y los nombres de las universidades y carreras aprobadas. Las copias anteriores conservan los identificadores y se muestran con etiquetas genéricas cuando el nombre no se guardó.
- Si no hay ciclos dentro de su ventana, `proximas` incluye los Programados con apertura futura, ordenados por apertura (FA-1).

**Patrones:** CQRS (consulta separada del modelo de escritura), DTO / Read Model.
**Alternativa descartada:** una vista materializada; el volumen de ciclos es bajo y la consulta directa basta.

### 2. Indicador de elegibilidad

- Si hay token con rol Postulante y perfil, `IndicadorDeElegibilidad.Calcular(perfil, ciclo)` devuelve `Elegible`, `UniversidadNoElegible` o `CarreraNoElegible`; el DTO incluye `puedePostular`.
- Sin token, el campo es nulo (RD-115). Con token y sin perfil, `requierePerfil = true` (FA-3).

### 3. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /convocatorias` | anónima (token opcional) | 200 `{ abiertas: [...], proximas: [...] }` |
| `GET /convocatorias/{cicloId}` | anónima (token opcional) | 200 detalle, 404 si no existe o su ventana no incluye la hora del servidor |

Respuestas sin datos personales; con token, se agrega `Vary: Authorization` y no se guardan en caché compartida.

### 4. Frontend

- Página **Convocatorias** con tarjetas ordenadas por cierre, estado vacío con próximas aperturas y botón Reintentar en el estado de error (FA-4).
- El botón Postular solo aparece si `puedePostular`; sin perfil lleva a **Mi perfil** (HU-01).
- El frontend de `src/Web` envía estas solicitudes al servicio con rutas del mismo origen. `POSTULACIONES_API_URL` apunta a la base de la API de Postulaciones.

## Risks / Trade-offs

- [Un ciclo cierra mientras el postulante ve el detalle] → Mitigación: el envío vuelve a validar con la hora del servidor (HU-05).
- [Indicador que dice elegible pero el doble beneficio bloquea] → Mitigación: el mensaje de HU-02 se muestra al elegir Postular.

## Migration Plan

Sin cambios de esquema; índices `ix_ciclos_estado_cierre` y `ix_ciclos_estado_apertura`.

## Open Questions

- Si se debe paginar la lista; con el volumen esperado se asume que no.
