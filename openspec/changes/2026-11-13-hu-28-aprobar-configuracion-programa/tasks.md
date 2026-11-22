# Tasks: HU-28 Aprobar la configuración del programa

Referencias:
- `design.md` (decisiones 1 a 8).
- `docs/ddd/area-3/06-agregado-programa-de-beca.md`, `12-value-objects.md`, `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
- INV-PRG-06 e INV-PRG-11 y las filas CA-28.x de `docs/ddd/area-3/17-trazabilidad-reglas.md`; D-A3-09 en `docs/ddd/area-3/19-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Cada prueba lleva el código del CA o FA en su nombre. Todo se ejecuta sobre los proyectos `src/Becas.*` y `tests/Becas.*`.

## 1. Modelo de dominio documentado

- [x] 1.1 Revisar `docs/ddd/area-3/06-agregado-programa-de-beca.md`, `12-value-objects.md`, `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md` contra este `design.md` y corregir lo que no coincida (patrón State, `VersionDeRevision`, `HistorialDeRevisiones`, `Observaciones`, `PuedePublicarCiclos`, errores `Revision.*`).

## 2. Dominio: máquina de estados, aprobación y devolución

- [x] 2.1 Escribir las pruebas de `Observaciones` y `DecisionDeRevision` y verificar que fallan (rojo): vacía o solo espacios → `Revision.ObservacionesRequeridas`; más de 2.000 → `Revision.ObservacionesDemasiadoLargas`; se recorta.
- [x] 2.2 Implementar los VO hasta verde.
- [x] 2.3 Escribir la prueba de tabla estado × acción de `EstadoDelPrograma` (Enviar, Aprobar, Devolver, editar configuración, `PuedePublicarCiclos` en los tres estados) y verificar que falla.
- [x] 2.4 Implementar el patrón State y hacer que `EnviarAAprobacion` y `GuardarConfiguracion` (HU-27) lo usen sin cambiar sus errores; verificar que las pruebas de la HU-26 y la HU-27 siguen en verde.
- [x] 2.5 Escribir las pruebas del agregado y verificar que fallan:
  - CA-28.1 `Aprobar` desde Pendiente → Vigente, `ProgramaDeBecaAprobado`, historial, versión +1;
  - CA-28.2 `Devolver` → En configuración, `ProgramaDeBecaDevuelto` con observaciones, `UltimasObservaciones`;
  - aprobar o devolver En configuración o Vigente → `Revision.NoEstaPendiente` con el estado actual y sin evento;
  - versión revisada distinta → `Revision.VersionDesactualizada`;
  - comentario de más de 2.000 → `Revision.ComentarioDemasiadoLargo`;
  - corregir y reenviar tras una devolución → Pendiente otra vez;
  - `VersionDeRevision` sube en cada método que cambia el agregado; `EnviadoAAprobacionEn` se fija al enviar;
  - historial de dos devoluciones y una aprobación en orden.
- [x] 2.6 Implementar `Aprobar`, `Devolver`, `PuedePublicarCiclos`, `VersionDeRevision`, `EnviadoAAprobacionEn`, `UltimasObservaciones`, `HistorialDeRevisiones`, los eventos y `RevisionErrors` hasta verde.

## 3. Aplicación: comandos, consultas, concurrencia y eventos

