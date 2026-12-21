## 1. Fase roja TDD — Pruebas nuevas antes de implementar

- [x] 1.1 Agregar prueba de integración `src/Comunicaciones/tests/Ascenso.Comunicaciones.Integration.Tests/Bitacora/RegistroDeBitacoraOutboxTests.cs` verificando que una decisión confirmada encola tanto el evento de dominio como exactamente un `MensajeDeOutbox` con `Tipo = "RegistroDeBitacora"` (formato §10.1 con `eventoId` de origen) y que `DespachadorDeOutbox` lo publica a `IPublicadorDeIntegracion` sin intentar deserializarlo como evento local.
- [x] 1.2 Agregar pruebas unitarias de autorización dinámica (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) verificando permisos `ConfigurarComunicacionesDelPrograma` y `ResponderConsultas`, tipo `PersonalInterno`, alcance por programa, revocación inmediata (I-T4), conflictos/alternos combinados, `AdministradorFinanciero` solo derivadas y propagación de `503`.
- [x] 1.3 Agregar pruebas de integración `Seguridad/AutorizacionDinamicaTests.cs` cubriendo `PersonalInterno` con 2FA en `PoliticaDeComunicacionController` y `ConsultasController`, revocación inmediata en la siguiente operación, `404` para `Postulante`/`Becario` en consultas ajenas vs `403` para personal, `503` cuando `IAutorizacion` falla, y rechazo de `Autorizacion:UsarSimulado=true` y `DirectorioDeDestinatarios:UsarSimulado=true` fuera de `Development`.
- [x] 1.4 Agregar pruebas de integración `Notificaciones/DirectorioDeDestinatariosHttpTests.cs` verificando `GET /internos/usuarios/{id}/contacto`, cabecera `Authorization: Bearer` obtenida por `client_credentials`, mapeo de `Tipo` (`Postulante`/`Becario`/`Interno`) y preservación de `activo: false`, caché corta controlada con `IReloj`, `404` → lista vacía sin cachear, `401`/`403`/`500`/timeout → `Integracion.DirectorioDeDestinatariosNoDisponible` sin cachear, invalidación de token ante `401` y clases pendientes (`Postulante`, `Becario`, `CoordinadorDelPrograma`, `Rol`).
- [x] 1.5 Confirmar que las pruebas nuevas fallan antes de implementar (fase roja TDD).

## 2. Bitácora consolidada en outbox (C3)

- [x] 2.1 Actualizar `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Persistencia/UnidadDeTrabajo.cs` para encolar `MensajeDeOutbox` con `Tipo = "RegistroDeBitacora"` (`Id = Guid.NewGuid()`, `eventoId`, `evento`, `agregado`, `actorId`, `actorRol`, `ocurridoEn`, `datos`) en la misma transacción por cada evento de dominio confirmado.
- [x] 2.2 Actualizar `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Mensajeria/DespachadorDeOutbox.cs` para omitir `Deserializar` y manejadores locales cuando `mensaje.Tipo == "RegistroDeBitacora"`, publicándolo por `IPublicadorDeIntegracion` antes de marcar `ProcesadoEn`.

## 3. Autorización dinámica en Comunicaciones (C5 · HU-76 / HU-77)

- [x] 3.1 Crear `src/Comunicaciones/Ascenso.Comunicaciones.Application/Abstracciones/Autorizacion.cs` (`IAutorizacion`, `ContextoDeAcceso`, `PermisosDeComunicaciones`, `AutorizacionErrors.NoDisponible`) y `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Autorizacion/AdaptadoresDeAutorizacion.cs` (`AutorizacionHttp` sin caché local, `AutorizacionSimulada` con `Asignar`/`Configurar`, `AutorizacionNoDisponible`).
- [x] 3.2 Añadir `RolPersonalInterno` y `PoliticaPersonal` en `ClaimsDeAscenso.cs`, registrar `PoliticaPersonal` en `ConfiguracionDeSeguridad.cs` (exigiendo 2FA) e incluir `RolPersonalInterno` en `ContextoDeUsuarioMiddleware.cs`.
- [x] 3.3 Actualizar `PoliticaDeComunicacionController.cs` a `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]`, `ManejadorDeConsultaDePolitica` (`ConsultasDeRecordatorios.cs`) y `ManejadoresDeRecordatorios.PuedeConfigurar` (`ComandosDeRecordatorios.cs`) para validar `ConfigurarComunicacionesDelPrograma` y alcance vía `IAutorizacion`.
- [x] 3.4 Actualizar `ConsultasController.cs` (`Bandeja`, `Responder`, `Derivar`) a `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` y migrar `AccesoAConsultas.cs` y `CasosDeConsultas.cs` a `IAutorizacion` (`ResponderConsultas`, combinación de conflictos/alternos locales y remotos, `AdministradorFinanciero` solo derivadas sin re-derivar, `404` para `Postulante`/`Becario`/`BecarioA` en consulta ajena y `403` para personal).
- [x] 3.5 Actualizar `Program.cs` para bloquear `Autorizacion:UsarSimulado` y `DirectorioDeDestinatarios:UsarSimulado` fuera de `Development`, registrar `IAutorizacion` en `DependencyInjection.cs` y ajustar `ApiDePrueba.cs` + constructores en `ManejadoresDeRecordatoriosTests.cs` y `DesactivacionDeEvaluadorTests.cs` (sin añadir `Moq`).

## 4. Adaptador HTTP de contactos y token M2M (Tarea 2.1)

- [x] 4.1 Implementar `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Seguridad/AutenticacionDeServicio.cs` (`ProveedorDeTokenDeServicio` y `ManejadorTokenDeServicio`) siguiendo el patrón de `Ascenso.Desembolsos`, con fail-closed fuera de `Development` cuando faltan credenciales M2M y compatibilidad local sin cabecera en `Development`.
- [x] 4.2 Implementar `DirectorioDeDestinatariosHttp` en `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Notificaciones/DirectorioDeDestinatarios.cs` y conectarlo en `DependencyInjection.cs` (respetando precedencia: simulado → HTTP si hay URL → no disponible).
- [x] 4.3 Actualizar únicamente el servicio `comunicaciones` en `docker-compose.yml` añadiendo `COMUNICACIONES_ADMINISTRACION_URL`, `COMUNICACIONES_ADMINISTRACION_CLIENT_ID` y `depends_on: administracion`, sin secretos.

## 5. Verificación, sincronización y archivado OpenSpec

- [x] 5.1 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y verificar 0 fallos en todos los proyectos (Domain, Application, Architecture, Integration).
- [x] 5.2 Ejecutar `docker compose config --quiet` y `openspec validate area6-comunicaciones-autorizacion-bitacora-y-contactos --strict`.
- [x] 5.3 Verificar que no hay secretos, no hay referencias nuevas a `Moq`, no hay migraciones nuevas y no hay cambios fuera de `src/Comunicaciones/`, `docker-compose.yml` y `openspec/` (no tocar `src/Administracion`).
- [x] 5.4 Sincronizar los delta specs en `openspec/specs/bitacora-de-auditoria/spec.md`, `openspec/specs/control-de-acceso/spec.md` y `openspec/specs/notificaciones/spec.md` (conservando `## Purpose` y sin encabezados `## ADDED Requirements`).
- [x] 5.5 Marcar todos los checkboxes de `tasks.md` en `[x]`, mover el change a `openspec/changes/archive/2026-12-20-area6-comunicaciones-autorizacion-bitacora-y-contactos/` y ejecutar `openspec validate --specs` (sin ejecutar `git commit` ni `git push`).
