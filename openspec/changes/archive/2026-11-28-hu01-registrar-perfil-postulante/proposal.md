# Proposal: HU-01 Registrar el perfil de postulante

## Why

Para postular a un programa de beca, la Fundación necesita conocer al postulante: su identificación, sus datos de contacto, su universidad y carrera, su condición académica y su situación socioeconómica. RF-01 exige que solo se registren perfiles completos de estudiantes de universidades aliadas con convenio vigente y en carreras de ese convenio, y que los datos socioeconómicos sean confidenciales. Es la primera HU del Área 1, así que también crea el microservicio `Ascenso.Postulaciones`, que alojará el resto de las HU del área.

## What Changes

- El Postulante, con su cuenta y su correo verificados, abre **Mi perfil** y registra: identificación (tipo y número), contacto (correo, teléfono, dirección), universidad aliada, carrera, periodo académico actual, condición académica (Matriculado o Admitido), ingreso familiar declarado y composición familiar.
- La lista de universidades solo ofrece las aliadas con convenio vigente; la de carreras, solo las elegibles del convenio de la universidad elegida. El servidor vuelve a validar ambas al guardar (CA-01.3, FA-4, RD-105).
- El sistema rechaza el perfil si falta un campo mínimo, señalando cada campo y sin perder lo escrito (CA-01.2, FA-1), o si el ingreso es negativo o la composición familiar no tiene integrantes (FA-2).
- La identificación es única entre perfiles; un duplicado se rechaza sin revelar los datos del otro perfil (CA-01.4, FA-3, RD-102). Cada cuenta tiene a lo sumo un perfil (RD-101).
- El perfil registrado queda habilitado para postular y se registra `PerfilDePostulanteRegistrado` (CA-01.1).
- El Postulante puede actualizar su perfil con las mismas validaciones; se registra `PerfilDePostulanteActualizado` con los nombres de los campos cambiados (FA-5, RD-104). Las postulaciones ya enviadas conservan su copia del perfil (CA-01.6, RD-03).
- Ingreso familiar y composición familiar solo los ven el propio postulante y quienes tienen función de evaluación o decisión sobre sus postulaciones (CA-01.5, RD-103).
- Se crea el microservicio `Ascenso.Postulaciones` (hexagonal, esquema `postulaciones`, bitácora local, outbox) y se documentan las decisiones técnicas transversales del Área 1 (D-A1-01 a D-A1-10).

## Capabilities

### New Capabilities

- `postulaciones`: perfil del postulante, ciclos de postulación y convocatorias, postulaciones con sus documentos, verificación documental, completitud, anulación, consulta de estado y retiro (Área 1, BC Postulaciones). Esta HU agrega los requisitos del perfil del postulante.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-01 (registro del perfil del postulante).
  - HU-01: CA-01.1 a CA-01.6 y FA-1 a FA-5.
  - Reglas RN-03 (bitácora), RD-03 (copia del perfil al enviar).
  - Reglas implícitas nuevas: RD-101 a RD-105 (ver `specs/postulaciones/spec.md`).
  - RNF de seguridad y confidencialidad (JWT de Keycloak, datos socioeconómicos restringidos) y de auditoría (bitácora inmutable).
  - Bitácora: `PerfilDePostulanteRegistrado`, `PerfilDePostulanteActualizado`.
- **Microservicios:**
  - `Ascenso.Postulaciones` (**nuevo**, contexto Postulaciones del Área 1): agregado `Postulante`.
  - Programas y convenios (Área 3): consulta de universidades con convenio Vigente y sus carreras elegibles (puerto `IConvenios`).
  - Calendario (Área 7, HU-78): periodo académico actual (puerto `ICalendarioAcademico`).
  - Identidad (Área 7, HU-73): la cuenta (`sub` del JWT) y el correo verificado vienen de Keycloak.
- **Documentación de referencia:** `docs/ddd/area-1/06-agregado-postulante.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `17-arquitectura-hexagonal-y-antipatrones.md` y `18-decisiones-y-supuestos.md`.
