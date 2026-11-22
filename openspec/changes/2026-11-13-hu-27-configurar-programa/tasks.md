# Tasks: HU-27 Configurar elegibilidad, permanencia y renovación del programa

Referencias:
- `design.md` (decisiones 1 a 9).
- `docs/ddd/area-3/06-agregado-programa-de-beca.md`, `12-value-objects.md`, `13-servicios-fabricas-y-repositorios.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
- Invariantes INV-PRG-08 a INV-PRG-10 y filas CA-27.x de `17-trazabilidad-reglas.md`; D-A3-09 y deuda técnica de `19-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Cada prueba lleva el código del CA o FA en su nombre. Todo se ejecuta sobre los proyectos `src/Becas.*` y `tests/Becas.*`.

## 1. Modelo de dominio documentado

- [x] 1.1 Revisar `docs/ddd/area-3/06-agregado-programa-de-beca.md`, `12-value-objects.md` y `13-servicios-fabricas-y-repositorios.md` contra este `design.md` y corregir lo que no coincida (nombres de VO y errores, `BorradorDeConfiguracion`, reglas de completitud, decisión 6 sobre Vigente).

## 2. Dominio: configuración y completitud

- [x] 2.1 Escribir las pruebas de los Value Objects y verificar que fallan (rojo):
  - `CondicionDePermanencia`: nombre de 3 a 100 caracteres; límites solo en tipo número; mínimo > máximo → `Configuracion.LimitesInconsistentes`; condición base numérica con mínimo entre 0 y 20;
  - `UniversidadElegible`: carreras sin repetir;
  - `ReglasDeRenovacion`: promedio en (0, 20] y ventana > 0;
  - `PlazosDelPrograma`: enteros ≥ 0 al guardar.
- [x] 2.2 Implementar los VO, `TipoDeDato` y `Consecuencia` hasta verde.
- [x] 2.3 Escribir las pruebas de `ConfiguracionDelPrograma.Crear` y verificar que fallan:
  - FA-1: acepta una configuración incompleta;
  - nombres de condición repetidos → `Configuracion.CondicionRepetida`;
  - universidad repetida → `Configuracion.UniversidadRepetida`;
  - CA-27.5: sin compromiso exigido, descarta días y texto del compromiso.
- [x] 2.4 Implementar `ConfiguracionDelPrograma` y `BorradorDeConfiguracion` hasta verde.
- [x] 2.5 Escribir una prueba por cada regla de `VerificadorDeCompletitud` y verificar que fallan:
  - FA-2 universidad sin carreras y sin universidades;
  - sin condiciones; sin condición base o con dos;
  - CA-27.4 condición sin consecuencia; FA-3 numérica sin límite;
  - FA-4 renovación incompleta y plazo en cero;
  - compromiso exigido sin días o sin texto;
  - una configuración con tres faltantes devuelve los tres juntos.
- [x] 2.6 Implementar las reglas (`IReglaDeCompletitud`) y el verificador hasta verde.
- [x] 2.7 Escribir las pruebas del agregado y verificar que fallan:
  - FA-1 `GuardarConfiguracion` en En configuración registra `ConfiguracionDeProgramaGuardada` y no cambia el estado;
  - CA-27.1 `EnviarAAprobacion` completa → Pendiente de aprobación y `ConfiguracionDeProgramaEnviada`;
  - envío incompleto → `Configuracion.Incompleta` con los faltantes y sin cambio de estado;
  - guardar o enviar en Pendiente de aprobación → `Configuracion.ProgramaNoEditable`;
  - FA-6 guardar en Vigente → `Configuracion.ProgramaVigente`;
  - `EsResponsable`.
- [x] 2.8 Implementar `GuardarConfiguracion`, `EnviarAAprobacion`, `EsResponsable`, los eventos y `ConfiguracionErrors` hasta verde.

## 3. Aplicación: autorización, alcance y casos de uso

- [x] 3.1 Escribir las pruebas de `AutorizacionBehavior` con el atributo y verificar que fallan:
  - comando sin atributo → acceso denegado;
  - tipo no permitido o sin 2FA → `Programa.AccesoDenegado` y el handler no se ejecuta;
  - los comandos de la HU-26 siguen permitiendo a la Dirección con 2FA.
- [x] 3.2 Escribir las pruebas de `AlcanceDelProgramaBehavior` y verificar que fallan:
  - CA-27.6 Coordinador no responsable → acceso denegado;
  - Coordinador responsable → pasa;
  - programa inexistente → `Programa.NoEncontrado`.
- [x] 3.3 Implementar `RequiereTipoDeUsuarioAttribute`, `IOperacionDelPrograma`, el nuevo `AutorizacionBehavior` y `AlcanceDelProgramaBehavior`; agregar el atributo a los comandos de la HU-26; registrar el orden del pipeline. Verificar que todas las pruebas de la HU-26 siguen en verde.
- [x] 3.4 Definir `IUniversidadesElegiblesReader` y agregar `NotificarDireccionAsync` a `INotificador`.
- [x] 3.5 Escribir las pruebas de `GuardarConfiguracionHandler` con dobles y verificar que fallan:
  - FA-1 guarda y escribe la bitácora con el resumen de apartados;
  - CA-27.2 universidad sin convenio Vigente → `Configuracion.ConvenioNoVigente`;
  - CA-27.3 carrera ajena en una petición manipulada → `Configuracion.CarreraFueraDelConvenio` y nada cambia.
