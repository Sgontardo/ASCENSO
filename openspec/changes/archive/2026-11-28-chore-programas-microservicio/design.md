# Design: Programas como microservicio

Ver `proposal.md` (Why) y `specs/programas-y-fondos/spec.md` (requisitos). Plantilla: `src/Evaluacion` (Área 2). Base común: `docker-compose.yml`, `deploy/postgres/init.sql` y `docs/acuerdos/base-comun-docker-compose.md`.

## Context

- **Hoy:**
  - `src/Becas.{Domain,Application,Infrastructure,Api}` y `tests/Becas.*`, con 286, 226 y 80 pruebas en verde.
  - EF Core sobre SQLite con `EnsureCreated`; convertidores JSON para la configuración y el historial; `VersionDeRevision` como token de concurrencia.
  - `TestAuthHandler` en todos los entornos.
  - Los eventos de dominio solo alimentan la bitácora local, por MediatR en la misma transacción.
- **El Área 2 ya resuelve** PostgreSQL (`CadenaDeConexion`, `FabricaDeDiseno`, migraciones), JWT (`Seguridad/`), outbox (`UnidadDeTrabajo`, `DespachadorDeOutbox`, `Publicadores`, `SerializadorDeEventos`), receptor (`IntegracionEventosController`, `EventoProcesado`) y Hangfire. Se **copia** su estructura; no se referencia su proyecto.

## Decisions

### 1. Nombre: `src/Programas/Ascenso.Programas.*` (decidido por el responsable del área)

Igual que el plan y que las Áreas 1 y 2 (`Ascenso.Postulaciones`, `Ascenso.Evaluacion`).
- **Proyectos:** `Ascenso.Programas.{Domain,Application,Infrastructure,Api}`.
- **Pruebas:** `src/Programas/tests/Ascenso.Programas.{Domain,Application,Integration}.Tests` y `Ascenso.Programas.ArchitectureTests`.
- **Solución propia** y `Directory.Build.props`, copiado del Área 2.

Los movimientos se hacen con `git mv`, para conservar el historial. El renombre de namespaces es mecánico (`Becas.` → `Ascenso.Programas.`) y lo verifican las pruebas. Se elimina `Ascenso.sln` de la raíz.

*Alternativa descartada:* `src/Becas/Becas.*` (sin renombrar namespaces). Rompe la convención del equipo y obliga a corregir el plan y el compose.

### 2. PostgreSQL con Npgsql, snake_case y esquema `programas`

- `UseNpgsql` + `UseSnakeCaseNamingConvention()`, historial de migraciones en `programas.__ef_migrations_history`.
- **`CadenaDeConexion`**, igual que el Área 2: `ConnectionStrings:Programas` si existe (pruebas); si no, `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_DB`, `POSTGRES_USER` y `POSTGRES_PASSWORD`. Sin valores por defecto con credenciales.
- **`FabricaDeDiseno`** para `dotnet ef`, y la herramienta `dotnet-ef` en `dotnet-tools.json`.
- **Migración `Inicial`** con todo el modelo actual (programas, aportes, ajustes, donantes, bitácora). `Program.cs` aplica `MigrateAsync()` al arrancar **solo en Development**. Se retira `EnsureCreated`.
- **Columnas JSON** (configuración, historial de revisiones) como `jsonb`, con los mismos convertidores.
- **`DateTimeOffset` → `timestamptz`:** Npgsql solo acepta desplazamiento 0, así que un convertidor normaliza a UTC todas las propiedades `DateTimeOffset`. Ejemplo: `FechaDelAporte` puede venir con -04:00 desde la API.
- **Concurrencia:** se mantiene `VersionDeRevision` como token. *Alternativa descartada:* `xmin`. Quitaría un concepto del dominio que la HU-28 usa (la versión revisada) y cambiaría su comportamiento.
- **Unicidad de la identificación del donante:** `UnitOfWork` reconoce `PostgresException` con `SqlState` 23505 y el nombre del índice, en lugar del mensaje de SQLite.
- **Ordenamiento:** los ordenamientos que hoy se hacen en memoria por limitación de SQLite se pueden quedar así. Moverlos a SQL es una mejora opcional.

### 3. Pruebas de integración con Testcontainers

Un fixture levanta PostgreSQL 16 en un contenedor, aplica la migración y comparte la base por colección, como el `BaseDeDatosFixture` del Área 2. Las pruebas de persistencia y de API de la HU-26 a la HU-29 pasan a esa base. Requisito: Docker en marcha. Las pruebas de Dominio y Aplicación no cambian.

