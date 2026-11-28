# Tasks: HU-48 (lado financiero) Cancelar los desembolsos de una beca revocada o concluida

Referencias: `design.md` (decisiones 1 a 4), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `CancelarPendientesPorFinDeBeca`: CA-48.1 (2 Programados → Cancelados, el Pagado se conserva), Detenidos, Devueltos sin resolver, conclusión; implementar con `DesembolsoCancelado` por cada uno y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de `CancelarDesembolsosDeBecaTerminada` con NSubstitute: CA-48.7 (beca Otorgada sin desembolsos), evento duplicado, evento fuera de orden, estado final (ignora una reactivación posterior), varios calendarios; implementar y verificar que pasan
- [ ] 2.2 Escribir las pruebas e implementar `ConciliadorDePagosPosteriores`: pago a T + 2 s → `PagoPosteriorAlCambioDeEstado`, pago a T − 2 s → nada; verificar que pasan
- [ ] 2.3 Hacer que el manejador de `BecaSuspendida` (HU-45) use el mismo `ConciliadorDePagosPosteriores` y verificar con su prueba

## 3. Infraestructura

- [ ] 3.1 Crear la migración de `conciliaciones_pendientes` y verificar con `dotnet ef database update`
- [ ] 3.2 Registrar los consumidores de `BecaRevocada` y `BecaConcluida` en el despachador de entrada
- [ ] 3.3 Verificar con pruebas de integración (Testcontainers) la cancelación, la conservación de los Pagados, la conciliación, la idempotencia y que, si la bitácora falla, no se aplica ningún cambio
- [ ] 3.4 Verificar con una prueba de integración que `DesembolsoCancelado` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Verificación de la HU

- [ ] 4.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 4.2 Ejecutar `openspec validate 2026-11-24-hu48-cancelacion-de-desembolsos-por-fin-de-beca --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu48-cancelacion-de-desembolsos-por-fin-de-beca`.
- `openspec archive 2026-11-24-hu48-cancelacion-de-desembolsos-por-fin-de-beca`.