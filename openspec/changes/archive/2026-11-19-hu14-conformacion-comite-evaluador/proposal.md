# Proposal: HU-14 Conformar el comité evaluador del programa

## Why

Para evaluar las postulaciones con mérito e imparcialidad, cada programa necesita un comité evaluador con miembros suficientes e independientes (RN-07: al menos dos evaluaciones independientes por postulación). Hoy no existe forma de registrar quién integra el comité de un programa ni quién lo dirige, y todo el Área 2 (asignación, evaluación, ranking) depende de ello. Es la primera historia del área y la base de las siguientes (HU-15 a HU-25).

## What Changes

- El Coordinador responsable de un programa puede conformar su comité evaluador agregando miembros internos o externos, elegidos solo entre los usuarios con el rol de Miembro del comité evaluador (Área 7).
- El comité se crea al agregar el primer miembro; hay un único comité por programa y una persona puede integrar comités de distintos programas.
- El Coordinador designa una jefatura del comité; una nueva designación reemplaza a la anterior (una sola a la vez).
- El sistema advierte, sin bloquear, cuando el comité queda con menos de dos miembros activos.
- El Coordinador puede desactivar a un miembro: sus evaluaciones Asignadas o En borrador pasan a Anuladas y se alerta que esas postulaciones necesitan reasignación; sus evaluaciones Enviadas se conservan.
- Solo el Coordinador responsable del programa, con sesión iniciada con verificación en dos pasos, puede ver o modificar el comité.
- Se registran en la bitácora del servicio, en la misma transacción que el cambio, `MiembroAgregadoAlComite`, `MiembroDesactivadoDelComite` y `JefaturaDelComiteDesignada` (si no se puede registrar, el cambio no se confirma); el Área 6 la consolida después. Se notifica al miembro su incorporación o retiro.
- Se crea el microservicio `Ascenso.Evaluacion` (primera HU del área), con su estructura hexagonal base.

## Capabilities

### New Capabilities

- `evaluacion`: evaluación de postulaciones del Área 2 (comité evaluador, rúbrica, asignación, evaluación, ranking y lista de espera). Esta HU agrega los requisitos de conformación del comité evaluador; las HU-15 a HU-25 agregarán los suyos a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:** RF-06 · HU-14 (CA-14.1 a CA-14.5, FA-1 a FA-5) · reglas RN-07, RN-03 · reglas implícitas RD-37, RD-38, RD-39 · RNF de seguridad (acceso solo a lo que corresponde, validado en la API) y de concurrencia.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**nuevo**): agregado `ComiteEvaluador`, API del comité, esquema `evaluacion` en PostgreSQL con su bitácora de solo inserción y su outbox.
  - Identidad y Acceso (Área 7 / Keycloak): se **consulta** el directorio de usuarios con rol de Miembro del comité evaluador y los programas a cargo del Coordinador (claims del JWT). Sin cambios en ese servicio.
  - Comunicaciones y Auditoría (Área 6): **consumen** por outbox los eventos publicados, para notificar al miembro y consolidar la bitácora en reportes y auditoría. Sin cambios de contrato, salvo suscribirse a los nuevos eventos.
- **Documentación de referencia:** `docs/ddd/area-2/06-agregado-comite-evaluador.md`, `02-lenguaje-ubicuo.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `16-trazabilidad-reglas.md` (reglas RN/RD), `17-arquitectura-hexagonal-y-antipatrones.md`.