### 4. JWT de Keycloak (copia de `Ascenso.Evaluacion.Api/Seguridad`)

- **Autoridad** `{KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}`, audiencia `KEYCLOAK_AUDIENCIA` (o `KEYCLOAK_CLIENT_ID`), `MapInboundClaims = false`.
- **Roles:** se leen de `realm_access.roles` y se convierten en claims de rol.
- **2FA:** `amr` contiene `otp`.
- **`ClaimsDeAscenso`** concentra los nombres de los claims y los roles: `Direccion`, `Coordinador`, `AdministradorFinanciero`, `Integracion`.
- **Políticas:** se conservan los nombres de hoy (`RequiereDireccion2FA`, `RequiereCoordinador2FA`, `RequiereUsuarioInterno2FA`, `RequiereFinanzasODireccion2FA`), ahora con `RequireRole` y la verificación de segundo factor. Se agrega `IntegracionDeEventos`.
- **`UsuarioActualDesdeClaims`** lee `sub`, los roles del realm y `amr`. `AutorizacionBehavior` y `AlcanceDelProgramaBehavior` no cambian: siguen siendo la segunda verificación, en la aplicación.
- **Política por defecto (`FallbackPolicy`):** toda ruta sin `[Authorize]` explícito exige un usuario autenticado; solo `GET /salud` usa `AllowAnonymous`.
- **Tipo de usuario:** Keycloak envía también roles por defecto (`default-roles-ascenso`, `offline_access`); `UsuarioActualDesdeClaims` toma el rol del realm que sea un tipo de usuario del Área 3. El claim `2fa` y `NameIdentifier` del antiguo `TestAuthHandler` ya no se aceptan.
- **Se retira `TestAuthHandler`.** Además de leer encabezados `X-Test-*`, sin encabezados trataba a cualquiera como Dirección con 2FA. `ApiDePrueba` firma tokens con una clave simétrica de prueba y solo reemplaza la clave del validador; la validación es la de producción. Es el único lugar con autenticación de prueba.

### 5. Rutas bajo `/api/programas`

| Hoy | Queda |
|---|---|
| `/api/programas/...` | igual |
| `/api/donantes`, `/api/donantes/{id}`, `/api/donantes/{id}/contacto`, `/api/donantes/{id}/desactivacion` | `/api/programas/donantes...` |
| `/api/aportes?...` | `/api/programas/aportes?...` |
| `/api/programas/{id}/aportes`, `.../ajustes` | igual |

`/api/programas/{id:guid}` no choca con `/api/programas/donantes`, porque la restricción `guid` lo evita.

Se retira también el alias `/api/programas-de-beca` (duplicado de `/api/programas` desde la HU-26, sin uso): un gateway que enruta `/api/programas/...` no lo enviaría al servicio. `POST /internos/eventos` y `GET /salud` son rutas técnicas, fuera del prefijo y fuera de OpenAPI.

### 6. Outbox y Hangfire (D-A3-01; sobre del Área 2, D-A3-06)

- **Tabla `programas.outbox`** con `id` (= `eventoId`), `tipo`, `ocurrido_en`, `correlacion`, `contenido` (`jsonb`), `enviado_en`, `intentos` y `ultimo_error`.
- **Escritura en la misma transacción:** el puerto de la aplicación `IBandejaDeSalida` (implementado por `BandejaDeSalidaEnOutbox`) agrega el mensaje al mismo `DbContext`, y `TransaccionBehavior` lo guarda junto con el cambio y la bitácora. Si la operación falla, no queda mensaje. Lo usan dos caminos:
  - los casos de uso de la HU-27 a la HU-29, que publican por MediatR: `EscritorDeOutbox<TEvento>`, un manejador cerrado por cada tipo de evento del dominio, registrado al arrancar;
  - los tres casos de uso de la HU-26 (registrar, modificar, cambiar coordinador), que escriben su bitácora directamente con más detalle que sus manejadores: llaman a `IBandejaDeSalida` explícitamente. Pasarlos a MediatR empobrecería su bitácora; queda como mejora de la deuda 4 del DDD.
