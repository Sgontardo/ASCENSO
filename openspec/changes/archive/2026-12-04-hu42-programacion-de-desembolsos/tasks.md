# Tasks: HU-42 Programar el calendario de desembolsos

Referencias: `design.md` (decisiones 1 a 6), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` y `docs/ddd/area-4/09-servicios-fabricas-y-repositorios.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas e implementar en `Domain/Comun` `Dinero` (no negativo, misma moneda) y `PeriodoAcademico` (ordenable); verificar que pasan
- [x] 1.2 Escribir las pruebas de las tres estrategias y de `PlanificadorDeCalendario`: CA-42.1 (4×300), CA-42.2 (destinatario universidad), por semestre y cuotas que no dividen exacto (suma exacta); implementarlas; verificar que pasan
- [x] 1.3 Escribir las pruebas de `CalendarioDeDesembolsos.Programar`: calendario válido con `CalendarioDeDesembolsosProgramado`, CA-42.3 (tope), FA-5 (fecha fuera del periodo), monto no positivo, CA-42.5 (beca no activa), CA-42.4 (compromiso pendiente), FA-3 (sin datos de pago); implementar `Programar`, `Desembolso`, `CondicionesParaProgramar` y `CalendarioErrors`; verificar que pasan
- [x] 1.4 Escribir las pruebas de `AgregarDesembolso`: CA-42.6 (900 + 400 > 1.200), agregar dentro del tope, un `Detenido` y un `Pagado` cuentan en el tope; implementar y verificar que pasan

## 2. Aplicación

- [x] 2.1 Definir los puertos `ICalendarioDesembolsosRepository`, `ICalendarioDeDesembolsosQueries`, `IBecasParaPagosRepository`, `IBecaOtorgadaPort`, `IConsultaDePeriodo` e `IAvisosAlBecario`; verificar con `dotnet build`
- [x] 2.2 Escribir las pruebas e implementar `ProgramarCalendarioHandler` y `AgregarDesembolsoAlCalendarioHandler` con NSubstitute (arma `CondicionesParaProgramar`, publica `BecarioDebeRegistrarDatosDePago` en FA-3, devuelve el máximo disponible en `TopeExcedido`); verificar que pasan
- [x] 2.3 Implementar las consultas `ObtenerBecasPorProgramar` y `ProponerCalendario` y registrar `PlanificadorDeCalendario` (con las tres estrategias) en `AgregarAplicacion`; verificar con pruebas de aplicación (autorización, periodo, delegación y resolución en DI; el filtro real "solo Activas o Renovadas sin calendario" queda cubierto en la 3.2 con Testcontainers)
- [x] 2.4 Agregar a `RegistrarDatosDePagoHandler` (HU-40) el aviso de pago directo (HU-40 FA-4) y su prueba

## 3. Infraestructura

- [x] 3.1 Crear la migración (`calendarios_de_desembolsos`, `desembolsos`, `becas_para_pagos`; clave única `beca_id` + `periodo_anio` + `periodo_numero`; `xmin` y FK `Restrict`) y verificar con `dotnet ef database update` (y anotar retiro de stubs temporales en `ApiDePrueba` durante 3.2/3.4)
- [x] 3.2 Implementar los repositorios y las consultas de lectura (incluyendo el filtro real de bandeja "solo Activas o Renovadas sin calendario" y normalización/comparación equivalente de `periodo` p. ej. `2026-1`/`2026-I`); verificar con pruebas de integración (Testcontainers) que el calendario se guarda y recupera completo y que dos programaciones simultáneas de la misma beca producen `409`
- [x] 3.3 Implementar los manejadores de eventos que alimentan `becas_para_pagos` (`BecaOtorgada`, `BecaActivada`, `BecaRenovada`) con idempotencia y descarte por `version_de_estado`; verificar con una prueba de integración que un evento duplicado o viejo no cambia la réplica
- [x] 3.4 Implementar `BecaOtorgadaPortAdapter` (HTTP al Área 5, `SEGUIMIENTO_URL`), `ConsultaDePeriodoAdapter` (HTTP al Área 7, `AREA7_CALENDARIO_URL`) con sus versiones simuladas (solo `Development` y pruebas) e `IAvisosAlBecario` (outbox en transacción propia); verificar con servidores HTTP simulados y pruebas de integración
- [x] 3.5 Verificar con pruebas de integración que un calendario exitoso deja su bitácora y su mensaje de outbox, y que uno rechazado no deja ninguna

## 4. API y autorización

- [x] 4.1 Implementar `CalendarioController` con los cuatro endpoints de `design.md` (decisión 4) y la política `AdministradorFinanciero`; verificar que un Becario, un Coordinador y finanzas sin verificación en dos pasos reciben `403`
- [x] 4.2 Verificar con pruebas de API (Testcontainers) los escenarios CA-42.1 a CA-42.6 de punta a punta
- [x] 4.3 Agregar a `.env.example` las claves nuevas sin valores si aplican (p. ej. moneda por defecto o respaldo de calendario/Seguimiento) y documentar los endpoints con Swagger

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu42-programacion-de-desembolsos --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu42-programacion-de-desembolsos`.
- `openspec archive hu42-programacion-de-desembolsos`.