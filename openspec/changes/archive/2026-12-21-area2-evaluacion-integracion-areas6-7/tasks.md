# Tasks — `area2-evaluacion-integracion-areas6-7`

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Crear pruebas unitarias en `src/Evaluacion/tests/Ascenso.Evaluacion.Application.Tests/` para:
  - `ProcesarUsuarioDesactivadoHandler`: desactivación en múltiples comités (incluida liberación de jefatura), anulación de evaluaciones `Asignada`/`EnBorrador`, preservación de `Enviada`, idempotencia por `eventoId` y caso sin pertenencias (`0/0`).
  - `AutorizacionBehavior` y `AlcanceDelProgramaBehavior`: permiso permitido, permiso ausente (`403`), usuario inactivo (`403`), sin 2FA (`403`), `IAutorizacion` devuelve `null` (`503`), rol `Sistema`, alcance dinámico `Todos` vs `Programas`, y fallback cuando `autorizacion` es `null`.
  - `GeneradorPdfAuditoria`: cabecera `%PDF-1.4`, contenido esperado de acta y caso límite, escape de texto y ausencia de `identificacion`/datos socioeconómicos.
- [x] 1.2 Crear pruebas de integración en `src/Evaluacion/tests/Ascenso.Evaluacion.Integration.Tests/`:
  - `UsuarioDesactivadoApiTests` (CA-75.5): `POST /internos/eventos` sin JWT → `401`, con `ServicioInterno` e `Integracion` → `200`, `usuarioId` inválido → `400`, objeto `{ valor }` y cadena UUID, desactiva en 2 comités, anula evaluaciones pendientes y emite `EvaluacionAnulada`, preserva `Enviada`, y reintento con mismo `eventoId` es idempotente.
  - `AutorizacionEvaluacionApiTests` (Tareas 4.1 y 4.2): cambio dinámico de permisos/alcance sin nuevo JWT, `PersonalInterno` con y sin permiso, `IAutorizacion` no disponible (`503`), `AutorizacionHttp` sin caché entre solicitudes, **CA-77.7** (evaluador accede a su propia evaluación y no a la de otro evaluador ni a una no asignada), **CA-77.8** (`AdministradorFinanciero` + 2FA recibe `403` en `GET` y `PUT` de rúbrica; `PersonalInterno` sin `ConfigurarRubrica` recibe `403`).
  - `AuditoriaDocumentosApiTests` (Tarea 5.3): `GET /internos/auditoria/documentos/{id}` sin token → `401`, rol incorrecto/`azp` incorrecto → `403`, `Guid.Empty` → `400`, ranking `Preliminar` o caso límite pendiente o id inexistente → `404`, ranking `Emitido` → `200 application/pdf` (`ActaDelComite`), caso límite resuelto → `200 application/pdf` (`CasoLimiteDelComite`), sin `identificacion` ni datos socioeconómicos.
  - Ampliar `PublicadorDeIntegracionTests` (Tarea 4.3): destino `http://reporteria:8080/internos/eventos` (y `EVALUACION_BITACORA_DESTINO_URL`) recibe evento de dominio + `RegistroDeBitacora` con `eventoId` determinista y campos sensibles RD-25 eliminados, sin duplicar filas en `evaluacion.outbox`, y sin alterar los destinos `a`, `b`, `area6` o `programas`.
