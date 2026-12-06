# Tasks: HU-51 Entregar el reporte académico del periodo

Referencias: `design.md` (decisiones 1 a 10), `docs/ddd/area-5/06`, `07`, `08`, `10`, `12`, `15`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Seguimiento`

- [ ] 1.1 Crear `src/Seguimiento/Ascenso.Seguimiento.sln` con los proyectos `Ascenso.Seguimiento.{Domain,Application,Infrastructure,Api}` y `tests/Ascenso.Seguimiento.{Domain.Tests,Application.Tests,Integration.Tests,ArchitectureTests}` (.NET 8), sus referencias y paquetes (MediatR, FluentValidation, Npgsql EF Core, Hangfire, xUnit, FluentAssertions, NSubstitute, NetArchTest, Testcontainers.PostgreSql); verificar con `dotnet build`
- [ ] 1.2 Escribir las pruebas de arquitectura (Domain sin dependencias de Application, Infrastructure, EF Core, MediatR ni ASP.NET; Domain sin tipos de adaptadores de universidad; Application sin Infrastructure ni Api); verificar que pasan
- [ ] 1.3 Escribir las pruebas e implementar en `Domain/Comun` `Result`, `Result<T>`, `Error`, `RaizDeAgregado`, `IEventoDeDominio` y los ids tipados (`BecaId`, `BecarioId`, `ProgramaId`, `OfertaId`, `UniversidadId`, `SeguimientoId`); verificar que pasan
- [ ] 1.4 Agregar el Shared Kernel (`Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp`) alineado con las Áreas 3 y 4

## 2. Dominio: agregado `Beca` (nacimiento y estados)

- [ ] 2.1 Escribir las pruebas de `EstadoBeca`: `EsActivo`, y `PuedePasarA` para cada celda de la tabla de transiciones de `06`; verificar que fallan (rojo)
- [ ] 2.2 Implementar `EstadoBeca` y `BecaErrors.TransicionNoPermitida`; verificar que pasan
- [ ] 2.3 Escribir las pruebas de `Beca.Otorgar` y `Beca.Activar`: nace `Otorgada` con el `BecaId` recibido, activación inmediata sin compromiso, activar desde `Otorgada`, activar una `Activa` sin evento, primer periodo cubierto, estados finales inmodificables, `VersionDeEstado` creciente, eventos con `ContextoDeDecision`; implementar y verificar que pasan

## 3. Dominio: agregado `SeguimientoAcademico`

- [ ] 3.1 Escribir las pruebas de `Promedio` (rango por escala), `ValorDeCondicion`, `EstadoDeMatricula` y `ReferenciaDeArchivo`; implementar y verificar
- [ ] 3.2 Escribir las pruebas de `SeguimientoAcademico.Abrir` y `RecibirReporteDelBecario`: reporte completo (CA-51.1), promedio fuera de rango (CA-51.3), condición obligatoria faltante (CA-51.4), entrega tardía (CA-51.2), reporte de la universidad ya existente (FA-3); implementar y verificar
- [ ] 3.3 Escribir las pruebas de `CorregirReporte` (antes y después de `Evaluado`, versión anterior conservada); implementar y verificar

## 4. Aplicación: casos de uso

- [ ] 4.1 Definir los puertos `IBecaRepository`, `ISeguimientoAcademicoRepository`, `IConfiguracionDelPrograma`, `IConsultaDePeriodos`, `IAlmacenDeArchivos`, `IBecasQueries`, `INotificador`, `IUnidadDeTrabajo`, `IUsuarioActual`, `IReloj`, `IBitacoraDeAuditoria` y los marcadores `IComando`/`IConsulta`; verificar con `dotnet build`
- [ ] 4.2 Escribir las pruebas e implementar los behaviors `RegistroTecnicoBehavior`, `ValidacionBehavior` y `TransaccionBehavior`; verificar
- [ ] 4.3 Escribir las pruebas e implementar los manejadores de `OfertaEmitida` (proyección auxiliar de `universidadId`), `OfertaAceptada` (idempotente por `OfertaId`; reintento si faltan universidad o periodo) y `CompromisoAprobado` (fallo transitorio si la beca no existe); verificar
- [ ] 4.4 Escribir las pruebas e implementar el manejador de `PeriodoDeReporteAbierto` (idempotente por beca y periodo) y la consulta de estado para pagos; verificar
- [ ] 4.5 Escribir las pruebas e implementar `EntregarReporteAcademico`, `CorregirReporte` y la consulta del formulario con NSubstitute (beca ajena, periodo no cubierto, constancias, notificación al Coordinador si es tardío); verificar

## 5. Infraestructura

- [ ] 5.1 Configurar `SeguimientoDbContext` (esquema `seguimiento`, concurrencia con `xmin`), mapeos con Fluent API y la migración inicial (con el disparador que rechaza `UPDATE` y `DELETE` en `bitacora`); verificar con `dotnet ef database update`
- [ ] 5.2 Implementar `BecaRepository` (con `ObtenerPorIdConBloqueo`) y `SeguimientoAcademicoRepository`; verificar con pruebas de integración (Testcontainers), incluida la unicidad por `OfertaId` y por beca y periodo
- [ ] 5.3 Implementar `UnidadDeTrabajo.ConfirmarAsync` (eventos → `bitacora` y `outbox_mensajes`), `eventos_procesados` y el despachador Hangfire; verificar bitácora en la misma transacción, rollback si falla la bitácora y entrega única
- [ ] 5.4 Implementar `ConfiguracionDelProgramaHttp` (`GET /api/programas/{id}/configuracion`), el adaptador de periodos (Área 7), `AlmacenDeArchivosFirebase` y el adaptador de universidad/oferta; verificar con un servidor HTTP simulado

## 6. API y autorización

- [ ] 6.1 Configurar `AddJwtBearer` (Keycloak), las políticas `Becario` e `Integracion` e `IUsuarioActual` con `ClaimsDeAscenso`; verificar 401 sin token y 403 con el `becarioId` de otro
- [ ] 6.2 Implementar los controladores de reportes y de estado para pagos (decisiones 7 y 8) con `ResultadoHttp`; verificar de punta a punta con `WebApplicationFactory` y PostgreSQL los escenarios CA-51.1 a CA-51.5
- [ ] 6.3 Agregar a `.env.example` las claves nuevas sin valores (`POSTGRES_*`, `KEYCLOAK_*`, `AREA3_PROGRAMAS_URL`, `AREA7_*_URL`, claves de Firebase y de protección de datos) y documentar los endpoints con Swagger

## 7. Verificación de la HU

- [ ] 7.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; `dotnet test src/Seguimiento/Ascenso.Seguimiento.sln` en verde
- [ ] 7.2 Ejecutar `openspec validate hu51-entrega-de-reporte-academico --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu51-entrega-de-reporte-academico`.
- `openspec archive hu51-entrega-de-reporte-academico` para fusionar la capability `seguimiento` en `openspec/specs/` (agregar su `## Purpose`).
