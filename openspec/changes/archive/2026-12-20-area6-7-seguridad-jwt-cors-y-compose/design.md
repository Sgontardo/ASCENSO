# Design — Seguridad JWT (`ValidIssuers`), CORS SignalR y enrutamiento en Compose

## Context

- `Ascenso.Administracion` ya implementa la aceptación de emisor interno + público en `src/Administracion/Ascenso.Administracion.Api/Seguridad/ConfiguracionDeSeguridad.cs` (con su prueba `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Seguridad/EmisorDelTokenTests.cs`).
- `Ascenso.Reporteria` ya define la política CORS compatible con SignalR en `src/Reporteria/Ascenso.Reporteria.Api/Program.cs` (líneas 24–33), incluyendo `X-Requested-With`, `X-SignalR-User-Agent` y `.AllowCredentials()`.
- `Ascenso.Comunicaciones` carece de ambos (emisor público y CORS con credenciales para SignalR) y `Ascenso.Reporteria` carece de `ValidIssuers`.
- `docs/acuerdos/contratos-interareas-areas6-7.md` §10.3 documenta el mapa objetivo de `EVENTOS_DESTINOS` en `docker-compose.yml`.

## Goals / Non-Goals

**Goals:**
- Habilitar `ValidIssuers` (emisor interno + público exactos) en `Ascenso.Comunicaciones` y `Ascenso.Reporteria`.
- Habilitar CORS con credenciales y encabezados SignalR en `Ascenso.Comunicaciones`.
- Cablear `COMUNICACIONES_KEYCLOAK_ISSUER`, `REPORTERIA_KEYCLOAK_ISSUER`, `AREA7_AUTORIZACION_URL` (en `comunicaciones`) y `EVENTOS_DESTINOS` de `comunicaciones`, `reporteria`, `administracion` y `programas` en `docker-compose.yml`.
- Documentar las variables nuevas sin valores en `.env.example`.

**Non-Goals:**
- No modificar código de `Postulaciones`, `Evaluacion`, `Programas`, `Desembolsos` ni `GestionDeBecas`.
- No agregar `evaluacion` al `EVENTOS_DESTINOS` de `administracion` todavía (corresponde al Change `11` junto con el consumidor de `UsuarioDesactivado`).
- No emitir `RegistroDeBitacora` en `UnidadDeTrabajo` (corresponde a los Changes `04` y `05`).
- No crear ni ajustar clientes M2M en `deploy/keycloak/realm-ascenso.json` (corresponde al Change `03`).

## Decisions

### 1. Patrón exacto de `ValidIssuers`
Copiar la lógica de `src/Administracion/Ascenso.Administracion.Api/Seguridad/ConfiguracionDeSeguridad.cs`:
- En `src/Comunicaciones/Ascenso.Comunicaciones.Api/Seguridad/ConfiguracionDeSeguridad.cs`: leer `COMUNICACIONES_KEYCLOAK_ISSUER ?? KEYCLOAK_ISSUER`.
- En `src/Reporteria/Ascenso.Reporteria.Api/Seguridad/ConfiguracionDeSeguridad.cs`: leer `REPORTERIA_KEYCLOAK_ISSUER ?? KEYCLOAK_ISSUER`.

```csharp
var emisorInterno = $"{url}/realms/{realm}";
var emisorPublico = (configuracion["COMUNICACIONES_KEYCLOAK_ISSUER"] ?? configuracion["KEYCLOAK_ISSUER"])
    ?.TrimEnd('/');
```

Si `emisorPublico` no está vacío, fijar `opciones.TokenValidationParameters.ValidIssuers = new[] { emisorInterno, emisorPublico }.Distinct(StringComparer.Ordinal).ToArray()`. Mantener intactos `Authority`, `Audience`, `RequireHttpsMetadata`, `MapInboundClaims = false`, `OnTokenValidated` y `OnMessageReceived` (token `?access_token=` para `/hubs`).

### 2. Política CORS SignalR en `Ascenso.Comunicaciones`
En `src/Comunicaciones/Ascenso.Comunicaciones.Api/Program.cs`, alinear `PoliticaCorsDelPortal` con `Ascenso.Reporteria`:

```csharp
opciones.AddPolicy(PoliticaCorsDelPortal, politica => politica
    .WithOrigins(origenesPermitidos)
    .AllowAnyMethod()
    .WithHeaders("Authorization", "Content-Type", "X-Correlation-Id", "X-Requested-With", "X-SignalR-User-Agent")
    .AllowCredentials()
    .WithExposedHeaders("X-Correlation-Id"));
```

Nunca combinar `AllowAnyOrigin()` con `AllowCredentials()`.

### 3. Cableado en `docker-compose.yml` (§10.3 del contrato)
- `programas`: actualizar `EVENTOS_DESTINOS` a:
  `"http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`
- `comunicaciones`: agregar:
  - `COMUNICACIONES_KEYCLOAK_ISSUER: ${COMUNICACIONES_KEYCLOAK_ISSUER:-http://localhost:${KEYCLOAK_PORT:-8080}/realms/${KEYCLOAK_REALM:-ascenso}}`
  - `AREA7_AUTORIZACION_URL: http://administracion:8080`
  - `EVENTOS_DESTINOS: "http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`
- `reporteria`: agregar:
  - `REPORTERIA_KEYCLOAK_ISSUER: ${REPORTERIA_KEYCLOAK_ISSUER:-http://localhost:${KEYCLOAK_PORT:-8080}/realms/${KEYCLOAK_REALM:-ascenso}}`
  - `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`
- `administracion`: agregar:
  - `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`

### 4. Variables en `.env.example`
Agregar sin valores y con comentario breve junto a `ADMINISTRACION_KEYCLOAK_ISSUER=`:
- `COMUNICACIONES_KEYCLOAK_ISSUER=`
- `REPORTERIA_KEYCLOAK_ISSUER=`

### 5. Autorización, arquitectura y pruebas
- Sin cambios en Domain ni Application; se preservan la arquitectura hexagonal, `SesionConDosPasosMiddleware`, `PoliticaDireccion`, `PoliticaPersonal`, `PoliticaServicioInterno` y los contratos de endpoints existentes.
- Pruebas nuevas con **`xUnit + FluentAssertions`** (sin introducir `Moq`).

## Risks / Trade-offs

- [Orden de arranque entre servicios en Compose] → Los publicadores usan outbox persistente con Hangfire y reintentos; si un receptor aún está arrancando, el mensaje se reintenta sin perderse.
- [Validación estricta de emisor] → Solo se aceptan el emisor interno exacto y el público exacto configurado; nunca comodines ni desactivación de `ValidateIssuer`.
