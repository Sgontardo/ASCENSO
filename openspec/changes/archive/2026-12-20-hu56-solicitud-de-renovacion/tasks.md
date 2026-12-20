# Tasks: HU-56 Solicitar la renovación de la beca

Referencias: `design.md` y `docs/ddd/area-5/06`, `08`, `10`, `11`, `12`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `VentanaDeRenovacion` y `ResultadoDeReserva`; implementar y verificar
- [x] 1.2 Escribir las pruebas de `Beca.SolicitarRenovacion`: CA-56.1 a CA-56.4, duplicada, desde Renovada, Suspendida, la reserva nace `ReservaSolicitada`; implementar y verificar
  - [x] Persistir y rehidratar la solicitud para una beca activa, con validación de ventana y deduplicación por periodo. Verificar el registro de `RenovacionSolicitada` mediante la unidad de trabajo.
- [x] 1.3 Escribir las pruebas de `Beca.RegistrarResultadoDeReserva` (`Reservado`, `SinReserva`, idempotente, `MontoPendienteDeCalcular`); implementar y verificar

## 2. Aplicación

- [x] 2.1 Escribir las pruebas e implementar `SolicitarRenovacion` y la consulta de renovación con NSubstitute e `IReloj`
- [x] 2.2 Verificar el registro idempotente de la respuesta HTTP, el aviso por rechazo y el manejo de `VentanaDeRenovacionAbierta`.
- [x] 2.3 Implementar las notificaciones al Becario, al Coordinador y a la Dirección (costo faltante)

## 3. Infraestructura

- [x] 3.1 Crear la migración (`renovaciones`, `ventanas_de_renovacion`) y los mapeos; verificar con pruebas de integración que una solicitud y su bitácora se guardan en la misma transacción y que dos solicitudes simultáneas dejan una
- [x] 3.2 Extender `ConfiguracionDelProgramaHttp` para el costo del periodo siguiente y reutilizar la duración que `Beca` conserva de la oferta local.
- [x] 3.3 Implementar el adaptador de reservas HTTP y la recuperación de resultados desconocidos según D6.

## 4. API y autorización

- [x] 4.1 Implementar los endpoints de la decisión 4 con la política `Becario`; verificar de punta a punta CA-56.1 a CA-56.5
  - [x] Exponer la consulta de renovaciones persistidas por beca. Verificar la autorización del titular y el rechazo de solicitudes anónimas, roles ajenos y otros becarios.
  - [x] Recibir la solicitud por API, persistirla y usar su identificador para la reserva idempotente. Verificar con Keycloak y Programas en Compose usando un contexto de ensayo.

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu56-solicitud-de-renovacion --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar por contrato HTTP la reserva confirmada, el rechazo y el timeout con resultado desconocido. Comprobar que la solicitud persiste y que recuperar el mismo intento no duplica el compromiso.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu56-solicitud-de-renovacion`.
- `openspec archive hu56-solicitud-de-renovacion`.
