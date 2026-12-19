# Tasks: HU-47 Reactivar una beca y reanudar sus desembolsos

Referencias: `design.md` (decisiones 1 a 4), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `ReanudarDetenidos`: CA-47.1 (2 Detenidos → Programados), CA-47.4 (Detenido de periodo cerrado → Cancelado), FA-3 (fecha vencida → hoy), los Pagados no cambian; implementar y verificar que pasan

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de `BecaReactivadaHandler` con NSubstitute: evento duplicado, evento fuera de orden, actualización de la réplica, varios calendarios de la beca; implementar y verificar que pasan

## 3. Infraestructura

- [x] 3.1 Registrar el consumidor de `BecaReactivada` en el despachador de entrada
- [x] 3.2 Verificar con pruebas de integración (Testcontainers) que reanuda y cancela según el periodo, que entregado dos veces se procesa una sola vez, que deja su bitácora y que, si la bitácora falla, no se aplica ningún cambio
- [x] 3.3 Verificar con una prueba de integración que `DesembolsoCancelado` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)

- [x] 4.1 Escribir pruebas unitarias e implementar `VerificacionDeMatricula` y `Beca.Reactivar` (INV-BEC-05, RD-16, CA-47.2, CA-47.3: solo desde `Suspendida`, matrícula vigente, justificación, resuelve suspensión y publica `BecaReactivada`)
- [x] 4.2 Implementar el handler `ReactivarBeca` (`IConflictoDeInteresPort`, verificación de matrícula vía `IProveedorEstatusAcademico` o constancia, bloqueo de `Beca`, bitácora y outbox) y exponer `POST /api/seguimiento/becas/{becaId}/reactivar` con `Coordinador` + 2FA y alcance por programa

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu47-reanudacion-de-desembolsos-por-reactivacion --strict` y verificar que pasa

## Verificación de integración entre áreas

- [x] Validar periodoVigente y periodoAcademicoId del evento y probar la ausencia de esos datos y la entrega antes de BecaSuspendida.
- [x] Implementar y probar en Programas la liberación parcial idempotente por periodo cerrado, conservando el cupo y el monto pagado, incluso si la cancelación llega después del cierre de la reserva.

- [x] Comprobar los avisos al becario y el resumen agrupado para los administradores financieros, sin duplicados.
- [x] Verificar que el historial y la réplica de compromisos conservan los estados terminales ante una reactivación tardía.
- [x] Probar la versión financiera de renovación, la posposición intermedia y la reactivación desde una suspensión de beca renovada.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu47-reanudacion-de-desembolsos-por-reactivacion`.
- `openspec archive hu47-reanudacion-de-desembolsos-por-reactivacion`.
