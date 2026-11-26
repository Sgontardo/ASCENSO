# Tasks: HU-42 Programar el calendario de desembolsos

Referencias: `design.md` (decisiones 1 a 6), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` y `docs/ddd/area-4/09-servicios-fabricas-y-repositorios.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas e implementar en `Domain/Comun` `Dinero` (no negativo, misma moneda) y `PeriodoAcademico` (ordenable); verificar que pasan
- [ ] 1.2 Escribir las pruebas de las tres estrategias y de `PlanificadorDeCalendario`: CA-42.1 (4×300), CA-42.2 (destinatario universidad), por semestre y cuotas que no dividen exacto (suma exacta); implementarlas; verificar que pasan
- [ ] 1.3 Escribir las pruebas de `CalendarioDeDesembolsos.Programar`: calendario válido con `CalendarioDeDesembolsosProgramado`, CA-42.3 (tope), FA-5 (fecha fuera del periodo), monto no positivo, CA-42.5 (beca no activa), CA-42.4 (compromiso pendiente), FA-3 (sin datos de pago); implementar `Programar`, `Desembolso`, `CondicionesParaProgramar` y `CalendarioErrors`; verificar que pasan
- [ ] 1.4 Escribir las pruebas de `AgregarDesembolso`: CA-42.6 (900 + 400 > 1.200), agregar dentro del tope, un `Detenido` y un `Pagado` cuentan en el tope; implementar y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Definir los puertos `ICalendarioDesembolsosRepository`, `ICalendarioDeDesembolsosQueries`, `IBecasParaPagosRepository`, `IBecaOtorgadaPort` y `IConsultaDePeriodo`; verificar con `dotnet build`
- [ ] 2.2 Escribir las pruebas e implementar `ProgramarCalendarioHandler` y `AgregarDesembolsoAlCalendarioHandler` con NSubstitute (arma `CondicionesParaProgramar`, publica `BecarioDebeRegistrarDatosDePago` en FA-3, devuelve el máximo disponible en `TopeExcedido`); verificar que pasan
- [ ] 2.3 Implementar las consultas `ObtenerBecasPorProgramar` y `ProponerCalendario`; verificar con pruebas de aplicación (solo Activas o Renovadas sin calendario)
- [ ] 2.4 Agregar a `RegistrarDatosDePagoHandler` (HU-40) el aviso de pago directo (HU-40 FA-4) y su prueba

## 3. Infraestructura

- [ ] 3.1 Crear la migración (`calendarios_de_desembolsos`, `desembolsos`, `becas_para_pagos`; clave única `beca_id` + `periodo`; `xmin`) y verificar con `dotnet ef database update`
- [ ] 3.2 Implementar los repositorios y las consultas de lectura; verificar con pruebas de integración (Testcontainers) que el calendario se guarda y recupera completo y que dos programaciones simultáneas de la misma beca producen `409`
- [ ] 3.3 Implementar los manejadores de eventos que alimentan `becas_para_pagos` (`BecaActivada`, `CompromisoAprobado`, `BecaRenovada`) con idempotencia y descarte por `version_de_estado`; verificar con una prueba de integración que un evento duplicado o viejo no cambia la réplica
- [ ] 3.4 Implementar `BecaOtorgadaPortAdapter` (HTTP al Área 3) y su versión simulada (solo `Development` y pruebas); verificar con un servidor HTTP simulado
- [ ] 3.5 Verificar con pruebas de integración que un calendario exitoso deja su bitácora y su mensaje de outbox, y que uno rechazado no deja ninguna

## 4. API y autorización

- [ ] 4.1 Implementar `CalendarioController` con los cuatro endpoints de `design.md` (decisión 4) y la política `AdministradorFinanciero`; verificar que un Becario, un Coordinador y finanzas sin verificación en dos pasos reciben `403`
- [ ] 4.2 Verificar con pruebas de API (Testcontainers) los escenarios CA-42.1 a CA-42.6 de punta a punta
- [ ] 4.3 Agregar a `.env.example` las claves del Área 3 sin valores y documentar los endpoints con Swagger

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 5.2 Ejecutar `openspec validate 2026-11-24-hu42-programacion-de-desembolsos --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu42-programacion-de-desembolsos`.
- `openspec archive 2026-11-24-hu42-programacion-de-desembolsos`.