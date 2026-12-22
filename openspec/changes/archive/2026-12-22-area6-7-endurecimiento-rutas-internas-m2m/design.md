## Diseño técnico (`area6-7-endurecimiento-rutas-internas-m2m`)

Diseño hexagonal (DDD + CQRS + AOP), sin nuevas migraciones EF Core y reutilizando los mecanismos M2M ya existentes en cada microservicio (`client_credentials`, caché corta en memoria, invalidación ante `401`, `AllowAutoRedirect = false`).

---

### 1. Endurecimiento de los 9 endpoints `[AllowAnonymous]` restantes (Áreas 6 y 7)

Reemplazar `[AllowAnonymous]` por `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` (JWT válido, audiencia propia del servicio y rol de realm `Integracion` o `ServicioInterno`; `SesionConDosPasosMiddleware` ya permite tokens de servicio sin `amr=otp`):

| Servicio | Archivo | Alcance | Rutas protegidas |
|---|---|---|---|
| Administración | `Controllers/AutorizacionController.cs` | Nivel clase | `GET /internos/autorizacion/contexto/{usuarioId:guid}`, `POST /internos/autorizacion/decidir`, `POST /internos/autorizacion/accesos-denegados` |
| Administración | `Controllers/UsuariosController.cs` (`UsuariosInternosController`) | Nivel clase | `GET /internos/usuarios/{id:guid}/permisos`, `GET /internos/usuarios/{id:guid}/contacto` |
| Administración | `Controllers/ConflictosDeInteresController.cs` | Solo acción `Consultar` | `GET /api/conflictos-de-interes?declaranteId=&postulanteId=` *(las demás acciones ya usan `PoliticaPersonal`)* |
| Administración | `Controllers/EventosInternosController.cs` | Nivel clase | `POST /internos/eventos` |
| Comunicaciones | `Controllers/EventosInternosController.cs` | Nivel clase | `POST /internos/eventos` |
| Reportería | `Controllers/EventosInternosController.cs` | Nivel clase | `POST /internos/eventos` |

Respuestas uniformes:
- Sin token, firma inválida o audiencia incorrecta → `401 Unauthorized`.
- Token autenticado sin rol `Integracion` ni `ServicioInterno` (ej. `Coordinador`, `Postulante`, `Becario`) → `403 Forbidden`.
- Token de servicio con rol `Integracion` o `ServicioInterno` y audiencia correcta (sin `amr=otp`) → ejecuta normalmente conservando los contratos y el registro en bitácora.

Rutas que conservan `[AllowAnonymous]`: `/salud`, `/api/calendario/*`, `CuentasController` y el enlace público firmado de `ReportesDeImpactoController`.

---

### 2. Cableado M2M saliente hacia Administración (Áreas 1, 2 y 5)

*(Comunicaciones, Reportería, Programas y Desembolsos ya adjuntan JWT M2M en todas sus llamadas a Administración).*

- **Postulaciones (`src/Postulaciones/Ascenso.Postulaciones.Infrastructure/DependencyInjection.cs`):**
  - En `AddHttpClient<INombreDeCuentaPort, NombreDeCuentaHttp>` (línea 51): encadenar `.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })` y `.AddHttpMessageHandler(sp => new AutenticacionDeServicio(sp.GetRequiredService<IHttpClientFactory>(), configuration, "ADMINISTRACION", opcional: true))`. Reutiliza `POSTULACIONES_ADMINISTRACION_CLIENT_ID` / `_SECRET` (`postulaciones-administracion`, ya presente en el realm).
- **Evaluación (`src/Evaluacion/Ascenso.Evaluacion.Infrastructure/DependencyInjection.cs`):**
  - En `AgregarConflictosDelCoordinador` (línea 285): capturar el `IHttpClientBuilder` de `AddHttpClient<IConflictosDelCoordinador, ConflictosDelCoordinadorHttp>`, agregar `.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })` y, cuando `AutenticacionDeServicio.TieneCredenciales(configuracion, AutenticacionDeServicio.PrefijoServicioAdministracion)`, encadenar `AutenticacionDeServicioHandler(..., AutenticacionDeServicio.PrefijoServicioAdministracion, "Administracion")` (cliente `evaluacion-administracion`, ya presente en el realm).
- **Gestión de Becas (`src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/DependencyInjection.cs`):**
  - En los 6 `HttpClient` que consultan `AREA7_AUTORIZACION_URL` / `AREA7_CONFLICTOS_URL` (`AccesoARenovacionesHttp`, `AccesoAPausasHttp`, `ConflictosDeInteresHttp`, `AutorizacionDeSuspensionHttp`, `AutorizacionDeRevocacionHttp` y `ContextoDePersonalHttp`), encadenar `.AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>()))`. Reutiliza `GESTION_BECAS_IDENTIDAD_CLIENT_ID` / `_SECRET` (`gestion-becas-identidad`, ya presente en el realm con rol `Integracion` y audiencia `administracion-api`).

