# Tasks: HU-56 Solicitar la renovación de la beca

Referencias: `design.md` y `docs/ddd/area-5/06`, `08`, `10`, `11`, `12`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `VentanaDeRenovacion` y `ResultadoDeReserva`; implementar y verificar
- [ ] 1.2 Escribir las pruebas de `Beca.SolicitarRenovacion`: CA-56.1 a CA-56.4, duplicada, desde Renovada, Suspendida, la reserva nace `ReservaSolicitada`; implementar y verificar
- [ ] 1.3 Escribir las pruebas de `Beca.RegistrarResultadoDeReserva` (`Reservado`, `SinReserva`, idempotente, `MontoPendienteDeCalcular`); implementar y verificar

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas e implementar `SolicitarRenovacion` y la consulta de renovación con NSubstitute e `IReloj`
- [ ] 2.2 Escribir las pruebas e implementar los manejadores de `PresupuestoReservado`, `ReservaDePresupuestoRechazada` (con advertencia al Coordinador) y `VentanaDeRenovacionAbierta`
- [ ] 2.3 Implementar las notificaciones al Becario, al Coordinador y a la Dirección (costo faltante)

## 3. Infraestructura

- [ ] 3.1 Crear la migración (`renovaciones`, `ventanas_de_renovacion`) y los mapeos; verificar con pruebas de integración que una solicitud y su bitácora se guardan en la misma transacción y que dos solicitudes simultáneas dejan una
- [ ] 3.2 Extender `ConfiguracionDelProgramaHttp` (mínimo de renovación y costo del periodo siguiente; `DuracionEnPeriodos` ya proviene de `OfertaAceptada` y vive en `Beca`)

## 4. API y autorización

- [ ] 4.1 Implementar los endpoints de la decisión 4 con la política `Becario`; verificar de punta a punta CA-56.1 a CA-56.5

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [ ] 5.2 Ejecutar `openspec validate hu56-solicitud-de-renovacion --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu56-solicitud-de-renovacion`.
- `openspec archive hu56-solicitud-de-renovacion`.
