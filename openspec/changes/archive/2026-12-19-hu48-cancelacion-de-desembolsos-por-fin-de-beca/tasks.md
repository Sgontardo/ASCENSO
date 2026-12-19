# Tasks: HU-48 Revocar una beca y cancelar los desembolsos por fin de beca

Referencias: `design.md` (decisiones 1 a 5), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `CancelarPendientesPorFinDeBeca`: CA-48.1 (2 Programados → Cancelados, el Pagado se conserva), Detenidos, Devueltos sin resolver, conclusión; implementar con `DesembolsoCancelado` por cada uno y verificar que pasan

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de `CancelarDesembolsosDeBecaTerminada` con NSubstitute: CA-48.7 (beca Otorgada sin desembolsos), evento duplicado, evento fuera de orden, estado final (ignora una reactivación posterior), varios calendarios; implementar y verificar que pasan
- [x] 2.2 Reutilizar el conciliador de HU-43 y verificar su conexión al procesamiento de revocación y conclusión con el instante del evento
- [x] 2.3 Verificar que el flujo de suspensión incorporado en HU-45 reutiliza el mismo conciliador

## 3. Infraestructura

- [x] 3.1 Reutilizar el esquema de conciliaciones de HU-43 y verificar la persistencia con el flujo terminal
- [x] 3.2 Registrar los consumidores de `BecaRevocada` y `BecaConcluida` en el despachador de entrada
- [x] 3.3 Verificar con pruebas de integración (Testcontainers) la cancelación, la conservación de los Pagados, la conciliación, la idempotencia y que, si la bitácora falla, no se aplica ningún cambio
- [x] 3.4 Verificar con una prueba de integración que `DesembolsoCancelado` llega al outbox y que la notificación a finanzas solo se publica si el cambio se confirmó

## 4. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)

- [x] 4.1 Implementar y probar Beca.Revocar como operación compartida con HU-55; implementar RevocarBeca con conflicto de interés, OTP ligado a la huella, bloqueo, bitácora y BecaRevocada por outbox
- [x] 4.2 Exponer `POST /api/seguimiento/becas/{becaId}/revocar` con autorización `Coordinador` + 2FA y alcance por programa; verificar pruebas de integración (CA-48.1 a CA-48.7, OTP inválido, conflicto de interés y estado final)

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu48-cancelacion-de-desembolsos-por-fin-de-beca --strict` y verificar que pasa

## Verificación de integración entre áreas

- [x] Verificar el cierre por BecaRevocada existente e incorporar el cierre por BecaConcluida en Programas.
- [x] Probar con Programas duplicados, ambos órdenes entre cierre y cancelación parcial, una beca sin calendario y un pago confirmado antes del cierre cuya notificación llega después; comprobar saldo, cupo y pagos registrados.

## Trazabilidad de las pruebas de Backend

| Escenarios | Pruebas |
|---|---|
| CA-48.1 y CA-48.2, suspensión vigente y Detenidos | BecaRevocarTests, CancelarPendientesPorFinDeBecaTests, AlertasDeRevisionApiTests |
| CA-48.3 y CA-48.6, FA-1 a FA-3, autorización y consumo del OTP | RevocarBecaTests, RevocarBecaConOtp, ServicioOtpRevocacionTests |
| CA-48.4 y FA-5, estados finales y versiones desordenadas | BecaRevocarTests, CancelarDesembolsosDeBecaTerminadaTests, SuspensionDeBecaTests, FinDeBecaPersistenciaYConcurrenciaTests |
| CA-48.5 y FA-4, pago concurrente, confirmación anterior y posterior | Pago_y_cambio_de_estado_releen_tras_el_bloqueo, ConciliadorDePagosTests |
| CA-48.7 y FA-6, Otorgada, cierre operativo y reintento tras 409 | RevocarBecaConOtp, FinDeBecaPersistenciaYConcurrenciaTests, BecaRevocadaPorElArea5_NoAdmiteCarga |
| Conclusión, fallidos, devueltos, varios periodos, duplicados y rollback de bitácora u outbox | CancelarPendientesPorFinDeBecaTests, FinDeBecaRevierteTodoYReintentaUnaVez |
| Cierres, liberación parcial en ambos órdenes y pago tardío | ReservasDePresupuestoTests, FinDeBecaConParcialYPagoTardio |
| Aviso legal, resumen y conciliación | CatalogoDeNotificacionesTests, FinDeBecaGeneraAvisosLegalesResumenYConciliacionSinDuplicados |

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu48-cancelacion-de-desembolsos-por-fin-de-beca`.
- `openspec archive hu48-cancelacion-de-desembolsos-por-fin-de-beca`.