---

### 3. Cableado M2M saliente en los publicadores de outbox (Áreas 1, 2, 3, 5, 6 y 7)

*(Desembolsos ya cableó `DESEMBOLSOS_EVENTOS_*` en `MensajeriaExtensions.cs` en el change `13`; no requiere cambios C#).*

- **Postulaciones (`src/Postulaciones`):** en `AgregarMensajeria` (`DependencyInjection.cs` línea 223), encadenar `.AddHttpMessageHandler(sp => new AutenticacionDeServicio(sp.GetRequiredService<IHttpClientFactory>(), configuration, "EVENTOS", opcional: true))` al cliente `nameof(PublicadorDeIntegracionHttp)` (`POSTULACIONES_EVENTOS_CLIENT_ID` / `_SECRET`).
- **Evaluación (`src/Evaluacion`):**
  - Añadir `internal const string PrefijoServicioEventos = "EVALUACION_EVENTOS";` en `Identidad/AutenticacionDeServicio.cs`.
  - En `AgregarMensajeria` (`DependencyInjection.cs`), registrar `services.AddHttpClient(nameof(PublicadorDeIntegracionHttp), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })` y, si `AutenticacionDeServicio.TieneCredenciales(configuracion, AutenticacionDeServicio.PrefijoServicioEventos)`, adjuntar `AutenticacionDeServicioHandler(..., PrefijoServicioEventos, "Eventos")`; pasarlo a `PublicadorDeIntegracionHttp`.
- **Programas (`src/Programas`):**
  - Crear `Mensajeria/ManejadorTokenDeEventos.cs` (`DelegatingHandler`) que reutilice `CredencialesDeServicio.ObtenerAsync` con caché en memoria por instancia/prefijo e invalidación ante `401`. Si faltan `PROGRAMAS_EVENTOS_CLIENT_ID` o `PROGRAMAS_EVENTOS_CLIENT_SECRET`, deja pasar sin cabecera (compatibilidad con pruebas locales sin Keycloak).
  - En `AgregarDespachoDeEventos` (`DependencyInjection.cs` línea 219), configurar `AllowAutoRedirect = false` y encadenar `ManejadorTokenDeEventos` sobre `AddHttpClient(nameof(PublicadorDeIntegracionHttp))`.
- **Gestión de Becas (`src/GestionDeBecas`):**
  - En `DependencyInjection.cs` línea 140 (`AddHttpClient(DespachadorDeOutbox.NombreHttpClient)`), encadenar `.AddHttpMessageHandler(sp => new Seguridad.ManejadorDeTokenDeServicio(sp.GetRequiredService<IHttpClientFactory>(), sp.GetRequiredService<IConfiguration>(), "GESTION_BECAS_EVENTOS"))` y `.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })`.
  - **Invariante sin colisión:** como `ManejadorDeTokenDeServicio` solo asigna `request.Headers.Authorization` cuando es `null`, las entregas hacia `GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL` (que ya fijan su propia cabecera en `OutboxYDespachador.cs` línea 484) preservan intacto su token `gestion-becas-desembolsos`.
- **Comunicaciones (`src/Comunicaciones`):** en `AgregarMensajeria` (`DependencyInjection.cs`), registrar cliente nombrado `nameof(PublicadorDeIntegracionHttp)` con `Timeout = 15 s`, `AllowAutoRedirect = false` y `ManejadorTokenDeServicio` (`COMUNICACIONES_EVENTOS_CLIENT_ID` / `_SECRET`), y pasarlo a `PublicadorDeIntegracionHttp`.
- **Reportería (`src/Reporteria`):** en `AgregarMensajeria` (`DependencyInjection.cs`), registrar cliente nombrado `nameof(PublicadorDeIntegracionHttp)` con `Timeout = 15 s`, `AllowAutoRedirect = false` y `ManejadorTokenDeServicio` (`REPORTERIA_EVENTOS_CLIENT_ID` / `_SECRET`), y pasarlo a `PublicadorDeIntegracionHttp`.
- **Administración (`src/Administracion`):** en `AgregarMensajeria` (`DependencyInjection.cs`), registrar cliente nombrado `nameof(PublicadorDeIntegracionHttp)` con `Timeout = 15 s`, `AllowAutoRedirect = false` y `ManejadorTokenDeServicio` (`ADMINISTRACION_EVENTOS_CLIENT_ID` / `_SECRET`), y pasarlo a `PublicadorDeIntegracionHttp`.

---

### 4. Keycloak, `aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`

- **`deploy/keycloak/realm-ascenso.json`:** agregar los **7 clientes `*-eventos`** con `publicClient: false`, `protocol: "openid-connect"`, `clientAuthenticatorType: "client-secret"`, `standardFlowEnabled: false`, `implicitFlowEnabled: false`, `directAccessGrantsEnabled: false`, `serviceAccountsEnabled: true`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`, mappers `oidc-audience-mapper` por audiencia y cuenta `service-account-<clientId>` con rol `Integracion` (**sin propiedad `secret`**):
  1. `postulaciones-eventos` → aud `comunicaciones-api`, `reporteria-api`, `administracion-api`
  2. `evaluacion-eventos` → aud `comunicaciones-api`, `reporteria-api`
  3. `programas-eventos` → aud `comunicaciones-api`, `reporteria-api`
  4. `gestion-becas-eventos` → aud `comunicaciones-api`, `reporteria-api`
  5. `comunicaciones-eventos` → aud `reporteria-api`
  6. `reporteria-eventos` → aud `comunicaciones-api`
  7. `administracion-eventos` → aud `comunicaciones-api`, `reporteria-api`, `evaluacion-api`
- **`deploy/keycloak/aprovisionar-demo.ps1`:** agregar los 7 clientes nuevos a `$script:VariablesDeSecreto` y `$clientesDeServicio` (idempotente, sin imprimir secretos).
- **`docker-compose.yml`:** cablear los `*_CLIENT_ID` por defecto faltantes:
  - `postulacion`: `POSTULACIONES_ADMINISTRACION_CLIENT_ID: ${POSTULACIONES_ADMINISTRACION_CLIENT_ID:-postulaciones-administracion}`, `POSTULACIONES_EVENTOS_CLIENT_ID: ${POSTULACIONES_EVENTOS_CLIENT_ID:-postulaciones-eventos}`.
  - `evaluacion`: `EVALUACION_ADMINISTRACION_CLIENT_ID: ${EVALUACION_ADMINISTRACION_CLIENT_ID:-evaluacion-administracion}`, `EVALUACION_EVENTOS_CLIENT_ID: ${EVALUACION_EVENTOS_CLIENT_ID:-evaluacion-eventos}`.
  - `programas`: `PROGRAMAS_ADMINISTRACION_CLIENT_ID: ${PROGRAMAS_ADMINISTRACION_CLIENT_ID:-programas-administracion}`, `PROGRAMAS_EVENTOS_CLIENT_ID: ${PROGRAMAS_EVENTOS_CLIENT_ID:-programas-eventos}`.
  - `desembolsos`: `DESEMBOLSOS_EVENTOS_CLIENT_ID: ${DESEMBOLSOS_EVENTOS_CLIENT_ID:-desembolsos-eventos}`.
  - `gestion-de-becas`: `GESTION_BECAS_EVENTOS_CLIENT_ID: ${GESTION_BECAS_EVENTOS_CLIENT_ID:-gestion-becas-eventos}`.
  - `comunicaciones`: `COMUNICACIONES_EVENTOS_CLIENT_ID: ${COMUNICACIONES_EVENTOS_CLIENT_ID:-comunicaciones-eventos}`.
  - `reporteria`: `REPORTERIA_EVENTOS_CLIENT_ID: ${REPORTERIA_EVENTOS_CLIENT_ID:-reporteria-eventos}`.
  - `administracion`: `ADMINISTRACION_EVENTOS_CLIENT_ID: ${ADMINISTRACION_EVENTOS_CLIENT_ID:-administracion-eventos}`.
- **`.env.example`:** añadir vacías únicamente las 14 variables `*_EVENTOS_CLIENT_ID=` y `*_EVENTOS_CLIENT_SECRET=` de los 7 servicios (nunca escribir valores secretos).

---

### 5. Actualización de pruebas existentes en Áreas 6 y 7

Agregar un método auxiliar `ClienteDeServicio()` en `ApiDePrueba.cs` de `Administracion`, `Comunicaciones` y `Reporteria` que emita un JWT con rol `Integracion` y `conSegundoFactor: false`, y actualizar las pruebas existentes que llamaban anónimamente a los 9 endpoints endurecidos:
- `src/Administracion/tests` (`AutorizacionApiTests`, `BaseDelServicioTests`, `ConflictosApiTests`, `CuentasApiTests`, `CuentasConKeycloakTests`, `IdentificacionEnKeycloakTests`, `TiposDeUsuarioApiTests`, `UsuariosApiTests`).
- `src/Comunicaciones/tests` (`BaseDelServicioTests`, `AdjuntosEnFirebaseTests`, `ConsultasTests`, `NotificacionesDeHitosTests`, `SmsPorProgramaTests`, `ComiteTests`, `DesactivacionDeEvaluadorTests`, `FeriadosTests`, `PlazosArea5YRevocacionTests`, `RecordatoriosTests`, `AutorizacionDinamicaTests`).
- `src/Reporteria/tests` (`ExportacionParaAuditoriaTests`, `BaseDelServicioTests`, `BitacoraDeAuditoriaTests`, `ConsultaDeBitacoraTests`, `LineaDeTiempoInternaApiTests`, `ConsentimientoDePresentacionTests`, `ReporteDeImpactoTests`, `PanelDeIndicadoresTests`, `ConsolidadoInstitucionalTests`).
