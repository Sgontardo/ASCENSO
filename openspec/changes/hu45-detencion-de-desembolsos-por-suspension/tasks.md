# Tasks: HU-45 Suspender una beca y detener sus desembolsos

Referencias: `design.md` (decisiones 1 a 5), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `DetenerProgramados`: CA-45.1 (2 Programados → Detenidos con 2 `DesembolsoDetenido`), un Pagado no cambia, sin Programados no genera eventos; implementar y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Definir el contrato de eventos de estado (`BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida`, `BecaRenovada`) y el puerto de la réplica de estado
- [ ] 2.2 Escribir las pruebas de `BecaSuspendidaHandler` con NSubstitute: evento duplicado (ignorado), evento fuera de orden (ignorado por versión), beca sin calendario, actualización de la réplica con motivo, acción esperada y fecha de revisión; implementar y verificar que pasan
- [ ] 2.3 Verificar con una prueba de aplicación que CA-45.2 se cumple: la detención no publica ningún evento de presupuesto

## 3. Infraestructura

- [ ] 3.1 Crear la migración de los campos de la suspensión en `becas_para_pagos` y verificar con `dotnet ef database update`
- [ ] 3.2 Registrar el consumidor de `BecaSuspendida` en el despachador de entrada (Hangfire, reintentos y `eventos_procesados`)
- [ ] 3.3 Verificar con pruebas de integración (Testcontainers) que el evento detiene los desembolsos, que entregado dos veces se procesa una sola vez, que deja su bitácora y que si la bitácora falla no se aplica ningún cambio
- [ ] 3.4 Verificar con una prueba de integración que `DesembolsoDetenido` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Lado de `Beca` en `Ascenso.Seguimiento` (acuerdo A2)

- [ ] 4.1 Implementar el handler `SuspenderBeca` (`IConflictoDeInteresPort`, bloqueo de `Beca`, `Beca.Suspender`, bitácora y outbox de `BecaSuspendida`) reutilizando el dominio de `hu55`
- [ ] 4.2 Exponer `POST /api/seguimiento/becas/{becaId}/suspender` con autorización `Coordinador` + 2FA y alcance por programa; verificar pruebas de integración (CA-45.1, CA-45.3 a CA-45.5)

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 5.2 Ejecutar `openspec validate hu45-detencion-de-desembolsos-por-suspension --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu45-detencion-de-desembolsos-por-suspension`.
- `openspec archive hu45-detencion-de-desembolsos-por-suspension`.