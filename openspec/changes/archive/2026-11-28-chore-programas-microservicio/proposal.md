# Proposal: Programas como microservicio (cambio técnico)

## Why

El Área 3 tiene implementadas la HU-26 a la HU-29, pero en `src/Becas.*`, sobre SQLite con `EnsureCreated`, sin validar el JWT de Keycloak y sin publicar eventos. Para que la integración funcione (fases 2 y 4 del plan de implementación de microservicios, 25-nov) y antes de seguir con la HU-30, Programas debe cumplir los 10 criterios de "servicio listo" del plan, como ya lo hace el Área 2 (`src/Evaluacion`).

Hacerlo ahora evita trabajo doble: cada HU nueva sobre SQLite y `src/Becas.*` habría que moverla y migrarla otra vez. El DDD del área ya lo dejó como deuda técnica (`docs/ddd/area-3/19`, filas 1, 4, 5 y 6; D-A3-01 y D-A3-10) y el design de la HU-29 (decisión 9) lo mandó a este cambio propio.

No cambia ninguna regla de negocio: las pruebas de la HU-26 a la HU-29 deben seguir en verde con el mismo comportamiento.

## What Changes

**Parte 1 (PR 1): mudanza y PostgreSQL**
- **Carpeta y nombres:** `src/Becas.*` y `tests/Becas.*` pasan a `src/Programas/Ascenso.Programas.{Domain,Application,Infrastructure,Api}` y `src/Programas/tests/Ascenso.Programas.{Domain,Application,Integration,Architecture}Tests`, con `Ascenso.Programas.sln` y `Directory.Build.props` propios. Los namespaces `Becas.*` pasan a `Ascenso.Programas.*`. Se elimina `Ascenso.sln` de la raíz, que solo contenía a Programas.
- **PostgreSQL:** Npgsql y nombres en snake_case, esquema `programas`, base `ascenso_programas` de la base común, cadena de conexión desde `POSTGRES_*` y migración inicial. Las migraciones se aplican al arrancar solo en desarrollo, y se retira `EnsureCreated`.
- **Pruebas de integración** sobre PostgreSQL real con Testcontainers, en lugar de SQLite en memoria.
- **Prueba de arquitectura** con NetArchTest: el dominio no depende de infraestructura y nadie referencia proyectos de otra área.

**Parte 2 (PR 2): seguridad, eventos y despliegue**
- **JWT de Keycloak** en cada endpoint (`KEYCLOAK_URL`, `KEYCLOAK_REALM`, `KEYCLOAK_AUDIENCIA`): los roles se leen de `realm_access.roles` y la 2FA de `amr = otp`, como el Área 2. Se retira el `TestAuthHandler`, que hoy acepta encabezados `X-Test-*` en cualquier entorno. Las pruebas firman tokens con una clave de prueba.
- **Rutas bajo `/api/programas`:** `/api/donantes` pasa a `/api/programas/donantes` y `/api/aportes` a `/api/programas/aportes`.
- **Outbox + Hangfire:** los eventos de integración se guardan en la tabla outbox, en la misma transacción que el cambio. Un trabajo de Hangfire los envía por HTTP con el sobre del Área 2 a `EVENTOS_DESTINOS`. El contenido sale de una traducción explícita por evento, sin datos personales del donante.
- **Receptor `POST /internos/eventos`:** exige el rol `Integracion`, descarta los duplicados por `eventoId` y responde 200 a los tipos que no maneja.
- **`GET /salud`, puerto 5003, Dockerfile** y el servicio `programas` activo en `docker-compose.yml`.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: requisitos de acceso con JWT, eventos de integración, receptor de eventos, salud del servicio y rutas bajo el prefijo del servicio.

## Impact

- **Equipo:** la solución del Área 3 pasa a ser `src/Programas/Ascenso.Programas.sln`. Quien abría `Ascenso.sln` debe abrir esa.
- **API:** cambian las rutas de donantes y aportes. Todas las llamadas exigen un JWT de Keycloak. El realm `ascenso` del Área 7 debe traer los roles `Direccion`, `Coordinador`, `AdministradorFinanciero` e `Integracion`.
- **Área 2:** `condiciones-de-otorgamiento` no se expone en este cambio (design, decisión 7); el Área 2 sigue con su adaptador simulado hasta la HU-33.
- **Área 1:** llama a `api/convenios/...` sin el prefijo del servicio. Esas rutas son de la HU-30 y quedarán bajo `/api/programas` (design, Open Questions).
- **Área 6:** recibe los eventos del Área 3 con el sobre acordado.
- **Fuera de alcance:** Ids tipados, gateway (fase 5), nuevas reglas de negocio y `condiciones-de-otorgamiento`.
