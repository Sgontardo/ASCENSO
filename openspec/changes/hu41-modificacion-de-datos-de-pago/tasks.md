# Tasks: HU-41 Modificar los datos de pago con código de un solo uso

Referencias: `design.md` (decisiones 1 a 6), `docs/ddd/area-4/07-agregado-datos-de-pago.md` y `docs/ddd/area-4/12-consistencia-y-concurrencia.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `ComprobanteOtp` (`Exigir` con otra operación o actor → fallo) e implementarlo en `Domain/Comun`; verificar que pasan
- [ ] 1.2 Escribir las pruebas de `DatosDePagoDelBecario.Modificar`: CA-41.1 (el historial conserva la 1234, la vigente es la 9876, `DatosDePagoModificados` con los últimos 4 de ambas), sin comprobante → `DatosDePago.OtpRequerido`, formato inválido → sin cambios; implementar y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Definir los puertos `IServicioOtp` e `IRegistroDeSeguridad`, y el cálculo de la huella; verificar con `dotnet build`
- [ ] 2.2 Escribir las pruebas de `SolicitarModificacionDeDatosDePagoHandler`: FA-1 (formato inválido no envía código), el actor del código es quien llama; implementar comando, validador y handler; verificar que pasan
- [ ] 2.3 Escribir las pruebas de `ConfirmarModificacionDeDatosDePagoHandler`: CA-41.1, CA-41.5 (finanzas), FA-2, FA-3, CA-41.3, CA-41.4, código de otro actor o con otra huella; implementar y verificar que pasan

## 3. Infraestructura

- [ ] 3.1 Crear la migración de `datos_de_pago_historial` y el mapeo; verificar con `dotnet ef database update`
- [ ] 3.2 Implementar `ServicioOtpIdentidad` (HTTP, `IDENTIDAD_URL`) y `ServicioOtpSimulado` (vigencia 5 min, 3 intentos, uso único; solo `Development` y pruebas); verificar con pruebas de integración de los escenarios CA-41.2, CA-41.3 y CA-41.4
- [ ] 3.3 Implementar `RegistroDeSeguridad` con transacción propia; verificar con una prueba de integración que `VerificacionFallida` persiste aunque se revierta la modificación, y que `DatosDePagoModificados` no deja fila si el cambio se revierte
- [ ] 3.4 Verificar con una prueba de integración que `DatosDePagoModificados` llega al outbox y que el aviso solo se publica si el cambio se confirmó

## 4. API y autorización

- [ ] 4.1 Implementar los cuatro endpoints de `design.md` (decisión 4) con las políticas `Becario` y `AdministradorFinanciero`; verificar los escenarios de rol sin permiso y de finanzas sin verificación en dos pasos (`403`)
- [ ] 4.2 Verificar con pruebas de API (Testcontainers) el flujo CA-41.1 y CA-41.5 de punta a punta, y el `409` de dos modificaciones simultáneas
- [ ] 4.3 Agregar `IDENTIDAD_URL` a `.env.example` y documentar los endpoints con Swagger

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 5.2 Ejecutar `openspec validate 2026-11-24-hu41-modificacion-de-datos-de-pago --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu41-modificacion-de-datos-de-pago`.
- `openspec archive 2026-11-24-hu41-modificacion-de-datos-de-pago`.