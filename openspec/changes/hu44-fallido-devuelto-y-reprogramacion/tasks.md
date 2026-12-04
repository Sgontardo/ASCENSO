# Tasks: HU-44 Registrar un desembolso fallido o devuelto y reprogramarlo

Referencias: `design.md` (decisiones 1 a 5), `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`. Pruebas **antes** que el código (TDD).

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `RegistrarFalla`: CA-44.2 (Fallido, desembolsado intacto), desde un estado distinto de Programado → fallo; implementar con `DesembolsoFallido`; verificar que pasan
- [ ] 1.2 Escribir las pruebas de `RegistrarDevolucion`: CA-44.1, FA-2 (sin motivo), monto devuelto > pagado, desde un estado distinto de Pagado; implementar con `DesembolsoDevuelto`; verificar que pasan
- [ ] 1.3 Escribir las pruebas de `Reprogramar`: CA-44.3 (nuevo Programado de 300 referencia al original), CA-44.4 (Fallido nunca vuelve a Programado), FA-3 (beca Suspendida → Detenido), CA-44.5 (beca Revocada → cancelar), tope superado; implementar `Reprogramar` y `PendientesDeResolver` y verificar que pasan

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas e implementar `RegistrarFallaDeDesembolsoHandler`, `RegistrarDevolucionHandler` y `ReprogramarDesembolsoHandler` con NSubstitute (estado de la beca desde la réplica); verificar que pasan
- [ ] 2.2 Implementar la consulta `ObtenerDesembolsosPorResolver` y verificar CA-44.6 y la bandeja con pruebas de aplicación

## 3. Infraestructura

- [ ] 3.1 Crear la migración de los campos de falla y devolución y verificar con `dotnet ef database update`
- [ ] 3.2 Verificar con pruebas de integración (Testcontainers) que cada operación deja su bitácora y su mensaje en outbox (`DesembolsoFallido`, `DesembolsoDevuelto`, `DesembolsoReprogramado`, `DesembolsoCancelado`) y que una rechazada no deja ninguna
- [ ] 3.3 Implementar los manejadores del outbox que notifican al Becario el motivo y la acción esperada; verificar con una prueba de integración

## 4. API y autorización

- [ ] 4.1 Implementar los cuatro endpoints de `design.md` (decisión 4) con la política `AdministradorFinanciero`; verificar `403` para otros roles y para finanzas sin verificación en dos pasos
- [ ] 4.2 Verificar con pruebas de API (Testcontainers) los escenarios CA-44.1 a CA-44.6 de punta a punta, y documentar los endpoints con Swagger

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 5.2 Ejecutar `openspec validate 2026-11-24-hu44-fallido-devuelto-y-reprogramacion --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu44-fallido-devuelto-y-reprogramacion`.
- `openspec archive 2026-11-24-hu44-fallido-devuelto-y-reprogramacion`.