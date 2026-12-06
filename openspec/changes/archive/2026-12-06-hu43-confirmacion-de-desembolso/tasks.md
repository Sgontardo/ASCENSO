# Tasks: HU-43 Confirmar un desembolso pagado con código de un solo uso

Referencias: `design.md` (decisiones 1 a 7), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` y `12-consistencia-y-concurrencia.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `ConfirmarPago`: CA-43.1 (Pagado + `DesembolsoPagado`), CA-43.2 (350 > 300), fecha futura, FA-1 (datos incompletos), beca no habilitada (CA-43.3), sin comprobante, desembolso ya Pagado; verificar que fallan (rojo)
- [x] 1.2 Escribir las pruebas del pago parcial (CA-43.6: Pagado de 200 y Programado de 100 con la misma fecha, y `PagoParcialSinConfirmar`); implementar `ConfirmarPago`, `DatosDelPago`, `EstadoBecaParaPagos` y los errores; verificar que pasan

## 2. Aplicación

- [x] 2.1 Definir los puertos `IConsultaEstadoBeca` (con `EstadoParaPagos`), `IConciliacionDePagosRepository` y `IDatosDePagoDelConvenioPort`; verificar con `dotnet build`
- [x] 2.2 Escribir las pruebas de `SolicitarConfirmacionDeDesembolsoHandler` (valida antes de enviar el código, FA-1 y FA-2) e implementarlo; verificar que pasan
- [x] 2.3 Escribir las pruebas de `ConfirmarDesembolsoHandler` con NSubstitute: orden OTP → consulta a Seguimiento → transacción, CA-43.3, Seguimiento caído (`EstadoDeBecaNoVerificable`), CA-43.4, FA-5, FA-6, CA-41.6 (datos vigentes al confirmar); implementar y verificar que pasan
- [x] 2.4 Escribir las pruebas e implementar el servicio de conciliación (`PagoPosteriorAlCambioDeEstado`) listo para invocarse desde los manejadores de eventos de cambio de estado (`hu45`/`hu48`); verificar que pasan
- [x] 2.5 Implementar la consulta `ObtenerDesembolsosProgramados` (filtro por fecha y programa); verificar con pruebas de aplicación

## 3. Infraestructura

- [x] 3.1 Crear la migración (campos de pago en `desembolsos`, tabla de conciliaciones) y verificar con `dotnet ef database update`
- [x] 3.2 Implementar el bloqueo de fila del calendario en `CalendarioDesembolsosRepository.ObtenerPorDesembolsoConBloqueo`; verificar con una prueba de integración que dos confirmaciones simultáneas producen un solo efecto (CA-43.5)
- [x] 3.3 Implementar `ConsultaEstadoBecaSeguimiento.EstadoParaPagos` (HTTP con tiempo de espera y sin reintentos) y su versión simulada; verificar con un servidor HTTP simulado que un fallo produce `EstadoDeBecaNoVerificable`
- [x] 3.4 Verificar con pruebas de integración que una confirmación deja su bitácora (usuario, fecha, monto, referencia, destinatario) y su `DesembolsoPagado` en outbox, que una rechazada no deja ninguna y que la bitácora no es editable (CA-43.7)

## 4. API y autorización

- [x] 4.1 Implementar `DesembolsosController` con los tres endpoints de `design.md` (decisión 7), la política `AdministradorFinanciero` y los códigos `422`, `409`, `503` y `403`
- [x] 4.2 Verificar con pruebas de API (Testcontainers) el flujo CA-43.1 de punta a punta, CA-43.2, CA-43.4, CA-43.5 y el `403` de roles sin permiso
- [x] 4.3 Agregar `SEGUIMIENTO_URL` (tiempo de espera) a `.env.example` y documentar los endpoints con Swagger

## 5. Verificación de la HU

- [x] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 5.2 Ejecutar `openspec validate hu43-confirmacion-de-desembolso --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu43-confirmacion-de-desembolso`.
- `openspec archive hu43-confirmacion-de-desembolso`.