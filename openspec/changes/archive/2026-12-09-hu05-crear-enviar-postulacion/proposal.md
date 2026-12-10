# Proposal: HU-05 Crear y enviar una postulación dentro de la ventana

## Why

Es el núcleo del Área 1: el postulante opta a una beca enviando una postulación a un ciclo Abierto. RF-02 y RF-03 exigen que el envío ocurra solo dentro de la ventana y con todos los documentos obligatorios; RD-02 limita a una postulación vigente por ciclo y RD-03 exige conservar una copia del perfil. La postulación Recibida es la que el cierre del ciclo pasa a verificación (HU-07).

## What Changes

- Al elegir **Postular**, el sistema ejecuta la verificación de no doble beneficio (HU-02, FA-1) y verifica que no haya otra postulación vigente del postulante en el ciclo (RD-02, CA-05.5, FA-2).
- La postulación se crea **en preparación** (etapa interna, mostrada como "No enviada") solo con el ciclo Abierto y la universidad y carrera del perfil elegibles (CA-05.4, FA-5, RD-118). Se muestra el avance de obligatorios ("2 de 4 obligatorios cargados").
- Los documentos se cargan con HU-06; los datos y documentos ya guardados se conservan si se interrumpe la conexión (FA-6).
- Al **Enviar postulación**, el sistema verifica con la hora del servidor que el ciclo sigue Abierto (CA-05.6, FA-4) y que todos los obligatorios estén cargados (CA-05.2, FA-3); los opcionales no bloquean (CA-05.3).
- Un envío válido deja la postulación **Recibida** con fecha y hora de recepción, número de postulación (RD-117), copia de los datos del perfil (RD-03) y la marca de acumulación de HU-02 (CA-05.1).
- Se registra `PostulacionRecibida` y se notifica al postulante el número, el programa, la fecha de recepción y el próximo paso (CA-05.7, RF-29).
- Si el ciclo cierra antes del envío, la postulación en preparación queda sin efecto (FA-4; el cierre la procesa en HU-07).
- Después del envío, los datos del formulario no cambian; con el ciclo Abierto se pueden reemplazar documentos (FA-7, HU-06).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la creación de la postulación en preparación y su envío.

## Impact

- **Trazabilidad:**
  - RF-02 y RF-03 (postular dentro de la ventana con los documentos); RF-29 (notificación).
  - HU-05: CA-05.1 a CA-05.7 y FA-1 a FA-7.
  - Reglas RN-14, RN-15, RN-26, RD-02 (una postulación vigente por ciclo), RD-03 (copia del perfil).
  - Reglas implícitas nuevas: RD-116 a RD-119.
  - RNF de concurrencia (picos al cierre), disponibilidad y auditoría.
  - Bitácora: `PostulacionRecibida` (postulante, ciclo, fecha y hora, documentos enviados).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): agregado `Postulacion` (fábrica, envío, `CopiaPerfil`, numeración).
  - Comunicaciones (Área 6, HU-62): consume `PostulacionRecibida` para el correo "Postulación recibida".
  - Reportería (Área 6): consume `PostulacionRecibida` y `PostulacionIniciada` (evento pedido por el Área 6 para el plazo de HU-63).
  - Programas (Área 3): sin llamada al enviar; RD-118 compara el perfil con la elegibilidad heredada en el ciclo (HU-03).
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md`, `11-value-objects.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`.