- [x] 3.1 Escribir las pruebas de `AprobarProgramaHandler` y `DevolverProgramaHandler` con dobles y verificar que fallan: CA-28.1 y CA-28.2 publican su evento; CA-28.3 sin observaciones no publica nada; no pendiente y versión desactualizada devuelven su error.
- [x] 3.2 Escribir las pruebas de las consultas y verificar que fallan: bandeja ordenada del más antiguo al más reciente; resumen completo con versión, aportes, configuración e historial; `PuedePublicarCiclos` por estado (CA-28.4).
- [x] 3.3 Escribir las pruebas de autorización y verificar que fallan: CA-28.5 Coordinador responsable → acceso denegado; RN-12 Dirección sin 2FA → acceso denegado.
- [x] 3.4 Escribir la prueba de `TransaccionBehavior` con `ConflictoDeConcurrenciaException` → revierte y devuelve `Concurrencia.Conflicto`, y verificar que falla.
- [x] 3.5 Implementar comandos, consultas, DTO, validadores, `ConflictoDeConcurrenciaException`, el cambio en `TransaccionBehavior` y el puerto `ObtenerPendientesDeAprobacionAsync` hasta verde.
- [x] 3.6 Escribir las pruebas de los manejadores de `ProgramaDeBecaAprobado` y `ProgramaDeBecaDevuelto` (bitácora con versión, estados y justificación; aviso al Coordinador que no propaga fallas) y luego implementarlos hasta verde.
- [x] 3.7 Prueba de arquitectura en verde (todo request con `[RequiereTipoDeUsuario]`).

## 4. Infraestructura: persistencia y concurrencia

- [x] 4.1 Escribir las pruebas de integración y verificar que fallan:
  - guardar y recuperar versión, fecha de envío, observaciones e historial;
  - bandeja ordenada desde la base;
  - dos contextos que deciden sobre la misma versión → el segundo recibe `ConflictoDeConcurrenciaException`.
- [x] 4.2 Mapear las columnas nuevas (`VersionDeRevision` como token de concurrencia, historial en JSON), implementar `ObtenerPendientesDeAprobacionAsync` y traducir `DbUpdateConcurrencyException` en `UnitOfWork` hasta verde.

## 5. API y autorización

- [x] 5.1 Escribir las pruebas de API y verificar que fallan:
  - CA-28.1 de extremo a extremo: Dirección registra, Coordinador configura y envía, Dirección consulta el resumen y aprueba → Vigente y `puede-publicar-ciclos` = sí;
  - CA-28.2 devolver con observaciones → En configuración y el Coordinador las ve en su configuración;
  - CA-28.3 sin observaciones → 400;
  - CA-28.5 Coordinador responsable → 403; sin 2FA → 403;
  - versión desactualizada y decisión repetida → 409;
  - programa inexistente → 404;
  - bandeja ordenada.
- [x] 5.2 Agregar la política `RequiereUsuarioInterno2FA`, el `AprobacionDeProgramasController` (decisión 7) y el mapeo de `Revision.*` y `Concurrencia.Conflicto` en `ResultExtensions`; documentar en OpenAPI hasta verde.
- [x] 5.3 Exponer en `ConfiguracionDelProgramaDto` (HU-27) las `UltimasObservaciones`, para que el Coordinador vea por qué se devolvió.

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/revision-estados-bitacora.spec.md` y comprobar que cada uno (CA-28.1 a CA-28.5, FA-1 a FA-3, RN-03, RN-12) está cubierto por al menos una prueba. Verificar `dotnet test` en los tres proyectos en verde.
- [x] 6.2 Medir la cobertura de Dominio y Aplicación de la HU (≥ 90 % de líneas y ramas).
- [x] 6.3 Validar el change con `openspec validate 2026-11-13-hu-28-aprobar-configuracion-programa --strict` si el CLI está instalado; si no, revisión manual de estructura y rutas como en la HU-27. *(Validada manualmente el 2026-11-22: el CLI de `openspec` sigue sin estar instalado. El proposal y el design tienen todas sus secciones; el spec empieza con `## ADDED Requirements`, y sus 8 requisitos tienen MUST y escenarios con WHEN/THEN (19 en total); todas las tareas están bien formadas y todas las rutas citadas existen.)*

## Workflow follow-up

- Un solo commit en `feature/hu28-aprobar-configuracion-programa`.
- PR hacia `develop` cuando el PR #12 (HU-27) esté integrado; si cambia antes, rebase sobre `develop`.
- Avisar al Área 1 que la HU-03 debe consultar `GET /api/programas/{id}/puede-publicar-ciclos`.
