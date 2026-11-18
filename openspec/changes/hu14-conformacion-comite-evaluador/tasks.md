# Tasks: HU-14 Conformar el comité evaluador del programa

Referencias: `design.md` (decisiones 1 a 8), `docs/ddd/area-2/06-agregado-comite-evaluador.md` y las decisiones transversales D-A2-01 a D-A2-10 de `docs/ddd/area-2/18-decisiones-y-supuestos.md`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Evaluacion`

- [x] 1.1 Crear `src/Evaluacion/Ascenso.Evaluacion.sln` con los proyectos `Ascenso.Evaluacion.{Domain,Application,Infrastructure,Api}` y `tests/Ascenso.Evaluacion.{Domain.Tests,Application.Tests,Integration.Tests,ArchitectureTests}` (.NET 8), sus referencias (Api → Infrastructure → Application → Domain) y los paquetes de la decisión 1 (MediatR, FluentValidation, Npgsql EF Core, Hangfire, xUnit, FluentAssertions, NSubstitute, NetArchTest, Testcontainers.PostgreSql); verificar con `dotnet build` sin errores
- [x] 1.2 Escribir las pruebas de arquitectura (NetArchTest): Domain no depende de Application, Infrastructure, EF Core, MediatR ni ASP.NET; Application no depende de Infrastructure ni de Api; verificar que pasan con `dotnet test`
- [x] 1.3 Escribir las pruebas e implementar en `Domain/Comun` `Result`, `Result<T>`, `Error` (con `Error.Ninguno`, `Error.AccesoDenegado`, `Error.Validacion`), `RaizDeAgregado` (lista de eventos pendientes y `LimpiarEventos`), `IEventoDeDominio` y los ids tipados `ProgramaId`, `UsuarioId`, `CicloId`, `PostulacionId`, `EvaluacionId` (`readonly record struct`); verificar que pasan las pruebas de `Result`, de igualdad de ids y de registro de eventos

## 2. Dominio: agregado `ComiteEvaluador`

- [ ] 2.1 Escribir las pruebas de dominio de `AgregarMiembro`: CA-14.1 (dos miembros, interno y externo, quedan activos, con dos `MiembroAgregadoAlComite`), miembro ya activo no se duplica ni genera evento, reincorporación de inactivo (RD-37), FA-5 (mismo usuario en dos comités); verificar que fallan (rojo)
- [ ] 2.2 Implementar `ComiteEvaluador.Conformar`, `MiembroDelComite`, `TipoDeMiembro`, `MiembroCandidato`, `ComiteErrors` y `AgregarMiembro` devolviendo `Result`; verificar que las pruebas de 2.1 pasan
- [ ] 2.3 Escribir las pruebas de `CumpleMinimoDeMiembros` (CA-14.2: 1 activo → false; 2 activos → true; 2 con 1 inactivo → false) e implementarlo; verificar que pasan
- [ ] 2.4 Escribir las pruebas de `DesignarJefatura`: designación con `JefaturaDelComiteDesignada`, CA-14.3 (reemplazo con `JefaturaAnteriorId`), miembro inactivo o inexistente → `Result` fallido con `Comite.MiembroNoActivo` y sin evento; implementar y verificar que pasan
- [ ] 2.5 Escribir las pruebas de `DesactivarMiembro`: queda inactivo con `MiembroDesactivadoDelComite`, si era jefatura el comité queda sin jefatura (RD-38), desactivar a un inactivo no genera evento, usuario que no es miembro → `Comite.MiembroNoEncontrado`; implementar y verificar que pasan

## 3. Dominio: agregado `Evaluacion` mínimo (para el CA-14.4)

- [ ] 3.1 Escribir las pruebas de `Evaluacion.AnularPorDesactivacionDelMiembro`: Asignada → Anulada y En borrador → Anulada con `EvaluacionAnulada` (motivo `MiembroDesactivado`); Enviada o Anulada → `Result` fallido con `Evaluacion.TransicionNoPermitida`, sin cambiar de estado ni registrar evento; verificar que fallan
- [ ] 3.2 Implementar `Evaluacion` mínima (`EstadoEvaluacion`, `MotivoDeAnulacion`, transición de anulación, `EvaluacionErrors`) y declarar `IEvaluacionRepository.ObtenerPendientesDelMiembro`; verificar que las pruebas de 3.1 pasan

## 4. Aplicación: casos de uso con MediatR (comandos, consultas y behaviors)

- [ ] 4.1 Definir los puertos `IComiteEvaluadorRepository`, `IEvaluacionRepository`, `IDirectorioDeEvaluadores`, `IUnidadDeTrabajo`, `IUsuarioActual` (id, rol, `ProgramasACargo`, `Tiene2FA`), `IReloj` y las interfaces marcadoras `IComando`, `IConsulta` e `IRequiereProgramaACargo`; y los DTOs `ComiteDto`, `MiembroDto` y `RespuestaDelComite` (con `advertencias`); verificar con `dotnet build`
- [ ] 4.2 Escribir las pruebas e implementar los behaviors `RegistroTecnicoBehavior`, `AlcanceDelProgramaBehavior` (programa fuera del alcance → `Error.AccesoDenegado` sin ejecutar el handler, CA-14.5), `ValidacionBehavior` (FluentValidation → `Error.Validacion`) y `TransaccionBehavior` (confirma solo si el `Result` es éxito; revierte si es fallo o excepción); verificar que pasan
- [ ] 4.3 Escribir las pruebas de `AgregarMiembrosAlComiteHandler` con NSubstitute: crea el comité si no existe, rechaza a todo el lote si un usuario no tiene el rol (FA-2, `Comite.UsuarioSinRolDeEvaluador`), devuelve la advertencia de mínimo con 1 activo (CA-14.2); implementar el comando, su validador y el handler, y verificar que pasan
- [ ] 4.4 Escribir las pruebas e implementar `DesignarJefaturaDelComite` y `DesactivarMiembroDelComite` (comando, validador y handler; advertencia de mínimo tras desactivar); verificar que pasan
- [ ] 4.5 Escribir las pruebas e implementar el manejador `AnularEvaluacionesDelMiembroDesactivado`: anula solo las Asignadas o En borrador del programa del comité (RD-39), conserva las Enviadas (CA-14.4) y no hace nada si el evento ya fue procesado; verificar que pasan
- [ ] 4.6 Implementar las consultas `ObtenerComiteDelPrograma`, `BuscarCandidatosAlComite` (mensaje FA-2 si no hay resultados) y `ObtenerEvaluacionesQueRequierenReasignacion` como `IConsulta` separadas de los comandos (CQRS); verificar con pruebas de aplicación

## 5. Infraestructura: persistencia, bitácora y outbox

- [ ] 5.1 Configurar `EvaluacionDbContext` (Npgsql, esquema `evaluacion`) con los mapeos de `ComiteEvaluador`, `MiembroDelComite`, `Evaluacion`, `bitacora`, `outbox` y `eventos_procesados`, y concurrencia optimista con `xmin`; crear la migración inicial (incluido el disparador que rechaza `UPDATE` y `DELETE` en `bitacora`) y verificar con `dotnet ef database update` contra PostgreSQL (conexión desde `POSTGRES_*`)
- [ ] 5.2 Implementar `ComiteEvaluadorRepository`, `EvaluacionRepository` y el contexto de lectura; verificar con pruebas de integración (Testcontainers.PostgreSql) que guardan y recuperan el agregado completo y que dos guardados concurrentes del mismo comité producen `Concurrencia.Conflicto`
- [ ] 5.3 Implementar `UnidadDeTrabajo.ConfirmarAsync` (eventos → filas de `bitacora` y `outbox` en la misma transacción); verificar con pruebas de integración que un comando exitoso deja su fila de bitácora (actor, programa, miembro, fecha y hora) y su mensaje en outbox, que uno rechazado no deja ninguna, que si falla la inserción en bitácora el cambio del comité no se confirma, y que un `UPDATE` sobre `bitacora` es rechazado
- [ ] 5.4 Implementar el despachador recurrente del outbox con Hangfire (entrega local a `AnularEvaluacionesDelMiembroDesactivado`, adaptador de publicación hacia el Área 6 y registro en `eventos_procesados`); verificar con una prueba de integración que un `MiembroDesactivadoDelComite` termina anulando la evaluación Asignada y que, entregado dos veces, solo se procesa una
- [ ] 5.5 Implementar `DirectorioDeEvaluadoresKeycloak` (Admin API, rol `MiembroDelComite`, atributo de tipo; `KEYCLOAK_*` del entorno) y `DirectorioDeEvaluadoresSimulado` (solo `Development` y pruebas); verificar con una prueba con servidor HTTP simulado que solo devuelve usuarios con el rol y mapea interno o externo

## 6. API y autorización

- [ ] 6.1 Configurar `AddJwtBearer` contra Keycloak (`KEYCLOAK_*`), la política `CoordinadorDelComite` (rol `Coordinador` + `amr` con `otp`) e `IUsuarioActual` a partir de los claims (`ClaimsDeAscenso`); el esquema de autenticación de prueba vive solo en `Integration.Tests`; verificar con pruebas que sin token responde `401` y sin 2FA responde `403`
- [ ] 6.2 Implementar `ComiteEvaluadorController` con los seis endpoints de `design.md` (decisión 6) usando `ISender`, y `ResultadoHttp` para traducir `Error.Codigo` a `400`, `403`, `404`, `409` y `422`; verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers) el flujo CA-14.1 de punta a punta, la advertencia del CA-14.2 y el `403` del CA-14.5 sin cambios en el comité
- [ ] 6.3 Agregar a `.env.example` las claves nuevas sin valores (p. ej. audiencia de Keycloak, URL del despachador hacia el Área 6) y documentar los endpoints con Swagger; verificar que `/swagger` lista los seis endpoints con su esquema de seguridad

## 7. Verificación de la HU

- [ ] 7.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-14.1 a CA-14.5, FA-1 a FA-5, RD-37 a RD-39 y bitácora) está cubierto por al menos una prueba; verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde
- [ ] 7.2 Ejecutar `openspec validate hu14-conformacion-comite-evaluador --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu14-conformacion-comite-evaluador` (lo hace Sergio).
- `openspec archive hu14-conformacion-comite-evaluador` para fusionar la capability `evaluacion` en `openspec/specs/`.