- [x] 1.3 Ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --no-restore` y confirmar fase roja antes de implementar.

## 2. Consumo de `UsuarioDesactivado` (Tarea 1.2)

- [x] 2.1 Añadir `ObtenerActivosDelMiembro` en `IComiteEvaluadorRepository`/`ComiteEvaluadorRepository` y `ObtenerPendientesDelEvaluador` en `IEvaluacionRepository`/`EvaluacionRepository`.
- [x] 2.2 Crear `ProcesarUsuarioDesactivado`, `UsuarioDesactivadoProcesadoDto`, validador y `ProcesarUsuarioDesactivadoHandler` en `Application/Evaluaciones/UsuarioDesactivado/`.
- [x] 2.3 Ampliar `EventosInternosController` con `case "UsuarioDesactivado"` (tolerando UUID string o `{ valor }`, validando `Guid.Empty`/faltante → `400`) y ampliar `PoliticaIntegracionDeEventos` para aceptar también `ServicioInterno`.

## 3. Autorización dinámica, 2FA y `PersonalInterno` (Tareas 4.1 y 4.2)

- [x] 3.1 Crear `Application/Abstracciones/Autorizacion.cs` (`IAutorizacion`, `ContextoDeAutorizacion`, `[RequierePermiso]`, `PermisosDeEvaluacion`, `Integracion.AutorizacionNoDisponible`).
- [x] 3.2 Decorar todos los comandos y consultas de `Application` con `[RequierePermiso]` según la tabla de `design.md` (incluyendo los nombres exactos de `Rubricas` y `MisEvaluaciones`).
- [x] 3.3 Implementar `AutorizacionBehavior<,>`, actualizar `AlcanceDelProgramaBehavior<,>` con parámetro opcional `IAutorizacion? autorizacion = null`, registrar en `Application/DependencyInjection.cs` y mapear `Integracion.AutorizacionNoDisponible` → `503` en `Api/Http/ResultadoHttp.cs`.
- [x] 3.4 Actualizar `ClaimsDeAscenso.cs`, `ConfiguracionDeSeguridad.cs` (políticas con `PersonalInterno`, `ServicioInterno` y `PoliticaAuditoriaInterna`) y `ContextoDeUsuarioMiddleware.cs`.
- [x] 3.5 Crear `Infrastructure/Identidad/Autorizacion.cs` (`AutorizacionHttp` scoped sin caché entre solicitudes, `AutorizacionSimulada` con overrides y perfil base D-A7-08, `AutorizacionNoDisponible`), registrar en `Infrastructure/DependencyInjection.cs`, añadir guardia en `Program.cs` fuera de `Development`, añadir `Autorizacion:UsarSimulado=true` en `appsettings.Development.json` y configurar `ApiDePrueba.cs`.

## 4. `RegistroDeBitacora` hacia Reportería (Tarea 4.3)

- [x] 4.1 Ampliar `PublicadorDeIntegracionHttp` (sin tocar `UnidadDeTrabajo.cs`) para enviar `RegistroDeBitacora` solo a destinos cuyo host contenga `reporteria` o a `EVALUACION_BITACORA_DESTINO_URL`, con `IServiceScopeFactory?` opcional, `eventoId` determinista SHA-256, `justificacion` extraída cuando exista y saneamiento recursivo RD-25.
- [x] 4.2 Actualizar el registro de `PublicadorDeIntegracionHttp` en `Infrastructure/DependencyInjection.cs` pasando `IServiceScopeFactory` y la URL opcional `EVALUACION_BITACORA_DESTINO_URL`.

## 5. Documentos de auditoría (Tarea 5.3)

- [x] 5.1 Crear `ILecturaDeAuditoria` y DTOs en `Application/Abstracciones/`, `GeneradorPdfAuditoria` en C# puro (`%PDF-1.4`, sin paquetes NuGet externos) y `ObtenerDocumentoDeAuditoria` en `Application/Auditoria/`.
- [x] 5.2 Implementar `LecturaDeAuditoria` (`AsNoTracking()`) en `Infrastructure/Persistencia/` y registrarla en `Infrastructure/DependencyInjection.cs`.
- [x] 5.3 Crear `Api/Controllers/AuditoriaDocumentosController.cs` (`GET /internos/auditoria/documentos/{documentoId:guid}`, política `PoliticaAuditoriaInterna`, `application/pdf`, `Content-Disposition: attachment`, `400`/`401`/`403`/`404`).

## 6. Docker Compose y `.env.example`

- [x] 6.1 Actualizar `docker-compose.yml`: en `evaluacion` agregar `AREA7_AUTORIZACION_URL`, `EVENTOS_DESTINOS` (con `comunicaciones` y `reporteria`) y `depends_on` hacia `administracion`; en `administracion` añadir `http://evaluacion:8080/internos/eventos` a `EVENTOS_DESTINOS`.
- [x] 6.2 Añadir en `.env.example` (vacías, sin secretos) `EVALUACION_ADMINISTRACION_CLIENT_ID=`, `EVALUACION_ADMINISTRACION_CLIENT_SECRET=`, `EVALUACION_AUDITORIA_CLIENT_ID=` y `EVALUACION_BITACORA_DESTINO_URL=`.

## 7. Verificación, sincronización y archivado

- [x] 7.1 Ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --nologo` y confirmar 0 fallos en Domain, Application, Architecture e Integration (incluidos `BehaviorsTests`, `CadenaDeBehaviorsTests`, `BitacoraYOutboxTests` y `PublicadorDeIntegracionTests`).
- [x] 7.2 Ejecutar `docker compose config --quiet` y comprobar 0 errores.
- [x] 7.3 Verificar que no se añadieron referencias a `Moq`, migraciones EF Core ni secretos, y que solo se tocaron `src/Evaluacion/**`, `docker-compose.yml`, `.env.example` y `openspec/`.
- [x] 7.4 Ejecutar `openspec validate area2-evaluacion-integracion-areas6-7 --strict` (0 errores), sincronizar los delta specs en `openspec/specs/{evaluacion,control-de-acceso,bitacora-de-auditoria}/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-21-area2-evaluacion-integracion-areas6-7/` y ejecutar `openspec validate --specs`.
