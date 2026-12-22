# Diseño técnico — `area5-gestion-becas-integracion-areas6-7`

Referencias obligatorias:

- Acuerdo congelado: `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.3.1, §2.6, §5.4, §8.1).
- Contratos del Área 5: `src/GestionDeBecas/CONTRATOS-PENDIENTES.md`.

## Decisión 1 — `GET /internos/periodos/{codigo}/en-uso` (Tarea 6.3, CA-78.6, §8.1)

- **Consulta de solo lectura (CQRS):** `UsoDePeriodoDto(codigo, enUso, motivo)`, `IConsultaUsoDePeriodo`, `ConsultarUsoDePeriodoQuery : IConsulta<UsoDePeriodoDto>` y su handler en `Ascenso.GestionDeBecas.Application/Periodos/`.
- **Validación:** `PeriodoAcademico.Crear(codigo)` (acepta `AAAA-N` y `AAAA-I`); si falla → `400` (error de validación, código `Periodo.CodigoInvalido` o `Validacion.Datos`).
- **Criterio (§8.1 Área 5):** `enUso = true` si existe al menos una fila en `becas` (`PeriodoActual`), `renovaciones` (`Periodo`), `seguimientos_academicos` (`Periodo`) o `ventanas_de_renovacion` (`Periodo`) cuyo código normalizado `AAAA-N` coincida, en cualquier estado (incluidas becas Concluida/Revocada, para no romper trazabilidad). Comparación por el código de texto normalizado — el mismo enfoque de `Ascenso.Postulaciones` — sin resolver contra Calendario. `AsNoTracking()`, acotado y sin `ToList` innecesario.
- **Motivo:** el primer tipo ligado encontrado (p. ej. "El periodo tiene becas ligadas", "... renovaciones ligadas", "... seguimientos académicos ligados", "... ventanas de renovación ligadas").
- **Errores:** un fallo de lectura responde `503`. Añadir el código `Periodo.NoDisponible` → `503` en `ResultadoHttp.Clasificar` (`Ascenso.GestionDeBecas.Api/Comun/ResultadoHttp.cs`).
- **Controlador (`Api/Controllers/PeriodosEnUsoController.cs`):**
  - `[ApiController]`, `[Route("internos/periodos")]`, `[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
  - `GET {codigo}/en-uso` → `ISender.Send(new ConsultarUsoDePeriodoQuery(codigo))`; éxito → `Ok(dto)`, fallo → `ResultadoHttp.De(dto)`.
  - La política `Integracion` ya acepta roles `Integracion` y `ServicioInterno` (`PoliticasDeAutorizacion.RolesDeIntegracion`), como exige §8.1 para Área 5.

## Decisión 2 — Autenticación M2M del OTP hacia Administración (§5.4, Change 14)

- `ServicioOtpIdentidad` ya está registrado en `DependencyInjection` como `AddHttpClient<IServicioOtp, ServicioOtpIdentidad>(...)`. Debe adjuntar `Authorization: Bearer` obtenido con `GESTION_BECAS_IDENTIDAD_CLIENT_ID`/`GESTION_BECAS_IDENTIDAD_CLIENT_SECRET`.
- Gestión de Becas **no** tiene el `ManejadorTokenDeServicio`/`ProveedorDeTokenDeServicio` de Desembolsos; reutiliza `CredencialesDeServicio` (`Infrastructure/Mensajeria/CredencialesDeServicio.cs`, internal, ya cachea por `(keycloak|realm|clientId)` e invalida en `401`).
- **Nuevo `ManejadorDeTokenDeServicio : DelegatingHandler`** en `Infrastructure/Seguridad/`:
  - Recibe `IHttpClientFactory`, `IConfiguration` y el prefijo `"GESTION_BECAS_IDENTIDAD"`.
  - En `SendAsync`: si la solicitud no trae `Authorization` y ambas variables están configuradas, obtiene el token con `CredencialesDeServicio.ObtenerAsync(tokenClient, config, prefijo, ct)` usando un cliente nombrado dedicado (timeout corto y `AllowAutoRedirect = false`) y lo adjunta como `Bearer`; si faltan credenciales, deja pasar la solicitud **sin cabecera** (compatibilidad con los tests y entornos previos al Change `15`).
  - Ante `401` invalida la caché (`CredencialesDeServicio.Invalidar`).
- **Sin reintentos** en `emitir` ni `validar`. `ServicioOtpIdentidad` ya devuelve `Otp.ServicioNoDisponible` (nunca `Otp.Incorrecto`) ante `401`/`403` o fallo de transporte.
- Registrar el cliente de token en `DependencyInjection.cs` y encadenar `.AddHttpMessageHandler(...)` al registro de `IServicioOtp`.

## Decisión 3 — `ReporteAcademicoTardio` también a Reportería (§2.3.1)

- En `Infrastructure/Mensajeria/OutboxYDespachador.cs`, la cláusula SQL de selección `CASE tipo ... WHEN 'ReporteAcademicoTardio' THEN {comunicaciones is not null}` pasa a `{comunicaciones is not null || reporteria is not null}`.
- El bloque de entrega ya envía el tardío a Reportería con el contenido completo (`promedio` + `escalaMaxima`) y a Comunicaciones sin `promedio`; solo se corrige la **selección** para que no dependa de Comunicaciones.

## Decisión 4 — `escalaMaxima: 20` en la proyección certificada (§2.6.3)

- `ReporteAcademicoRecibido` y `ReporteAcademicoTardio` ya serializan `escalaMaxima` (vía `HechoAcademico`). El vacío está en `ProyeccionAcademicaCertificada`, cuyo contenido es `HechoUniversitario` (sin escala) y que el despachador re-etiqueta `ReporteAcademicoRecibido` hacia Reportería.
- En `Infrastructure/Persistencia/UnidadDeTrabajo.cs`, al crear el mensaje `ProyeccionAcademicaCertificada`, añadir `escalaMaxima = 20` al contenido (el certificado ya llega normalizado a 0–20, §2.6.3). Así el outbox queda autodescrito y Reportería — que desde el Change `09` valida `escalaMaxima > 0` — proyecta el promedio.

## Decisión 5 — Docker Compose

- **`docker-compose.yml` (solo bloque `gestion-de-becas`):** añadir `GESTION_BECAS_IDENTIDAD_CLIENT_ID: ${GESTION_BECAS_IDENTIDAD_CLIENT_ID:-gestion-becas-identidad}`.
- **`.env.example`:** sin cambios; `GESTION_BECAS_IDENTIDAD_CLIENT_ID=` y `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET=` ya existen (líneas 381–382). No se toca `AREA7_CONFLICTOS_URL` (no hay duplicado en el bloque `gestion-de-becas`).

## Decisión 6 — Estándar de pruebas

- Framework: `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers). Prohibido `Moq`.
- **Nomenclatura obligatoria:** todo método `[Fact]` o `[Theory]` nuevo MUST seguir el patrón de 3 segmentos `Metodo_Escenario_ResultadoEsperado`.
