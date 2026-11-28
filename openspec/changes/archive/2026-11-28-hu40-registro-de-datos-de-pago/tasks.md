# Tasks: HU-40 Registrar los datos de pago del becario

Referencias: `design.md` (decisiones 1 a 7), `docs/ddd/area-4/07-agregado-datos-de-pago.md` y `docs/ddd/area-4/15-decisiones-y-supuestos.md`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto del microservicio `Ascenso.Desembolsos`

- [x] 1.1 Crear `src/Desembolsos/Ascenso.Desembolsos.sln` con los proyectos `Ascenso.Desembolsos.{Domain,Application,Infrastructure,Api}` y `tests/Ascenso.Desembolsos.{Domain.Tests,Application.Tests,Integration.Tests,ArchitectureTests}` (.NET 8), sus referencias (Api → Infrastructure → Application → Domain) y los paquetes (MediatR, FluentValidation, Npgsql EF Core, Hangfire, xUnit, FluentAssertions, NSubstitute, NetArchTest, Testcontainers.PostgreSql); verificar con `dotnet build` sin errores
- [x] 1.2 Escribir las pruebas de arquitectura (NetArchTest): Domain no depende de Application, Infrastructure, EF Core, MediatR ni ASP.NET; Application no depende de Infrastructure ni de Api; verificar que pasan con `dotnet test`
- [x] 1.3 Escribir las pruebas e implementar en `Domain/Comun` `Result`, `Result<T>`, `Error` (con `Error.Ninguno`, `Error.AccesoDenegado`, `Error.Validacion`), `RaizDeAgregado`, `IEventoDeDominio` y los ids tipados `BecarioId`, `BecaId`, `UsuarioId` (`readonly record struct`); verificar que pasan

## 2. Dominio: agregado `DatosDePagoDelBecario`

- [x] 2.1 Escribir las pruebas de `DatosBancarios.Crear`: datos completos válidos (CA-40.1), campos faltantes (FA-1), cuenta de 15 dígitos para un banco de 20 (CA-40.2), `Enmascarado()` devuelve "•••• 1234"; verificar que fallan (rojo)
- [x] 2.2 Implementar `DatosBancarios`, `TitularDeLaCuenta`, `TipoDeCuenta`, `ReglaDeCuenta` y `DatosDePagoErrors`; verificar que pasan
- [x] 2.3 Escribir las pruebas de `DatosDePagoDelBecario.Registrar`: registro válido con un solo `DatosDePagoRegistrados` que lleva solo los últimos 4 dígitos, titular distinto sin confirmación → `DatosDePago.TitularTerceroSinConfirmar`, titular distinto con confirmación (FA-2); implementar y verificar que pasan

## 3. Aplicación: caso de uso con MediatR

- [x] 3.1 Definir los puertos `IDatosDePagoRepository`, `IConsultaEstadoBeca`, `IReglasDeCuentaPorBanco`, `IProtectorDeDatos`, `IUnidadDeTrabajo`, `IUsuarioActual` (id, rol, `BecarioId`, `Identificacion`, `Tiene2FA`) e `IReloj`, las interfaces marcadoras `IComando` e `IConsulta`, y los DTOs `DatosDePagoDto` (enmascarado); verificar con `dotnet build`
- [x] 3.2 Escribir las pruebas e implementar los behaviors `RegistroTecnicoBehavior`, `ValidacionBehavior` y `TransaccionBehavior` (confirma solo si el `Result` es éxito; revierte si es fallo o excepción); verificar que pasan
- [x] 3.3 Escribir las pruebas de `RegistrarDatosDePagoHandler` con NSubstitute: beca de otro becario o no Otorgada/Activa → rechazo, segundo registro → `DatosDePago.YaRegistrados` (CA-40.3), banco sin regla → `Validacion`; implementar el comando, su validador y el handler; verificar que pasan
- [x] 3.4 Implementar la consulta `ObtenerMisDatosDePago` (devuelve solo el DTO enmascarado); verificar con pruebas de aplicación

## 4. Infraestructura: persistencia, cifrado, bitácora y outbox

- [x] 4.1 Configurar `DesembolsosDbContext` (Npgsql, esquema `desembolsos`) con los mapeos de `datos_de_pago`, `reglas_de_cuenta_por_banco`, `bitacora`, `outbox` y `eventos_procesados`, y concurrencia optimista con `xmin`; crear la migración inicial (con el disparador que rechaza `UPDATE` y `DELETE` en `bitacora`) y verificar con `dotnet ef database update` (conexión desde `POSTGRES_*`)
- [x] 4.2 Implementar `DatosDePagoRepository` y `ProtectorDeDatos` (Data Protection); verificar con pruebas de integración (Testcontainers) que el número se guarda cifrado, que dos registros simultáneos del mismo becario producen un solo guardado (CA-40.3) y que el contexto de lectura nunca devuelve el número completo
- [x] 4.3 Implementar `UnidadDeTrabajo.ConfirmarAsync` (eventos → filas de `bitacora` y `outbox` en la misma transacción); verificar con pruebas de integración que un registro exitoso deja su fila de bitácora (actor, becario, últimos 4, fecha y hora) y su mensaje en outbox, que uno rechazado no deja ninguna, que si falla la bitácora el registro no se confirma y que un `UPDATE` sobre `bitacora` es rechazado
- [x] 4.4 Implementar el despachador recurrente del outbox con Hangfire (adaptador de publicación hacia el Área 6 y registro en `eventos_procesados`); verificar con una prueba de integración que un mensaje se entrega una sola vez aunque el despachador corra dos veces
- [x] 4.5 Implementar `ReglasDeCuentaPorBanco` (lee `reglas_de_cuenta_por_banco`), `ConsultaEstadoBecaSeguimiento` (HTTP, `SEGUIMIENTO_URL`) y `ConsultaEstadoBecaSimulada` (solo `Development` y pruebas; el servicio no arranca en producción sin la configuración real); verificar con una prueba con servidor HTTP simulado

## 5. API y autorización

- [x] 5.1 Configurar `AddJwtBearer` contra Keycloak (`KEYCLOAK_*`), la política `Becario` e `IUsuarioActual` a partir de los claims (`ClaimsDeAscenso`); el esquema de prueba vive solo en `Integration.Tests`; verificar que sin token responde `401` y con el `becarioId` de otro responde `403` *(política e identidad verificadas en 5.1; el 401/403 HTTP de punta a punta queda en la 5.2 con el controlador)*
- [x] 5.2 Implementar `DatosDePagoController` con los dos endpoints de `design.md` (decisión 6) y `ResultadoHttp` (`400`, `403`, `404`, `409`, `422`); verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers) los escenarios CA-40.1 a CA-40.4 de punta a punta
- [x] 5.3 Agregar a `.env.example` las claves nuevas sin valores (`SEGUIMIENTO_URL`, `KEYCLOAK_*`, `POSTGRES_*`, claves de protección de datos, URL del despachador) y documentar los endpoints con Swagger; verificar que `/swagger` lista los dos endpoints con su esquema de seguridad

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno (CA-40.1 a CA-40.4, FA-1 a FA-3 y bitácora) está cubierto por al menos una prueba; verificar con `dotnet test src/Desembolsos/Ascenso.Desembolsos.sln` en verde
- [x] 6.2 Ejecutar `openspec validate 2026-11-24-hu40-registro-de-datos-de-pago --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu40-registro-de-datos-de-pago`.
- `openspec archive 2026-11-24-hu40-registro-de-datos-de-pago` para fusionar la capability `desembolsos` en `openspec/specs/`.