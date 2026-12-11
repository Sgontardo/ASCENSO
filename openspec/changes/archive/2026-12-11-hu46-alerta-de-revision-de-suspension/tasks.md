# Tasks: HU-46 Alertar la fecha de revisión de una suspensión

Referencias: `design.md` (decisiones 1 a 7), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (sección "Efecto de la beca"), `10-eventos-de-dominio.md` y `12-consistencia-y-concurrencia.md`. Pruebas **antes** que el código (TDD: rojo → verde → refactor). Depende del esqueleto del servicio (HU-40) y de la réplica `becas_para_pagos` (HU-45, lado financiero).

## 1. Dominio: agregado `RevisionDeSuspension`

- [x] 1.1 Escribir las pruebas de `RegistrarAvisoSiCorresponde` con una fecha de hoy controlada: CA-46.1 (aviso #1 el día exacto con `RevisionDeSuspensionVencida`), aún no vence, primer aviso con atraso (3 días tarde), CA-46.2 (indefinida nunca avisa), CA-46.3 (resuelta no avisa), no repetir antes de 7 días, un solo aviso por día, intervalo configurable; verificar que fallan (rojo)
- [x] 1.2 Escribir las pruebas de la repetición: CA-46.4 (avisos #1, #2 y #3 los días 0, 7 y 14, con `informarADireccion` solo en el tercero y en los siguientes), `diasSuspendida` correcto, FA-5 (el evento conserva el tipo pausa solicitada); verificar que fallan
- [x] 1.3 Implementar `RevisionDeSuspension`, `PoliticaDeAvisos`, `DecisionDeAviso`, `RevisionDeSuspensionErrors` y el evento `RevisionDeSuspensionVencida`; verificar que las pruebas de 1.1 y 1.2 pasan
- [x] 1.4 Escribir las pruebas e implementar `PosponerRevision` (FA-4: reinicia el contador y no avisa hasta la nueva fecha; acepta una fecha sobre una suspensión indefinida; sobre una resuelta → `RevisionDeSuspension.YaResuelta`) y `Resolver` idempotente; verificar que pasan

## 2. Aplicación: consumidores, comando y consulta

- [x] 2.1 Definir los puertos `IRevisionDeSuspensionRepository`, `IRevisionesDeSuspensionQueries`, `IAlertasDeRevisionRepository` e `IContextoDeBecaPort`, el DTO `AlertaDeRevisionDto` y la implementación `ActorDelSistema` de `IUsuarioActual`; verificar con `dotnet build`
- [x] 2.2 Escribir las pruebas de los manejadores de eventos con NSubstitute: `BecaSuspendida` (registra; indefinida con fecha nula; duplicado ignorado), `FechaDeRevisionModificada`, `BecaReactivada`, `BecaRevocada` y `BecaConcluida` (resuelven), evento con versión anterior ignorado; implementarlos y verificar que pasan
- [x] 2.3 Escribir las pruebas de `RegistrarAvisoDeRevisionVencidaHandler`: CA-46.1 y CA-46.4 de punta a punta con dobles, el contexto de la beca falla → error y el contador no sube, `NoAvisar` no escribe nada, FA-5 pide verificar el estatus académico; implementar y verificar que pasan
- [x] 2.4 Escribir las pruebas de `AlertarRevisionesDeSuspensionService`: usa el `hoy` de `IReloj`, una suspensión que falla no detiene las demás ni cuenta un aviso, solo avisa si la réplica muestra la beca Suspendida; implementar y verificar que pasan
- [x] 2.5 Escribir las pruebas e implementar la consulta `ObtenerAlertasDeRevisionDeSuspension` (alcance por programas a cargo, solo suspensiones Vigentes, alerta de una resuelta no aparece); verificar que pasan
- [x] 2.6 Verificar con una prueba de aplicación que CA-46.5 se cumple: ningún manejador ni el servicio de avisos modifica `becas_para_pagos.estado` ni los desembolsos

## 3. Infraestructura

- [x] 3.1 Crear la migración (`revisiones_de_suspension`, `alertas_de_revision_de_suspension` y la clave `(manejador, evento_id)` de `eventos_procesados`) y verificar con `dotnet ef database update`; si la HU-45 ya usaba solo `evento_id`, ajustar sus consumidores y repetir sus pruebas
- [x] 3.2 Implementar los repositorios, la consulta de candidatas (suspensión Vigente, fecha ≤ hoy, réplica Suspendida, sin aviso hoy) y el contexto de lectura; verificar con pruebas de integración (Testcontainers) la selección con datos sembrados y que dos corridas simultáneas del mismo aviso producen un solo aviso (`xmin`)
- [x] 3.3 Registrar los consumidores de `BecaSuspendida` (segundo manejador), `FechaDeRevisionModificada`, `BecaReactivada` y `BecaRevocada` en el despachador de entrada con reintentos y `eventos_procesados`; verificar con una prueba de integración que un evento duplicado o fuera de orden no cambia nada
- [x] 3.4 Implementar el trabajo recurrente de Hangfire (`AVISOS_HORA`, `FUNDACION_ZONA_HORARIA`) y `ContextoDeBecaAdapter` (consultas internas a Programas y al servicio dueño del perfil) con su versión simulada (solo `Development` y pruebas; el servicio no arranca en producción sin la configuración real); verificar con un servidor HTTP simulado
- [x] 3.5 Verificar con una prueba de integración, con un reloj falso que avanza 14 días, CA-46.4 completo: 3 avisos, 3 filas de `RevisionDeSuspensionVencida` en la bitácora (actor sistema) y 3 mensajes de outbox, el tercero con `informarADireccion`
- [x] 3.6 Verificar con pruebas de integración que si falla la inserción en la bitácora el contador no sube y la alerta no queda guardada, y que una falla de la notificación del outbox no revierte el aviso

## 4. API y autorización

- [x] 4.1 Implementar `AlertasDeRevisionController` con `GET /api/desembolsos/alertas/revision-de-suspension`, la política de Coordinador con verificación en dos pasos y el alcance por programa; verificar `401` sin token y `403` para Becario y para Coordinador sin `otp`
- [x] 4.2 Verificar con pruebas de API (Testcontainers) el panel con dos programas a cargo y alertas de tres (solo ve las suyas) y que una alerta resuelta desaparece
- [x] 4.3 Agregar a `.env.example` las claves nuevas sin valores (`AVISOS_HORA`, `FUNDACION_ZONA_HORARIA`, `ENLACE_BECA_PLANTILLA`) y la sección `AvisosDeSuspension` de configuración; documentar el endpoint con Swagger

## 5. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)

- [x] 5.1 Implementar `Beca.PosponerRevisionDeSuspension` (fecha futura, actualización de `Suspension` vigente, publicación de `FechaDeRevisionModificada`) y sus pruebas unitarias en `Ascenso.GestionDeBecas.Domain`
- [x] 5.2 Implementar el handler `PosponerRevisionDeSuspension` y el endpoint `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` (`Coordinador` + 2FA, alcance por programa)

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno (CA-46.1 a CA-46.5, FA-1 a FA-5, atraso, desorden y bitácora) está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 6.2 Ejecutar `openspec validate hu46-alerta-de-revision-de-suspension --strict` y verificar que pasa

## Verificación de integración entre áreas

- [x] Acordar y verificar el contrato de consulta interna por programaId y personaId para IContextoDeBecaPort.
- [x] Verificar una segunda suspensión con eventos tardíos de la primera, una posposición entregada antes del alta y el cierre por BecaConcluida.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu46-alerta-de-revision-de-suspension`.
- `openspec archive hu46-alerta-de-revision-de-suspension`.
