## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Añadir pruebas unitarias y de integración (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) para `ValidIssuers` (acepta emisor interno y público, rechaza emisor tercero `401`) y audiencia por defecto `postulaciones-api`.
- [x] 1.2 Añadir pruebas para `Identificacion` normalizada (`"V-12345678"`) en `PerfilDePostulanteRegistrado` y `PerfilDePostulanteActualizado` sin exponer valores de contacto ni socioeconómicos.
- [x] 1.3 Añadir pruebas para `GET /internos/personas/{personaId}/contacto` (`200` con nombre de Área 7 y sin dirección/socioeconómicos, `400` id vacío, `404` inexistente, `503` si Área 7 falla, `401`/`403` sin `ServicioInterno`).
- [x] 1.4 Añadir pruebas para `GET /internos/postulantes/buscar` (`200` por cédula y nombre, `400` término `< 2` chars, `403` sin permiso `DeclararConflictoDeInteres` o fuera de alcance, máximo 20 resultados, sin datos RD-25).
- [x] 1.5 Añadir pruebas para `GET /internos/periodos/{codigo}/en-uso` (`enUso = true/false`, `400` formato inválido, `401`/`403` sin `ServicioInterno`).
- [x] 1.6 Añadir pruebas para `IAutorizacion` y proyección CA-77.3 en `GET /postulantes/{id}` (`AdministradorFinanciero`/sin `VerDatosSocioeconomicos` → campos en `null`, `Coordinador` con permiso y programa → valores, usuario inactivo → `403`, Área 7 caída → `503`), y para `PublicadorDeIntegracionHttp` multidestino + `RegistroDeBitacora` hacia Reportería con `eventoId` determinista sin duplicar filas en `postulaciones.outbox` y sin datos sensibles.
- [x] 1.7 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln` y confirmar fase roja antes de implementar.

## 2. Seguridad JWT, ValidIssuers y autorización dinámica (Tareas 4.1 y 4.2)

- [x] 2.1 Actualizar `ConfiguracionDeSeguridad.cs`: `ValidIssuers` (interno + público deduplicados), audiencia por defecto `postulaciones-api`, políticas `PersonalConSegundoFactor` y `BusquedaDePostulantes`, y soporte de `"Coordinador"` junto a `"Coordinador de programa"` en `LecturaDeCiclos` y `ContextoDeUsuarioMiddleware`.
- [x] 2.2 Exponer `Roles` y `TieneSegundoFactor` en `IContextoDeUsuario` / `ContextoDeUsuario` con valores por defecto seguros.
- [x] 2.3 Crear `IAutorizacion` y `PermisosDePostulaciones` en `Application/Abstracciones/Autorizacion.cs` e implementar `AutorizacionHttp` (sin caché, fail-closed `503`, M2M opcional si existen credenciales `POSTULACIONES_ADMINISTRACION_*`), `AutorizacionSimulada` (overrides + derivación base por rol en `Testing`/`Development`) y `AutorizacionNoDisponible` en `Infrastructure/Adaptadores/Autorizacion.cs`.
- [x] 2.4 Actualizar `PostulantesController.ObtenerPerfilPostulante` y `ObtenerPerfilPostulanteQueryHandler` para aplicar CA-77.3 (`VerDatosSocioeconomicos` + alcance), y validar permisos dinámicos en `PublicarCiclo`/`ModificarCiclo` (`PublicarConvocatorias`), `VerificarDocumentos` (`VerificarPostulaciones`) y `AnularResultado` (`AnularResultadoNoElegible`).

## 3. Eventos de perfil con identificación y endpoints internos (Tareas 2.2, 6.3, 6.5 y §4.1)

- [x] 3.1 Agregar `Identificacion` normalizada (`Identificacion.ToString()`) a `PerfilDePostulanteRegistrado` y `PerfilDePostulanteActualizado` en `EventosDelPostulante.cs` y `Postulante.cs` (sin exponer contacto ni socioeconómicos).
- [x] 3.2 Implementar `ObtenerContactoInterno` y `GET /internos/personas/{personaId}/contacto` en `PostulantesController` (reutilizando `INombreDeCuentaPort`, fail-closed `503`).
- [x] 3.3 Implementar `BuscarPostulantesParaConflictoQuery`, `IBusquedaDePostulantes` y `GET /internos/postulantes/buscar` en `PostulantesController` (máximo 20, sin datos RD-25, resolución de nombres acotada con caché por solicitud).
- [x] 3.4 Implementar `ConsultarUsoDePeriodoQuery`, `IConsultaUsoDePeriodo` y `GET /internos/periodos/{codigo}/en-uso` en `CiclosController` (validación `^\d{4}-[12]$`).

## 4. Multidestino EVENTOS_DESTINOS, RegistroDeBitacora y Compose (Tarea 4.3)

- [x] 4.1 Actualizar `PublicadorDeIntegracionHttp` y `DependencyInjection.AgregarMensajeria` para soportar múltiples destinos (`EVENTOS_DESTINOS` + respaldo `POSTULACIONES_EVENTOS_DESTINO_URL`) y enviar adicionalmente `RegistroDeBitacora` saneado con `eventoId` determinista hacia Reportería (sin insertar una segunda fila en `postulaciones.outbox`).
- [x] 4.2 Actualizar únicamente el servicio `postulacion` en `docker-compose.yml` (`AREA7_AUTORIZACION_URL`, `EVENTOS_DESTINOS`, `depends_on: administracion`) y agregar vacías en `.env.example`: `POSTULACIONES_ADMINISTRACION_CLIENT_ID=` y `POSTULACIONES_ADMINISTRACION_CLIENT_SECRET=` (0 secretos).

## 5. Verificación y archivado OpenSpec

- [x] 5.1 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln` y verificar 0 fallos; validar `docker compose config --quiet` y comprobar ausencia de secretos y de nuevas referencias a `Moq`.
- [x] 5.2 Ejecutar `openspec validate area1-postulaciones-integracion-areas6-7 --strict`.
- [x] 5.3 Sincronizar los deltas en `openspec/specs/postulaciones/spec.md`, `openspec/specs/control-de-acceso/spec.md` y `openspec/specs/bitacora-de-auditoria/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`).
- [x] 5.4 Marcar todos los checkboxes `[x]`, mover la carpeta a `openspec/changes/archive/2026-12-21-area1-postulaciones-integracion-areas6-7/`, ejecutar `openspec validate --specs` y no ejecutar `git commit` ni `git push`.
