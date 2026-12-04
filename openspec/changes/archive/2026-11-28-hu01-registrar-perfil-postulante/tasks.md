# Tasks: HU-01 Registrar el perfil de postulante

Referencias:
- `design.md` (decisiones D-A1-01 a D-A1-10 y 1 a 5).
- `docs/ddd/area-1/06-agregado-postulante.md` y `11-value-objects.md`.
- Implementación de referencia: `src/Evaluacion`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Agregar a `docs/ddd/area-1/18-decisiones-y-supuestos.md` las decisiones D-A1-01 a D-A1-10 y las reglas RD-101 a RD-105.
- [x] 1.2 Actualizar `06-agregado-postulante.md` con un perfil por cuenta (RD-101), la normalización de la identificación (RD-102) y la confidencialidad (RD-103).
- [x] 1.3 Actualizar `16-trazabilidad-reglas.md` con RF-01, HU-01 y RD-101 a RD-105.

## 2. Esqueleto de `Ascenso.Postulaciones`

- [x] 2.1 Crear `src/Postulaciones/Ascenso.Postulaciones.sln` con Domain, Application, Infrastructure, Api y los proyectos de prueba, siguiendo `src/Evaluacion`.
- [x] 2.2 Escribir las pruebas de arquitectura (el dominio no depende de infraestructura ni de EF Core; los controladores solo usan MediatR) y verificar que fallan.
- [x] 2.3 Completar infraestructura base de mensajería y bitácora (ya existen `Result`/`Error`, `ResultadoHttp`, comportamientos de MediatR, `IReloj` e `IUnidadDeTrabajo`): agregar el trigger `BEFORE UPDATE OR DELETE` de solo inserción en `bitacora` en la migración, configurar Hangfire (`Hangfire:Habilitado`, esquema `hangfire_postulaciones`) y reemplazar el stub de `DespachadorDeOutbox` con `TrabajoDespacharOutbox` + `IPublicadorDeIntegracion` (HTTP configurable o log en desarrollo, como `src/Evaluacion`). Verificar con pruebas que el outbox y el trigger funcionan.
- [x] 2.4 Corregir la configuración de autenticación con Keycloak en `ConfiguracionDeSeguridad.cs` (ya existen las políticas `Postulante`, `CoordinadorDelPrograma` y `ServicioInterno`): mapear `realm_access.roles` del JWT a `ClaimTypes.Role`, fijar `MapInboundClaims = false`, derivar `RequireHttpsMetadata` del protocolo de la URL y mover `ContextoDeUsuarioMiddleware` antes de `UseAuthorization()` en `Program.cs`. Eliminar el connection string hardcodeado con `Username=postgres;Password=postgres` de `DependencyInjection.cs` y agregar todas las variables de `Postulaciones` a `.env.example` (incluida la clave de cifrado).

## 3. Dominio

- [x] 3.1 Escribir las pruebas de `Identificacion` (normalización y tipos V, E, P), `DatosDeContacto`, `DatosAcademicos` y `DatosSocioeconomicos` (FA-2) y verificar que fallan.
- [x] 3.2 Escribir las pruebas de `Postulante.Registrar` y `Actualizar`: campos faltantes (CA-01.2, FA-1), campos cambiados sin valores socioeconómicos y sin evento si no hay cambios (RD-104). Verificar que fallan.
- [x] 3.3 Implementar los value objects y el agregado. Verificar que pasan.

## 4. Aplicación

- [x] 4.1 Escribir las pruebas de `RegistrarPerfil` y `ActualizarPerfil` con dobles de `IConvenios` e `ICalendarioAcademico`: universidad o carrera no elegible (CA-01.3, RD-105), segunda cuenta (RD-101), Área 3 no disponible (503). Verificar que fallan.
- [x] 4.2 Escribir las pruebas de `ObtenerPerfil` con dueño, Coordinador responsable y Coordinador ajeno (CA-01.5, RD-103).
- [x] 4.3 Implementar comandos, consultas y validadores. Verificar que pasan.

## 5. Infraestructura

- [x] 5.1 Generar la migración EF Core inicial bajo `Persistencia/Migraciones/` para el esquema `postulaciones` (`postulantes` con índices únicos `ux_postulantes_cuenta_id` y `ux_postulantes_identificacion` + `xmin`, `bitacora` con trigger append-only que impida `UPDATE` y `DELETE`, `outbox` y `eventos_procesados`), y **reemplazar el placeholder `CifradorBase64Simple`** en `Repositorios.cs` por cifrado simétrico real (p. ej. AES-GCM usando clave desde configuración `POSTULACIONES_CLAVE_CIFRADO`, con clave fija/efímera solo en `Development`/`Testing`).
- [x] 5.2 Poblar `Ascenso.Postulaciones.Integration.Tests` con prueba de integración (Testcontainers / PostgreSQL real): migración aplicada, cifrado real en reposo (sin texto plano ni Base64 en BD), dos registros simultáneos con la misma identificación dejando uno solo (`CA-01.4`) y concurrencia optimista del flujo de actualización (lectura del caso de uso → guardado ajeno → `409` por `Perfil.Concurrencia`).
- [x] 5.3 Prueba de integración (Testcontainers): rechazo de `UPDATE`/`DELETE` sobre `bitacora` y rollback atómico cuando una falla al guardar no deja perfil ni bitácora (`RN-03`).
- [x] 5.4 Adaptadores HTTP y simulados de `IConvenios` (Área 3) e `ICalendarioAcademico` (Área 7).

## 6. API y autorización

- [x] 6.1 Endpoints de la decisión 5 con sus políticas y códigos HTTP.
- [x] 6.2 Pruebas de API con `WebApplicationFactory` (en `Ascenso.Postulaciones.Integration.Tests`): `401` sin token, `403` sin `email_verified` (`RD-101`), `400` con todos los campos faltantes (`CA-01.2`, `FA-1`, `FA-2`), `409` segunda cuenta (`RD-101`), `422` universidad/carrera no elegible o identificación duplicada sin datos del otro perfil (`CA-01.3`, `CA-01.4`, `FA-3`), `200` `PUT /perfil` registrando `PerfilDePostulanteActualizado` sin valores socioeconómicos en bitácora (`FA-5`, `RD-104`) y `CA-01.5` en `GET /postulantes/{id}`.

## 7. Verificación de la HU

- [x] 7.1 Verificar que cada escenario del spec (`CA-01.1` a `CA-01.6`, `FA-1` a `FA-5`, `RD-101` a `RD-105`, `RN-03`) tiene al menos una prueba (`CA-01.6` y `TienePostulacionEnviadaEnProgramasAsync` completo quedan documentados para completarse con la tabla `postulaciones` en HU-05).
- [x] 7.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln` (Domain, Application, Architecture e Integration con Testcontainers todos en verde).
- [x] 7.3 Ejecutar `openspec.cmd validate hu01-registrar-perfil-postulante --strict`.

## Workflow follow-up

- Abrir el PR de `feature/hu01-registrar-perfil-postulante` hacia `develop`; el merge lo hace Sergio.
- Tras el merge (o antes del PR según flujo del equipo), archivar con `openspec.cmd archive hu01-registrar-perfil-postulante --yes`.