- **Traducción explícita por evento (`TraductorDeEventosDeIntegracion`):** no se serializa el evento de dominio tal cual. Cada tipo tiene un contenido acordado (camelCase, enums como texto, ids como uuid). `DonanteActualizado` publica solo `campos` modificados, nunca el contacto, y ningún evento lleva identificación, correo ni teléfono. Un evento sin traducción no se publica.
- **`DespachadorDeOutbox`:** trabajo recurrente de Hangfire que corre cada minuto. Toma los pendientes, los envía con `POST` y el sobre `{eventoId, tipo, origen: "Ascenso.Programas", ocurridoEn, correlacion, contenido}` a cada URL de `EVENTOS_DESTINOS` (lista separada por comas), y los marca enviados. Si un destino falla, incrementa `intentos`, guarda el error y reintenta en la siguiente corrida. Sin destinos configurados, deja constancia en el log, como el Área 2.
- **Hangfire** con `Hangfire.PostgreSql` en la misma base, esquema `hangfire`. Se desactiva con `Hangfire:Habilitado=false` en las pruebas.

### 7. `condiciones-de-otorgamiento` se pospone a la HU-33

El Área 2 espera `{cupoDelCiclo, presupuestoDisponible, montosEstimados[{postulacionId, montoEstimado}]}`. El monto estimado sale del costo de matrícula de la carrera (HU-31) y de la cobertura. El presupuesto disponible real descuenta las reservas (HU-33). Exponerlo ahora daría números falsos. Se implementa con la HU-33, y el Área 2 sigue con su simulado (`CondicionesDelPrograma:UsarSimulado`).

### 8. Receptor `POST /internos/eventos`

- Política `IntegracionDeEventos`: rol `Integracion`, o Dirección con 2FA para pruebas manuales.
- Tabla `programas.eventos_procesados (evento_id, tipo, procesado_en)`. Un `eventoId` repetido responde 200 sin volver a procesarlo.
- **Manejadores por `tipo`** en un registro. Hoy no hay ninguno: los eventos que consume el Área 3 (`RankingEmitido`, `BecaRevocada`, `DesembolsoPagado`…) llegan con la HU-33 y siguientes. Un tipo sin manejador responde 200 y se registra como procesado.

### 9. Despliegue

- **`GET /salud`** responde 200 sin autenticación.
- **`launchSettings.json`** en el puerto 5003.
- **`Dockerfile`** multi-etapa en `src/Programas/`, con la API escuchando en el 8080 del contenedor.
- **`docker-compose.yml`:** se activa el bloque `programas` con `build: ./src/Programas`, en `Development` (aplica las migraciones), con `POSTGRES_PORT=5432` y `KEYCLOAK_AUDIENCIA=programas-api` propios del contenedor. El puerto del host es `PROGRAMAS_PORT` (5003 por defecto), por si está ocupado en la máquina.
- **`.env.example`:** se agrega `EVENTOS_DESTINOS`.

## Risks / Trade-offs

- **PR 1 es grande** (cientos de archivos movidos). Mitigación: solo mudanza y base de datos, sin lógica nueva; `git mv` conserva el historial y las pruebas prueban que nada cambió. Antes de empezar hay que avisar al equipo de no tocar `src/Becas.*`.
- **Docker obligatorio** para las pruebas de integración. Ya lo exige la base común.
- **Roles del realm:** los nombres dependen del realm del Área 7. Si cambian, solo cambia `ClaimsDeAscenso`.
- **Pruebas que dependen del orden de los datos:** con PostgreSQL compartido por colección, las pruebas usan datos únicos (nombres e identificaciones aleatorios), como ya lo hace la HU-29.

## Open Questions

- **Área 1:** `ConveniosHttpAdapter` llama a `api/convenios/universidades-vigentes` y `api/convenios/universidades/{id}/carreras` con base `http://localhost:5003`. Con el prefijo del plan quedarían en `{AREA3_PROGRAMAS_URL}/convenios/...`, con `AREA3_PROGRAMAS_URL=http://programas:8080/api/programas`. Se acuerda con el Área 1 al hacer la HU-30.
- **Área 7:** confirmar los nombres de los roles del realm y si el JWT trae `programas` (programas a cargo del Coordinador).
- **Emisor del token dentro de Docker (fase 5, con el Área 7):** el servicio valida la autoridad `http://keycloak:8080/realms/ascenso`, pero un token pedido desde el navegador trae `iss = http://localhost:8080/...`. Hay que fijar el nombre público de Keycloak (`KC_HOSTNAME`) o aceptar ambos emisores al armar el gateway y el frontend.
- **Área 6:** confirmar la lista de eventos del Área 3 que quiere recibir. Por ahora se publican todos los que tienen traducción.
