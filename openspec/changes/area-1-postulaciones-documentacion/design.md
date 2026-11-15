# Design

## Context

El Área 1 cubre desde que el postulante registra su perfil hasta que su postulación queda En evaluación, No elegible o Retirada. Las reglas que la gobiernan son:

| ID | Regla |
|----|-------|
| RN-01 | Una persona no puede tener dos becas de cobertura completa activas y simultáneas |
| RN-02 | Quien tenga un conflicto de interés declarado no participa en esa postulación |
| RN-03 | Toda decisión o cambio de estado queda en la bitácora con actor, fecha y hora y justificación; no se edita ni se elimina |
| RN-13 | Los documentos se guardan en el servicio de archivos existente de la Fundación (Firebase) |
| RN-14 | La postulación y la subsanación tienen fecha límite; las ventanas no se extienden |
| RN-15 | Una postulación no pasa a evaluación si le falta un documento obligatorio |
| RN-16 | Un documento rechazado exige motivo y puede reemplazarse antes de la fecha límite de subsanación |
| RN-26 | Una postulación tiene un solo estado a la vez y no se salta etapas |
| RD-01 | Formatos aceptados: PDF, JPG y PNG; tamaño máximo por archivo configurable |
| RD-02 | Un postulante tiene a lo sumo una postulación vigente por ciclo de postulación |
| RD-03 | Al enviarse, la postulación conserva una copia de los datos del perfil; cambios posteriores del perfil no la alteran |
| RD-04 | Con el ciclo Abierto no se modifican sus fechas, cupo ni documentos requeridos |
| RD-05 | Una beca cuenta como vigente si está Otorgada, Activa, Suspendida o Renovada |

## Goals / Non-Goals

**Goals:**
- Recibir solo postulaciones dentro de la ventana del ciclo y con todos los documentos obligatorios.
- Llevar a evaluación solo expedientes completos, sin ocupar tiempo del comité.
- Dejar trazabilidad completa de cada cambio de estado en la bitácora.

**Non-Goals:**
- Verificar automáticamente promedio, ingreso u otros criterios de elegibilidad (los considera el comité).
- Evaluación, ranking, ofertas y pagos (otras áreas).

## Decisions

### Estados

- Ciclo de postulación: `Programado → Abierto → Cerrado`.
- Postulación: `en preparación (no enviada) → Recibida → En verificación → En evaluación | No elegible`; `Retirada` desde Recibida o En verificación. `No elegible → En evaluación | En verificación` solo por anulación (HU-11).
- Documento: `Cargado → Aprobado | Rechazado`; `Rechazado → Cargado` por reemplazo (HU-09). Cada reemplazo crea una versión nueva; las anteriores no se borran.

### Decisiones de diseño

- **D-01** El cierre del ciclo dispara el paso a En verificación (HU-07), porque es un único momento verificable y deja un periodo claro entre el cierre y la fecha límite de subsanación.
- **Hora del servidor:** toda validación de ventana usa la hora del servidor, no la del dispositivo (CA-05.6).
- **Procesos programados idempotentes:** HU-07 y HU-10 procesan solo las postulaciones que siguen en el estado de origen, para no repetir eventos ni notificaciones (CA-07.4).
- **Concurrencia:** prevalece el primer cambio de estado registrado (HU-07 FA-4, CA-13.4).
- **Completitud documental:** cada documento obligatorio tiene una versión vigente Cargada o Aprobada; un obligatorio Rechazado sin reemplazo cuenta como faltante.
- **No doble beneficio:** Regla A (RF-01) bloquea si hay beca vigente en el mismo periodo y el programa no permite acumulación; Regla B (RN-01) bloquea siempre dos becas de cobertura completa vigentes.

### Eventos de bitácora

PerfilDePostulanteRegistrado, PerfilDePostulanteActualizado, PostulacionBloqueadaPorDobleBeneficio, CicloDePostulacionPublicado, CicloDePostulacionModificado, CicloDePostulacionAbierto, CicloDePostulacionCerrado, PostulacionRecibida, DocumentoCargado, DocumentoReemplazado, PostulacionEnVerificacion, DocumentoAprobado, DocumentoRechazado, PostulacionEnEvaluacion, PostulacionNoElegible, ResultadoNoElegibleAnulado, PostulacionRetirada.

## Risks / Trade-offs

- Un documento obligatorio Cargado sin revisar cuenta como presente al vencer la subsanación (HU-10 FA-2); se avisa al Coordinador para mitigar el riesgo.
- Falta definir el valor por defecto del tamaño máximo de archivo (RD-01).
- Entre la postulación y el otorgamiento el postulante puede recibir otra beca; por eso la Regla B se repite en el Área 3.