- [x] 3.6 Escribir las pruebas de `EnviarConfiguracionHandler` y verificar que fallan:
  - CA-27.1 envío completo: estado, bitácora y aviso a la Dirección;
  - convenio vencido entre guardar y enviar → rechazo que señala la universidad, junto con los faltantes;
  - falla del notificador → el programa queda Pendiente de aprobación;
  - RN-03 falla de la bitácora → no cambia el estado (con `TransaccionBehavior`).
- [x] 3.7 Implementar los dos comandos con sus validadores FluentValidation, los handlers, y las consultas `ObtenerConfiguracion` y `ObtenerUniversidadesElegibles` con sus DTO, hasta verde.
- [x] 3.8 Prueba de arquitectura: todo `IRequest` del ensamblado de aplicación tiene `RequiereTipoDeUsuario`; el dominio sigue sin dependencias externas.
- [x] 3.9 Conectar los eventos `ConfiguracionDeProgramaGuardada` y `ConfiguracionDeProgramaEnviada` con la bitácora y la notificación: los handlers publican los eventos del agregado (`PublicadorDeEventosDeDominio`, dentro de `TransaccionBehavior`) y los reciben `ConfiguracionDeProgramaGuardadaBitacoraHandler`, `ConfiguracionDeProgramaEnviadaBitacoraHandler` y `ConfiguracionDeProgramaEnviadaNotificacionHandler` (la falla del aviso no revierte el envío). Pruebas en `Events/EventosDeConfiguracionTests.cs`.

## 4. Infraestructura: persistencia y adaptadores

- [x] 4.1 Escribir la prueba de integración de persistencia y verificar que falla: guardar y recuperar un programa con su configuración completa (universidades, carreras, condiciones, renovación, plazos).
- [x] 4.2 Mapear `ConfiguracionDelPrograma` en `BecasDbContext` hasta verde. *(Se guardó como documento JSON reconstruido con las fábricas del dominio en lugar de `OwnsOne`/`OwnsMany`; ver design, decisión 9.)*
- [x] 4.3 Implementar `UniversidadesElegiblesSimuladas` con datos sembrados y registrarlo solo en `Development` y pruebas; prueba que verifica que no se registra en `Production`.
- [x] 4.4 Implementar `NotificarDireccionAsync` en `NotificadorAdapter` con el mismo reintento.

## 5. API y autorización

- [x] 5.1 Escribir las pruebas de `UsuarioActualDesdeClaims` y verificar que fallan: `sub`, tipo de usuario, `2fa` y `amr` con `otp`.
- [x] 5.2 Implementar `UsuarioActualDesdeClaims` y reemplazar el registro de `UsuarioActualContext` en la API (el de valores fijos queda solo en las pruebas que lo usen).
- [x] 5.3 Agregar la política `RequiereCoordinador2FA`.
- [x] 5.4 Escribir las pruebas de API y verificar que fallan:
  - CA-27.1 de extremo a extremo: `PUT` configuración + `POST enviar` → 204 y programa Pendiente de aprobación;
  - envío incompleto → 422 con `faltantes`;
  - CA-27.6 Coordinador no responsable → 403; Dirección → 403; sin 2FA → 403;
  - FA-6 programa no editable → 409.
- [x] 5.5 Implementar los endpoints de la decisión 8 en un `ConfiguracionDelProgramaController` (solo mapean HTTP ↔ MediatR) y documentarlos en OpenAPI, hasta verde.

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/configuracion-completitud.spec.md` y comprobar que cada uno (CA-27.1 a CA-27.6, FA-1 a FA-6, RN-03 y RN-12) está cubierto por al menos una prueba. Verificar con `dotnet test` en los tres proyectos de prueba en verde.
- [x] 6.2 Medir la cobertura de Dominio y Aplicación de la HU (≥ 90 % de líneas y ramas).
- [x] 6.3 Ejecutar `openspec validate 2026-11-13-hu-27-configurar-programa --strict` (si el CLI está instalado) y verificar que pasa. *(Validada manualmente el 2026-11-22: el CLI de `openspec` no está instalado (ni en el PATH, ni global, ni en el repo; `npx --no-install` falla). Revisión: el proposal tiene Why / What Changes / Capabilities / Impact; el design, Context / Goals / Decisions / Risks / Migration Plan / Open Questions; el spec empieza con `## ADDED Requirements` y sus 8 requisitos tienen MUST y al menos un escenario con WHEN/THEN (23 en total); las 30 tareas están bien formadas y todas las rutas citadas existen. Observación: la carpeta no tiene `.openspec.yaml` y el spec está en `specs/configuracion-completitud.spec.md`, no en `specs/<capability>/spec.md`, como la HU-26; el CLI necesitaría ese formato para reconocer el spec.)*

## Workflow follow-up

- Un solo commit (o squash) en `feature/hu27-configurar-programa`.
- Archivar el change en la misma rama, antes del merge: `openspec archive 2026-11-13-hu-27-configurar-programa --yes`, o a mano como la HU-26 si el CLI no está instalado.
