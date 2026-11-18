# Tasks: HU-14 Conformar el comité evaluador del programa

Referencias: `design.md` (decisiones 1 a 8) y `docs/ddd/area-2/06-agregado-comite-evaluador.md`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Evaluacion`

- [ ] 1.1 Crear la solución y los proyectos `src/Evaluacion/Ascenso.Evaluacion.{Domain,Application,Infrastructure,Api}` y `tests/Ascenso.Evaluacion.{Domain.Tests,Application.Tests,ArchitectureTests}` con sus referencias (Api → Infrastructure → Application → Domain); verificar con `dotnet build` sin errores
- [ ] 1.2 Escribir la prueba de arquitectura `Domain_No_Depende_De_Nada_De_Afuera` (NetArchTest) y verificar que pasa con `dotnet test`
- [ ] 1.3 Crear en `Domain/Comun` `RaizDeAgregado` (lista de eventos pendientes), `IEventoDeDominio`, `IReloj`, `ExcepcionDeDominio` y los ids tipados `ProgramaId`, `UsuarioId`, `CicloId`, `PostulacionId`, `EvaluacionId` (`readonly record struct`); verificar con pruebas de igualdad de ids y de registro de eventos

## 2. Dominio: agregado `ComiteEvaluador`

- [ ] 2.1 Escribir las pruebas de dominio: CA-14.1 (dos miembros, interno y externo, quedan activos, con dos `MiembroAgregadoAlComite`), miembro ya activo no se duplica ni genera evento, reincorporación de inactivo (RD-37), FA-5 (mismo usuario en dos comités); verificar que fallan (rojo)
- [ ] 2.2 Implementar `ComiteEvaluador.Conformar`, `MiembroDelComite`, `TipoDeMiembro`, `MiembroCandidato` y `AgregarMiembro`; verificar que las pruebas de 2.1 pasan
- [ ] 2.3 Escribir las pruebas de `CumpleMinimoDeMiembros` (CA-14.2: 1 activo → false; 2 activos → true; 2 con 1 inactivo → false) e implementarlo; verificar que pasan
- [ ] 2.4 Escribir las pruebas de jefatura: designación con evento `JefaturaDelComiteDesignada`, CA-14.3 (reemplazo con `JefaturaAnteriorId`), `MiembroNoActivoException` con miembro inactivo o inexistente y sin evento; implementar `DesignarJefatura` y verificar que pasan
- [ ] 2.5 Escribir las pruebas de `DesactivarMiembro`: queda inactivo con `MiembroDesactivadoDelComite`, si era jefatura el comité queda sin jefatura (RD-38), desactivar a un inactivo no genera evento; implementar y verificar que pasan

## 3. Dominio: agregado `Evaluacion` mínimo (para el CA-14.4)

- [ ] 3.1 Escribir las pruebas de `Evaluacion.AnularPorDesactivacionDelMiembro`: Asignada → Anulada y En borrador → Anulada con `EvaluacionAnulada` (motivo `MiembroDesactivado`); Enviada → lanza excepción y no cambia; verificar que fallan
- [ ] 3.2 Implementar `Evaluacion` mínima (`EstadoEvaluacion`, transición de anulación) e `IEvaluacionRepository.ObtenerPendientesDelMiembro`; verificar que las pruebas de 3.1 pasan

## 4. Aplicación: casos de uso (comandos y consultas)

- [ ] 4.1 Definir los puertos `IComiteEvaluadorRepository`, `IDirectorioDeEvaluadores`, `IPublicadorDeEventos` y `IUnidadDeTrabajo`, y los DTOs `ComiteDto`, `MiembroDto` y `RespuestaDelComite` (con `advertencias`); verificar con `dotnet build`
- [ ] 4.2 Escribir las pruebas de `AgregarMiembrosAlComiteHandler` con dobles de prueba: crea el comité si no existe, rechaza un usuario sin rol (FA-2) sin guardar ni publicar, devuelve la advertencia de mínimo con 1 activo (CA-14.2), publica después de guardar; implementarlo y verificar que pasan
- [ ] 4.3 Escribir las pruebas e implementar `DesignarJefaturaDelComiteHandler` y `DesactivarMiembroDelComiteHandler` (con advertencia de mínimo tras desactivar); verificar que pasan
- [ ] 4.4 Escribir las pruebas e implementar el manejador de evento `AnularEvaluacionesDelMiembroDesactivado`: anula solo las Asignadas o En borrador del programa del comité (RD-39), conserva las Enviadas (CA-14.4) y es idempotente ante un evento repetido; verificar que pasan
- [ ] 4.5 Implementar las consultas `ObtenerComiteDelPrograma`, `BuscarCandidatosAlComite` (mensaje FA-2 si no hay resultados) y `ObtenerEvaluacionesQueRequierenReasignacion`, separadas de los comandos (CQRS); verificar con pruebas de aplicación
- [ ] 4.6 Agregar el decorador de comandos (AOP) que escribe el log técnico estructurado con un id de correlación, el actor y el resultado; verificar con una prueba que el decorador registra una entrada por comando, también cuando falla

## 5. Infraestructura

- [ ] 5.1 Configurar `EvaluacionDbContext` (esquema `evaluacion`), los mapeos de `ComiteEvaluador`, `MiembroDelComite`, `Evaluacion`, `outbox` y `eventos_procesados`, y concurrencia optimista con `xmin`; crear la migración inicial y verificar con `dotnet ef database update` contra un PostgreSQL local (conexión desde `POSTGRES_*`)
- [ ] 5.2 Implementar `ComiteEvaluadorRepository` y `EvaluacionRepository`; verificar con pruebas de integración contra PostgreSQL (Testcontainers) que guardan y recuperan el agregado completo y que dos guardados concurrentes del mismo comité producen un conflicto de concurrencia
- [ ] 5.3 Implementar `PublicadorDeEventosOutbox` (escribe en la misma transacción) y el despachador recurrente de Hangfire; verificar con una prueba de integración que un comando rechazado no deja filas en `outbox` y uno exitoso sí
- [ ] 5.4 Implementar `DirectorioDeEvaluadoresKeycloak` (Admin API, rol `MiembroDelComite`, atributo de tipo) leyendo `KEYCLOAK_*` del entorno; verificar con una prueba que usa un servidor HTTP simulado que solo devuelve usuarios con el rol y mapea interno o externo

## 6. API y autorización

- [ ] 6.1 Configurar la validación del JWT de Keycloak y la política `CoordinadorResponsableDelPrograma` (rol `Coordinador`, claim de programas que contiene `{programaId}`, `amr` con `otp`); escribir las pruebas del `AuthorizationHandler` (CA-14.5 y sesión sin 2FA → denegado) y verificar que pasan
- [ ] 6.2 Implementar `ComiteEvaluadorController` con los seis endpoints de `design.md` (decisión 5) y el mapeo de errores (`403`, `422`, `409`); verificar con pruebas de API (`WebApplicationFactory`) el flujo CA-14.1 de punta a punta y la respuesta `403` del CA-14.5
- [ ] 6.3 Agregar las claves nuevas (si las hay) a `.env.example` sin valores, y documentar los endpoints con Swagger; verificar que `/swagger` lista los seis endpoints con su esquema de seguridad

## 7. Verificación de la HU

- [ ] 7.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-14.1 a CA-14.5, FA-1 a FA-5 y las reglas implícitas) está cubierto por al menos una prueba; verificar con `dotnet test` en verde para toda la solución
- [ ] 7.2 Ejecutar `openspec validate hu14-conformacion-comite-evaluador --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu14-conformacion-comite-evaluador` (lo hace Sergio).
- `openspec archive hu14-conformacion-comite-evaluador` para fusionar la capability `evaluacion` en `openspec/specs/`.
