# Tasks: Área 5 · Primera etapa: servicio base y receptor de otorgamiento

Referencias: `design.md` (decisiones 1 a 8), `docs/ddd/area-5/06`, `08`, `10`, `12`, `14`, `15` y `docs/acuerdos/base-comun-docker-compose.md`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Acuerdo de contrato con Área 3 y esqueleto del microservicio

- [x] 1.1 Cerrar con el responsable del Área 3 los campos finales de `OfertaAceptada` (`becaId`, `universidadId`, `periodo`/`periodoAcademicoId`, `personaId`/`postulanteId`, `exigeCompromiso`, `montoPorPeriodo`, `duracionEnPeriodos`) y `CompromisoAprobado` (`becaId`, `compromisoId`, `becarioId`, `programaId`, `coordinadorId`) usando el mismo `becaId`
- [x] 1.2 Crear la solución `src/GestionDeBecas/Ascenso.GestionDeBecas.sln` con los proyectos `Domain`, `Application`, `Infrastructure`, `Api` y los cuatro proyectos de pruebas (`Domain.Tests`, `Application.Tests`, `Integration.Tests`, `ArchitectureTests`) con los paquetes acordados (.NET 8, MediatR, FluentValidation, EF Core + Npgsql, Hangfire, xUnit, FluentAssertions, NSubstitute, NetArchTest, Testcontainers.PostgreSql); verificar con `dotnet build`
- [x] 1.3 Escribir las pruebas de arquitectura (Domain sin dependencias de Application, Infrastructure, EF Core, MediatR ni ASP.NET; Application sin Infrastructure ni Api); verificar que pasan
- [x] 1.4 Escribir las pruebas e implementar en `Domain/Comun` `Result`, `Result<T>`, `Error`, `RaizDeAgregado`, `IEventoDeDominio`, los ids tipados (`BecaId`, `BecarioId`, `PersonaId`, `ProgramaId`, `OfertaId`, `UniversidadId`) y el Shared Kernel (`Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp`) alineado con las Áreas 3 y 4

## 2. Dominio: agregado `Beca` (nacimiento, activación y estados)

- [x] 2.1 Escribir las pruebas de `EstadoBeca`: `EsActivo`, y `PuedePasarA` para cada celda de la tabla de transiciones de `docs/ddd/area-5/06`; verificar rojo → verde
- [x] 2.2 Escribir las pruebas e implementar `Beca.Otorgar` y `Beca.Activar`: nace `Otorgada` con el `BecaId` recibido, activación inmediata cuando `compromisoExigido = false`, activar desde `Otorgada`, activar una `Activa` sin evento, `PeriodosCubiertos = 1` al activar, estados finales inmodificables, `VersionDeEstado` creciente, eventos `BecaOtorgada` y `BecaActivada` con `ContextoDeDecision`

## 3. Aplicación: receptor de eventos y consulta de estado

- [x] 3.1 Definir puertos (`IBecaRepository`, `IBecasQueries`, `IUnidadDeTrabajo`, `IReloj`, `IBitacoraDeAuditoria`, `IRegistroDeEventosProcesados`) y behaviors (`RegistroTecnicoBehavior`, `ValidacionBehavior`, `TransaccionBehavior`); probar y verificar
- [x] 3.2 Escribir pruebas e implementar el manejador de `OfertaAceptada` (creación con el `becaId` del evento, activación inmediata si no exige compromiso, idempotencia por `eventoId` y `ofertaId`, rechazo si faltan datos obligatorios)
- [x] 3.3 Escribir pruebas e implementar el manejador de `CompromisoAprobado` (activación por `becaId`, idempotencia si ya está `Activa`, fallo transitorio sin marcar procesado si la beca aún no existe)
- [x] 3.4 Escribir pruebas e implementar las consultas de estado para pagos (`estado-para-pagos` y detalle de beca, estado serializado como texto, 404 si no existe)

## 4. Infraestructura: persistencia, bitácora inmutable y outbox

- [x] 4.1 Configurar `GestionDeBecasDbContext` (concurrencia con `xmin`, mapeos Fluent API de `becas`, `bitacora`, `outbox_mensajes`, `eventos_procesados`, índice único en `oferta_id`) y migración inicial con disparador que impide `UPDATE` y `DELETE` sobre `bitacora`; verificar con `dotnet ef database update`
- [x] 4.2 Implementar `BecaRepository` (con `ObtenerPorIdConBloqueo`) y `BecasQueries`; verificar con pruebas de integración (Testcontainers), incluida la unicidad por `oferta_id`
- [x] 4.3 Implementar `UnidadDeTrabajo.ConfirmarAsync` (eventos → `bitacora` y `outbox_mensajes` en la misma transacción) y el despachador Hangfire con `SobreDeEvento`; verificar rollback si falla la bitácora y entrega única

## 5. API, autorización y Docker Compose

- [x] 5.1 Configurar `AddJwtBearer` (Keycloak), política `Integracion`, `/salud`, Swagger y `ResultadoHttp`
- [x] 5.2 Implementar el controlador receptor `POST /internos/eventos` (`SobreDeEvento` despachando `OfertaAceptada` y `CompromisoAprobado`, devolviendo `503` ante fallo transitorio de beca aún inexistente) y los controladores de lectura `/api/seguimiento/becas/{becaId}/estado-para-pagos` y `/api/seguimiento/becas/{becaId}`; probar E2E con `WebApplicationFactory` y PostgreSQL
- [x] 5.3 Crear `src/GestionDeBecas/Dockerfile`, habilitar el servicio del Área 5 en `docker-compose.yml` (puerto `5005`, base `ascenso_seguimiento`) y documentar las variables nuevas sin valores en `.env.example`

## 6. Prueba conjunta en Docker Compose y validación del change

- [ ] 6.1 Levantar en Docker Compose `postgres`, `keycloak`, `programas` y el servicio del Área 5 con `EVENTOS_DESTINOS` apuntando al receptor de Gestión de la Beca
- [ ] 6.2 Probar junto con Área 3 el **Caso 1 (programa con compromiso obligatorio)**: aceptar oferta en Programas → verificar beca `Otorgada` con el mismo `becaId` en Gestión de la Beca → aprobar compromiso en Programas → verificar beca `Activa` y eventos `BecaOtorgada` / `BecaActivada`
- [ ] 6.3 Probar junto con Área 3 el **Caso 2 (programa sin compromiso obligatorio)**: aceptar oferta en Programas → verificar beca `Activa` de inmediato con el mismo `becaId` y ambos eventos registrados
- [x] 6.4 Ejecutar `dotnet test src/GestionDeBecas/Ascenso.GestionDeBecas.sln` en verde y `openspec validate area5-primera-etapa-receptor-otorgamiento --strict`

## Workflow follow-up

- Revisar el código y hacer merge de la rama de primera etapa.
- `openspec archive area5-primera-etapa-receptor-otorgamiento` para crear `openspec/specs/seguimiento/spec.md` (agregar `## Purpose`).
- Continuar con `hu51-entrega-de-reporte-academico` y planificar en un change posterior el traslado de Otorgamiento (segunda etapa).
