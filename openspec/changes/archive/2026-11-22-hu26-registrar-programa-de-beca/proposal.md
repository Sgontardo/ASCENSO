# Proposal: HU-26 Registrar un programa de becas

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-11 · **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación · **Secundario:** Coordinador de programa (queda asignado como responsable)
- **Reglas:** RN-12, RD-09, RN-03 (y RD-10 para los aportes)
- **Microservicio:** programas (hoy `src/Becas.*`; ver `docs/ddd/area-3/19-decisiones-y-supuestos.md`, D-A3-10)

## Why

La Fundación necesita una estructura formal y presupuestada antes de recibir postulaciones, emitir ofertas o desembolsar fondos. Hoy no existe un punto único donde la Dirección defina **qué** beca se ofrece (cobertura, cupo, duración), **quién** la financia (donantes y aportes) y **quién** la gestiona (Coordinador responsable).

Registrar el programa resuelve tres problemas de negocio:

1. **Respaldo financiero desde el inicio.** Un programa no existe sin al menos un aporte mayor que cero de un donante activo, de modo que ninguna beca futura se comprometa sin fondos (base de RN-04 y HU-33).
2. **Presupuesto confiable.** El presupuesto total se **deriva** de la suma de los aportes y nunca se escribe a mano (RD-09).
3. **Responsabilidad clara.** Cada programa nace con un único Coordinador responsable, el único que podrá configurarlo (HU-27).

## What Changes

- La Dirección **registra** un programa con nombre único en su periodo, cobertura (total, parcial 1–99 % o monto fijo), cupo, duración, acumulación, compromiso, Coordinador responsable y aportes de donantes activos.
  - El programa nace **En configuración** con presupuesto total = suma de aportes; se registra `ProgramaDeBecaRegistrado` y se notifica al Coordinador (CA-26.1, CA-26.5).
  - Se rechaza sin aportes o con aportes en cero, con nombre repetido en el periodo, con cobertura, cupo o duración inválidos, con un periodo inexistente o con un responsable que no es Coordinador (CA-26.2, CA-26.3, FA-1 a FA-4).
- La Dirección **modifica** un programa En configuración repitiendo las validaciones (`ProgramaDeBecaModificado`); en un programa Vigente solo agrega aportes y aumenta el cupo (FA-5, FA-5b).
- La Dirección **cambia el Coordinador responsable**; el anterior pierde acceso (`CoordinadorDeProgramaAsignado`, FA-6).
- El presupuesto total **no tiene setter** ni se acepta en la petición (CA-26.4).
- Solo la Dirección con verificación en dos pasos ejecuta estas operaciones (CA-26.6, RN-12).
- Cada operación queda en la **bitácora** en la misma transacción; la notificación se envía fuera de ella, con reintento (RN-03).

## Capabilities

### New Capabilities

- `programas-y-fondos`: programas de beca, donantes y aportes, universidades aliadas, presupuesto y cupo, ofertas, compromiso e historial del Área 3 (RF-11 a RF-18). Esta HU agrega sus primeros requisitos. Modelo de dominio en `docs/ddd/area-3/`.

### Modified Capabilities

Ninguna.

## Impact

- **Código:** `src/Becas.Domain` (agregado `ProgramaDeBeca`, `Aporte`, VO `Dinero`, `NombrePrograma`, `Cobertura`, `Cupo`, `DuracionEnPeriodos`, eventos y errores), `src/Becas.Application` (comandos, handlers, validador, behaviors, puertos), `src/Becas.Infrastructure` (EF Core, repositorio, unidad de trabajo, bitácora, notificador), `src/Becas.Api` (`ProgramasDeBecaController`).
- **API:** `POST /api/programas`, `PUT /api/programas/{id}`, `PUT /api/programas/{id}/coordinador`; política `RequiereDireccion2FA`.
- **Pruebas:** `tests/Becas.Domain.Tests`, `tests/Becas.Application.Tests` (incluye arquitectura con NetArchTest), `tests/Becas.Integration.Tests`.
- **Otras HU:** HU-29 provee donantes y aportes posteriores; HU-27 y HU-28 continúan la configuración y la aprobación; HU-33 y HU-34 reutilizan el agregado y `Cobertura.CalcularMonto`.
- **Deuda técnica conocida** (se corrige en la HU-29, ver `docs/ddd/area-3/19-decisiones-y-supuestos.md`): SQLite y `EnsureCreated` en lugar de PostgreSQL con migraciones; `AutorizacionBehavior` exige Dirección para todo comando; bitácora escrita en los handlers en lugar de la unidad de trabajo; notificación sin outbox.
