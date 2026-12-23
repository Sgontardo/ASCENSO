## 1. Pruebas primero (fase roja)

> Estándar: xUnit + NSubstitute + FluentAssertions (+ Testcontainers en integración), sin Moq, nombres `Metodo_Escenario_ResultadoEsperado`.

- [x] 1.1 Comunicaciones (`Seguridad/PoliticasExplicitasApiTests`): `401` sin token, `403` con cuenta de servicio y `403` con rol fuera de la política en los 8 endpoints de consultas y notificaciones.
- [x] 1.2 Reportería (`Seguridad/PoliticasExplicitasApiTests`): `401`, `403` con cuenta de servicio y `403` con `Postulante` en los 4 endpoints de consentimiento; propietario: otro becario recibe `403`.
- [x] 1.3 Administración (`Autorizacion/MisPermisosApiTests`): `403` con cuenta de servicio y `200` con `Postulante`.
- [x] 1.4 Unitarias de los validadores de Comunicaciones y Reportería y del código conservado en `ValidacionBehavior`.
- [x] 1.5 Confirmar la fase roja (las pruebas de política se escribieron antes del código; la corrida se hizo junto con la implementación porque el SDK no estaba en el PATH).

## 2. Políticas explícitas

- [x] 2.1 Declarar `PoliticaSolicitante` y `PoliticaUsuarioDelPortal` en `ClaimsDeAscenso` y `ConfiguracionDeSeguridad` de Comunicaciones; aplicarlas en `ConsultasController` y `NotificacionesController`.
- [x] 2.2 Declarar `PoliticaBecario` en Reportería y aplicarla en `ConsentimientoController`.
- [x] 2.3 Declarar `PoliticaUsuarioDelPortal` en Administración y aplicarla en `MisPermisosController`.

## 3. Validadores

- [x] 3.1 `ValidacionBehavior` de Comunicaciones y Reportería conserva el código `Validacion.*` del validador.
- [x] 3.2 Validadores de Comunicaciones (consultas, notificaciones y política de comunicación).
- [x] 3.3 Validadores de Reportería (bitácora, línea de tiempo, consentimiento, auditoría externa, impacto, panel y consolidado) y retiro de las comprobaciones de forma duplicadas en los handlers.

## 4. Verificación

- [x] 4.1 `dotnet build` y `dotnet test` de Comunicaciones, Reportería y Administración (unitarias, arquitectura e integración).
- [x] 4.2 `openspec validate area6-7-politicas-explicitas-y-validadores`.
