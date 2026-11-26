# Tasks: HU-01 Registrar el perfil de postulante

Referencias:
- `design.md` (decisiones D-A1-01 a D-A1-10 y 1 a 5).
- `docs/ddd/area-1/06-agregado-postulante.md` y `11-value-objects.md`.
- Implementación de referencia: `src/Evaluacion`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Agregar a `docs/ddd/area-1/18-decisiones-y-supuestos.md` las decisiones D-A1-01 a D-A1-10 y las reglas RD-101 a RD-105.
- [ ] 1.2 Actualizar `06-agregado-postulante.md` con un perfil por cuenta (RD-101), la normalización de la identificación (RD-102) y la confidencialidad (RD-103).
- [ ] 1.3 Actualizar `16-trazabilidad-reglas.md` con RF-01, HU-01 y RD-101 a RD-105.

## 2. Esqueleto de `Ascenso.Postulaciones`

- [ ] 2.1 Crear `src/Postulaciones/Ascenso.Postulaciones.sln` con Domain, Application, Infrastructure, Api y los proyectos de prueba, siguiendo `src/Evaluacion`.
- [ ] 2.2 Escribir las pruebas de arquitectura (el dominio no depende de infraestructura ni de EF Core; los controladores solo usan MediatR) y verificar que fallan.
- [ ] 2.3 Configurar `Result`/`Error`, `ResultadoHttp`, comportamientos de MediatR, `IReloj`, `IUnidadDeTrabajo`, bitácora con trigger de solo inserción, outbox y despachador de Hangfire. Verificar que las pruebas pasan.
- [ ] 2.4 Configurar la autenticación con Keycloak y las políticas `Postulante`, `CoordinadorDelPrograma` y `ServicioInterno`; agregar las variables a `.env.example`.

## 3. Dominio

- [ ] 3.1 Escribir las pruebas de `Identificacion` (normalización y tipos V, E, P), `DatosDeContacto`, `DatosAcademicos` y `DatosSocioeconomicos` (FA-2) y verificar que fallan.
- [ ] 3.2 Escribir las pruebas de `Postulante.Registrar` y `Actualizar`: campos faltantes (CA-01.2, FA-1), campos cambiados sin valores socioeconómicos y sin evento si no hay cambios (RD-104). Verificar que fallan.
- [ ] 3.3 Implementar los value objects y el agregado. Verificar que pasan.

## 4. Aplicación

- [ ] 4.1 Escribir las pruebas de `RegistrarPerfil` y `ActualizarPerfil` con dobles de `IConvenios` e `ICalendarioAcademico`: universidad o carrera no elegible (CA-01.3, RD-105), segunda cuenta (RD-101), Área 3 no disponible (503). Verificar que fallan.
- [ ] 4.2 Escribir las pruebas de `ObtenerPerfil` con dueño, Coordinador responsable y Coordinador ajeno (CA-01.5, RD-103).
- [ ] 4.3 Implementar comandos, consultas y validadores. Verificar que pasan.

## 5. Infraestructura

- [ ] 5.1 Migración del esquema `postulaciones` con `postulantes` (índices únicos por cuenta e identificación, columnas socioeconómicas cifradas), `bitacora`, `outbox` y `eventos_procesados`.
- [ ] 5.2 Prueba de integración (Testcontainers): dos registros simultáneos con la misma identificación dejan uno solo (CA-01.4).
- [ ] 5.3 Prueba de integración: una falla al guardar no deja perfil ni bitácora (RN-03).
- [ ] 5.4 Adaptadores HTTP y simulados de `IConvenios` (Área 3) e `ICalendarioAcademico` (Área 7).

## 6. API y autorización

- [ ] 6.1 Endpoints de la decisión 5 con sus políticas y códigos HTTP.
- [ ] 6.2 Pruebas de API: cuenta sin correo verificado (403), respuesta 400 con todos los campos faltantes, 422 por identificación duplicada sin datos del otro perfil (FA-3).

## 7. Verificación de la HU

- [ ] 7.1 Verificar que cada escenario del spec (CA-01.1 a CA-01.6, FA-1 a FA-5, RD-101 a RD-105, RN-03) tiene al menos una prueba. CA-01.6 se completa con la prueba de la copia del perfil en HU-05.
- [ ] 7.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 7.3 Ejecutar `openspec validate hu01-registrar-perfil-postulante --strict`.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu01-registrar-perfil-postulante` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu01-registrar-perfil-postulante --yes`.
