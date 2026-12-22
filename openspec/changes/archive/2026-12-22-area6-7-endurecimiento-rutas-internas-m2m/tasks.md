## 1. Pruebas TDD (fase roja primero)

> Estándar obligatorio: `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers PostgreSQL en integración), **cero `Moq`**, y nombres de métodos nuevos en formato de 3 segmentos `Metodo_Escenario_ResultadoEsperado`.

- [x] 1.1 **Administración (`RutasInternasSeguridadApiTests` y `PublicadorDeIntegracionM2MTests`):** crear pruebas cubriendo `401` sin JWT / audiencia inválida, `403` con rol humano y `200` con rol `Integracion`/`ServicioInterno` (sin `amr=otp`) en los 7 endpoints endurecidos (`/internos/autorizacion/{contexto,decidir,accesos-denegados}`, `/internos/usuarios/{permisos,contacto}`, `GET /api/conflictos-de-interes`, `POST /internos/eventos`), más envío de Bearer e invalidación ante `401` en `PublicadorDeIntegracionHttp`.
- [x] 1.2 **Administración (`RealmKeycloakTests`):** ampliar las aserciones para los 7 clientes `*-eventos` (`postulaciones-eventos`, `evaluacion-eventos`, `programas-eventos`, `gestion-becas-eventos`, `comunicaciones-eventos`, `reporteria-eventos`, `administracion-eventos`), verificando scopes, audiencias, cuentas de servicio, rol `Integracion` y ausencia de la propiedad `secret`.
- [x] 1.3 **Comunicaciones (`EventosInternosSeguridadApiTests`):** crear pruebas cubriendo `401` sin JWT, `403` rol humano y `200` con `Integracion` (sin `amr=otp`) en `POST /internos/eventos`, más envío de Bearer e invalidación ante `401` en `PublicadorDeIntegracionHttp`.
- [x] 1.4 **Reportería (`EventosInternosSeguridadApiTests`):** crear pruebas cubriendo `401` sin JWT, `403` rol humano y `200` con `Integracion` (sin `amr=otp`) en `POST /internos/eventos`, más envío de Bearer e invalidación ante `401` en `PublicadorDeIntegracionHttp`.
- [x] 1.5 **Postulaciones:** agregar pruebas M2M para `NombreDeCuentaHttp` (`POSTULACIONES_ADMINISTRACION_*`) y `PublicadorDeIntegracionHttp` (`POSTULACIONES_EVENTOS_*`), verificando Bearer e invalidación ante `401`.
- [x] 1.6 **Evaluación:** agregar pruebas M2M para `ConflictosDelCoordinadorHttp` (`EVALUACION_ADMINISTRACION_*`) y `PublicadorDeIntegracionHttp` (`EVALUACION_EVENTOS_*`), verificando Bearer e invalidación ante `401`.
- [x] 1.7 **Programas:** agregar pruebas M2M para `ManejadorTokenDeEventos` / `PublicadorDeIntegracionHttp` (`PROGRAMAS_EVENTOS_*`), verificando Bearer, caché, invalidación ante `401` y paso sin cabecera cuando faltan credenciales en desarrollo local.
- [x] 1.8 **Gestión de Becas:** agregar pruebas M2M verificando que los 6 clientes hacia Administración envían Bearer (`GESTION_BECAS_IDENTIDAD_*`) y que `DespachadorDeOutbox` envía Bearer (`GESTION_BECAS_EVENTOS_*`) a Comunicaciones/Reportería preservando `gestion-becas-desembolsos` hacia Desembolsos.
- [x] 1.9 Confirmar fase roja ejecutando las pruebas nuevas antes de implementar el código de producción.

## 2. Endurecimiento de los 9 endpoints internos y pruebas existentes (Áreas 6 y 7)

- [x] 2.1 Reemplazar `[AllowAnonymous]` por `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` en `AutorizacionController`, `UsuariosInternosController`, la acción `Consultar` de `ConflictosDeInteresController` y `EventosInternosController` de Administración, Comunicaciones y Reportería.
- [x] 2.2 Añadir `ClienteDeServicio()` (rol `Integracion`, `conSegundoFactor: false`) en `ApiDePrueba.cs` de Administración, Comunicaciones y Reporteria, y actualizar las pruebas de integración existentes que invocaban anónimamente esas 9 rutas (listadas en `design.md` §5).

## 3. Cableado M2M saliente en Áreas 1, 2, 3, 5, 6 y 7

- [x] 3.1 **Postulaciones:** encadenar `AllowAutoRedirect = false` y `AutenticacionDeServicio` en `NombreDeCuentaHttp` (`"ADMINISTRACION"`, `opcional: true`) y en `PublicadorDeIntegracionHttp` (`"EVENTOS"`, `opcional: true`).
- [x] 3.2 **Evaluación:** añadir `PrefijoServicioEventos = "EVALUACION_EVENTOS"` en `AutenticacionDeServicio.cs`, encadenar `AutenticacionDeServicioHandler` en `ConflictosDelCoordinadorHttp` (`PrefijoServicioAdministracion`) y registrar cliente nombrado `nameof(PublicadorDeIntegracionHttp)` con `AutenticacionDeServicioHandler` (`PrefijoServicioEventos`) cuando haya credenciales.
- [x] 3.3 **Programas:** crear `Mensajeria/ManejadorTokenDeEventos.cs` (reutilizando `CredencialesDeServicio.ObtenerAsync` con caché e invalidación en `401`, opcional si faltan credenciales) y encadenarlo en `AddHttpClient(nameof(PublicadorDeIntegracionHttp))` con `AllowAutoRedirect = false`.
- [x] 3.4 **Gestión de Becas:** encadenar `ManejadorDeTokenDeServicio` (por defecto `GESTION_BECAS_IDENTIDAD`) en los 6 `HttpClient` hacia Administración y `ManejadorDeTokenDeServicio(..., "GESTION_BECAS_EVENTOS")` con `AllowAutoRedirect = false` en `DespachadorDeOutbox.NombreHttpClient`, preservando el token dedicado hacia Desembolsos.
- [x] 3.5 **Comunicaciones, Reportería y Administración:** registrar cliente HTTP nombrado `nameof(PublicadorDeIntegracionHttp)` con `Timeout = 15 s`, `AllowAutoRedirect = false` y `ManejadorTokenDeServicio` (`COMUNICACIONES_EVENTOS_*`, `REPORTERIA_EVENTOS_*` y `ADMINISTRACION_EVENTOS_*`) y pasarlo a `PublicadorDeIntegracionHttp`.

## 4. Keycloak, `aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`

- [x] 4.1 Añadir los 7 clientes `*-eventos` (sin propiedad `secret`) y sus cuentas `service-account-<clientId>` con rol `Integracion` en `deploy/keycloak/realm-ascenso.json`.
- [x] 4.2 Registrar los 7 clientes nuevos en `$script:VariablesDeSecreto` y `$clientesDeServicio` de `deploy/keycloak/aprovisionar-demo.ps1` preservando idempotencia y sin imprimir secretos.
- [x] 4.3 Cablear los `*_CLIENT_ID` por defecto faltantes en los 8 servicios de `docker-compose.yml` según `design.md` §4 y añadir vacías las 14 variables `*_EVENTOS_CLIENT_ID=` / `*_EVENTOS_CLIENT_SECRET=` en `.env.example`.

## 5. Verificación integral, trazabilidad, sincronización y archivado OpenSpec

- [x] 5.1 Verificar que el registro en bitácora (`AccesoDenegado`, `RegistroDeBitacora` recibido autenticado, conflictos y usuarios) permanece intacto.
- [x] 5.2 Ejecutar `dotnet test` completo en las 7 soluciones modificadas (`Postulaciones`, `Evaluacion`, `Programas`, `GestionDeBecas`, `Administracion`, `Comunicaciones`, `Reporteria`) con resultado 0 fallos.
- [x] 5.3 Validar sintaxis PowerShell de `deploy/keycloak/aprovisionar-demo.ps1`, ejecutar `docker compose config --quiet`, verificar que no queda ningún `[AllowAnonymous]` en rutas internas de Áreas 6 y 7, cero secretos añadidos, cero referencias nuevas a `Moq` y cero migraciones EF Core nuevas.
- [x] 5.4 Sincronizar los 2 delta specs en `openspec/specs/{control-de-acceso,identidad-y-acceso}/spec.md` conservando `## Purpose` y sin encabezados `## ADDED Requirements`.
- [x] 5.5 Ejecutar `openspec validate area6-7-endurecimiento-rutas-internas-m2m --strict`, marcar todos los checkboxes de `tasks.md` en `[x]`, mover el change a `openspec/changes/archive/2026-12-22-area6-7-endurecimiento-rutas-internas-m2m/` y ejecutar `openspec validate --specs` (sin ejecutar `git commit` ni `git push`).
