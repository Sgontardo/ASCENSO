# Tasks: HU-47 (lado financiero) Reanudar los desembolsos de una beca reactivada

Referencias: `design.md` (decisiones 1 a 3), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `ReanudarDetenidos`: CA-47.1 (2 Detenidos → Programados), CA-47.4 (Detenido de periodo cerrado → Cancelado), FA-3 (fecha vencida → hoy), los Pagados no cambian; implementar y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de `BecaReactivadaHandler` con NSubstitute: evento duplicado, evento fuera de orden, actualización de la réplica, varios calendarios de la beca; implementar y verificar que pasan

## 3. Infraestructura

- [ ] 3.1 Registrar el consumidor de `BecaReactivada` en el despachador de entrada
- [ ] 3.2 Verificar con pruebas de integración (Testcontainers) que reanuda y cancela según el periodo, que entregado dos veces se procesa una sola vez, que deja su bitácora y que, si la bitácora falla, no se aplica ningún cambio
- [ ] 3.3 Verificar con una prueba de integración que `DesembolsoCancelado` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Verificación de la HU

- [ ] 4.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 4.2 Ejecutar `openspec validate 2026-11-24-hu47-reanudacion-de-desembolsos-por-reactivacion --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu47-reanudacion-de-desembolsos-por-reactivacion`.
- `openspec archive 2026-11-24-hu47-reanudacion-de-desembolsos-por-reactivacion`.