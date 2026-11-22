# Proposal: HU-28 Aprobar la configuración del programa

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-11 (actor Dirección: "aprueba configuraciones") · **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación · **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-12, RN-03 (y RN-26: un solo estado a la vez, sin saltar etapas)
- **Depende de:** HU-26 (registro) y HU-27 (configuración y envío a aprobación). La rama sale de `feature/hu27-configurar-programa` hasta que el PR #12 se integre en `develop`.
- **Habilita:** HU-03 (publicar ciclos de postulación, Área 1), que gana la precondición "programa Vigente".
- **Microservicio:** programas (hoy `src/Becas.*`)

## Why

Con la HU-27 el Coordinador deja la configuración completa y la envía, pero falta el control que cierra el ciclo: que **la Dirección revise** lo definido antes de que el programa opere. Sin esta aprobación, un Coordinador podría publicar convocatorias (y con ellas comprometer fondos) con reglas que nadie más revisó.

Esta HU resuelve tres necesidades:

1. **Control de la Dirección.** Solo un programa revisado pasa a **Vigente**. El Coordinador no aprueba su propio programa (separación de funciones, CA-28.5).
2. **Retroalimentación estructurada.** Si algo falta ("Falta la carrera de Derecho"), la Dirección devuelve el programa con observaciones obligatorias; el Coordinador las recibe, corrige y reenvía.
3. **Barrera para el resto del sistema.** Un programa que no está Vigente no admite ciclos de postulación (CA-28.4); la regla vive en el dominio del programa y la consulta el Área 1.

## What Changes

- La Dirección ve la **bandeja de programas pendientes de aprobación**, del envío más antiguo al más reciente, y el **resumen** de cada uno: cobertura, cupo, duración, donantes y aportes, presupuesto total, universidades y carreras, condiciones de permanencia, reglas de renovación, plazos, observaciones anteriores y la **versión** que está revisando.
- La Dirección **aprueba**: Pendiente de aprobación → **Vigente**, con un comentario opcional; se registra `ProgramaDeBecaAprobado` y se avisa al Coordinador que ya puede publicar convocatorias (CA-28.1).
- La Dirección **devuelve con observaciones** obligatorias: Pendiente de aprobación → **En configuración**; se registra `ProgramaDeBecaDevuelto` con las observaciones y se le envían al Coordinador (CA-28.2, CA-28.3).
- Toda decisión indica la **versión revisada**: si el programa cambió después de abrir el resumen, o si otra decisión llegó primero, se rechaza y se pide recargar (conflicto, 409).
- Una decisión sobre un programa que ya no está Pendiente de aprobación se rechaza e informa el estado actual.
- El dominio expone **`PuedePublicarCiclos`** (verdadero solo en Vigente) y la API una consulta para que el Área 1 la use antes de publicar un ciclo (CA-28.4).
- Solo la **Dirección con verificación en dos pasos** aprueba, devuelve y consulta la bandeja y el resumen; un Coordinador, incluido el responsable, recibe acceso denegado (CA-28.5, RN-12).
- Cada decisión queda en el **historial de revisiones** del programa y en la **bitácora** en la misma transacción; el aviso al Coordinador sale fuera de ella, con reintento (RN-03).

**Fuera de alcance:** publicar ciclos (HU-03, Área 1: aquí solo se ofrece la regla y su consulta), cambiar un programa Vigente para el siguiente ciclo (D-A3-09), cerrar o desactivar programas y la doble aprobación (un usuario de Dirección basta).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `programas-y-fondos`: agrega la revisión de la configuración por la Dirección, la máquina de estados del programa y la regla `PuedePublicarCiclos`.

## Impact

- **Dominio (`src/Becas.Domain/Programas`):** `ProgramaDeBeca.Aprobar`, `Devolver`, `PuedePublicarCiclos`, `VersionDeRevision`, `EnviadoAAprobacionEn`, `UltimasObservaciones` e `HistorialDeRevisiones`; patrón State (`EstadoDelPrograma`); VO `Observaciones` y `DecisionDeRevision`; eventos `ProgramaDeBecaAprobado` y `ProgramaDeBecaDevuelto`; errores `RevisionErrors`.
- **Aplicación:** comandos `AprobarPrograma` y `DevolverPrograma`; consultas `ObtenerProgramasPendientesDeAprobacion`, `ObtenerResumenDeRevision` y `ConsultarSiPuedePublicarCiclos`; manejadores de bitácora y aviso al Coordinador; `TransaccionBehavior` traduce un conflicto de concurrencia en `Concurrencia.Conflicto`.
- **Infraestructura:** columnas nuevas en `ProgramasDeBeca` (versión como token de concurrencia, fecha de envío, observaciones, historial en JSON); consulta de pendientes en `ProgramaRepository`; la unidad de trabajo traduce `DbUpdateConcurrencyException`.
- **API:** `AprobacionDeProgramasController` con `GET /api/programas/pendientes-de-aprobacion`, `GET /api/programas/{id}/resumen-de-revision`, `POST /api/programas/{id}/aprobacion`, `POST /api/programas/{id}/devolucion` y `GET /api/programas/{id}/puede-publicar-ciclos`.
- **Área 1 (HU-03):** debe consultar `puede-publicar-ciclos` antes de publicar un ciclo; se le avisa en el PR.
- **Modelo de dominio:** `docs/ddd/area-3/06-agregado-programa-de-beca.md` (máquina de estados e INV-PRG-11), `12-value-objects.md` (`Observaciones`), `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
