# Tasks: Programas como microservicio

Referencias: `design.md` (decisiones 1 a 9), `docs/acuerdos/base-comun-docker-compose.md` y la plantilla `src/Evaluacion`.

Se entrega en **dos PR**. Antes del PR 1 hay que avisar al equipo de no tocar `src/Becas.*` hasta que se mergee. Las pruebas que ya existen deben seguir en verde en cada paso; las pruebas nuevas se escriben antes que el código (TDD).

## Parte 1 · PR 1: mudanza y PostgreSQL

### 1. Mudanza y nombres
- [x] 1.1 Crear `src/Programas/` con `Directory.Build.props` (copiado del Área 2). *Aviso al equipo de no tocar `src/Becas.*`: a cargo de José.*
- [x] 1.2 Mover con `git mv` los 4 proyectos y las 3 suites de prueba a `src/Programas/Ascenso.Programas.*` y `src/Programas/tests/Ascenso.Programas.*.Tests`, y renombrar los `.csproj`.
- [x] 1.3 Renombrar namespaces y `using` de `Becas.` a `Ascenso.Programas.`, y ajustar las referencias entre proyectos.
- [x] 1.4 Crear `Ascenso.Programas.sln` y eliminar `Ascenso.sln` de la raíz.
- [x] 1.5 Compilar sin advertencias y correr las tres suites: deben dar los mismos resultados que antes (286 / 226 / 80).

### 2. PostgreSQL
- [x] 2.1 Escribir las pruebas de `CadenaDeConexion` (explícita, desde `POSTGRES_*` y falta de configuración) y verificar que fallan.
- [x] 2.2 Cambiar a Npgsql con snake_case y esquema `programas`; agregar `CadenaDeConexion`, `FabricaDeDiseno`, `dotnet-tools.json` con `dotnet-ef`, columnas `jsonb` y el convertidor de `DateTimeOffset` a UTC.
- [x] 2.3 Traducir la violación de unicidad de PostgreSQL (23505) en `IdentificacionDuplicadaException`.
- [x] 2.4 Generar la migración `Inicial`, aplicar `MigrateAsync()` al arrancar solo en Development y retirar `EnsureCreated`.

### 3. Pruebas sobre PostgreSQL real
- [x] 3.1 Agregar el fixture de Testcontainers (PostgreSQL 16 con la migración aplicada) y pasar a él las pruebas de persistencia y de API.
- [x] 3.2 Agregar `Ascenso.Programas.ArchitectureTests` con NetArchTest: el dominio no depende de infraestructura, la aplicación no depende de la infraestructura ni de la API, y nadie referencia proyectos de otra área.
- [x] 3.3 Las cuatro suites en verde y sin advertencias. Levantar la API contra el PostgreSQL de la base común y comprobar que la migración crea las tablas en `ascenso_programas`.

### 4. Cierre del PR 1
- [x] 4.1 Actualizar las rutas en `docs/ddd/area-3` (README, 06, 12, 18 y 19: D-A3-10 y deuda filas 1 y 6).
- [x] 4.2 Un commit y PR hacia `develop` (PR #60).

## Parte 2 · PR 2: seguridad, eventos y despliegue

### 5. JWT de Keycloak
- [x] 5.1 Escribir las pruebas de API de seguridad: sin token → 401; otro emisor o vencido → 401; encabezado `X-Test-Role` → 401; rol sin `otp` → 403; Dirección con `otp` → 201. Verificar que fallan.
- [x] 5.2 Copiar y adaptar `Seguridad/` del Área 2 (`ClaimsDeAscenso`, configuración JWT, roles del realm, segundo factor), reescribir las políticas, adaptar `UsuarioActualDesdeClaims` y retirar `TestAuthHandler`.
- [x] 5.3 `ApiDePrueba` firma tokens con una clave de prueba; ajustar las pruebas de API de la HU-26 a la HU-29 para usar tokens en lugar de encabezados.

### 6. Rutas bajo `/api/programas`
- [x] 6.1 Escribir las pruebas: donantes en `/api/programas/donantes`, aportes en `/api/programas/aportes`; `/api/donantes` → 404. Verificar que fallan.
- [x] 6.2 Mover las rutas de `DonantesController` y `AportesController`, y ajustar el ayudante `RegistrarDonanteAsync`.

### 7. Outbox y Hangfire
- [x] 7.1 Escribir las pruebas del traductor: un contenido por evento, sin datos personales (`DonanteActualizado` solo con los campos), y un evento sin traducción no se publica. Verificar que fallan.
- [x] 7.2 Escribir las pruebas de integración: el mensaje se guarda en la misma transacción; una operación rechazada no deja mensaje. Verificar que fallan.
- [x] 7.3 Implementar la tabla outbox, el manejador genérico que escribe en ella y `TraductorDeEventosDeIntegracion`, con su migración.
- [x] 7.4 Escribir las pruebas del despachador (sobre acordado, varios destinos, destino caído → reintento, sin destinos → log) y luego implementar `DespachadorDeOutbox`, el publicador HTTP y el trabajo recurrente de Hangfire (`Hangfire.PostgreSql`, `EVENTOS_DESTINOS`).

### 8. Receptor de eventos
- [x] 8.1 Escribir las pruebas: duplicado → 200 sin reprocesar; tipo desconocido → 200; Coordinador → 403; rol `Integracion` → 200. Verificar que fallan.
- [x] 8.2 Implementar `POST /internos/eventos`, la tabla `eventos_procesados`, el registro de manejadores por tipo (vacío por ahora) y la política `IntegracionDeEventos`.

### 9. Despliegue
- [x] 9.1 Prueba de `GET /salud` → 200 sin token; luego implementarlo.
- [x] 9.2 Fijar el puerto 5003 en `launchSettings.json` y crear el `Dockerfile` multi-etapa.
- [x] 9.3 Activar el servicio `programas` en `docker-compose.yml` y agregar `EVENTOS_DESTINOS` a `.env.example`.
- [x] 9.4 `docker compose up -d --build`: el servicio arranca, aplica la migración y responde `/salud`.

### 10. Verificación y cierre
- [x] 10.1 Recorrer los escenarios de `specs/programas-y-fondos/spec.md` y comprobar que cada uno tiene su prueba. Todas las suites en verde y sin advertencias.
- [x] 10.2 Revisar los 10 criterios de "servicio listo" del plan; anotar como pendiente `condiciones-de-otorgamiento` (decisión 7, HU-33).
- [x] 10.3 Actualizar `docs/ddd/area-3/19` (deuda filas 4 y 5) y la guía de la base común.
- [x] 10.4 Un commit y PR hacia `develop` (PR #61). Change archivado después del merge.

## Workflow follow-up
- Avisar al Área 2 que `condiciones-de-otorgamiento` llega con la HU-33.
- Acordar con el Área 1 las rutas de convenios (HU-30) y con el Área 7 los roles del realm.
