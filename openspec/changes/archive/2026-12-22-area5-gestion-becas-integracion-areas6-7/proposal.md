## Why

El Área 5 (`Ascenso.GestionDeBecas`) ya cerró su bitácora consolidada (`RegistroDeBitacora`), el contrato D14, HU-55 a HU-61, 2FA y `AREA7_AUTORIZACION_URL` en los PR #239 y #240. Restan tres piezas del acuerdo `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.3.1, §2.6, §5.4, §8.1) imprescindibles antes de que el Change `15` cierre `/api/identidad/otp/*` y las rutas `/internos/*` de Administración:

- **Tarea 6.3 (§8.1, CA-78.6):** exponer `GET /internos/periodos/{codigo}/en-uso` protegido con JWT M2M (`Integracion`/`ServicioInterno`) para informar si el periodo está ligado a becas, renovaciones, seguimientos académicos, reportes o ventanas de renovación.
- **Transición M2M (§5.4, Change 14):** adjuntar JWT `client_credentials` (`GESTION_BECAS_IDENTIDAD_CLIENT_ID`/`GESTION_BECAS_IDENTIDAD_CLIENT_SECRET`, cliente `gestion-becas-identidad`) en `ServicioOtpIdentidad`.
- **Entrega a Reportería (§2.3.1 y §2.6):** enrutar `ReporteAcademicoTardio` también a Reportería y añadir `escalaMaxima: 20` explícito a la proyección universitaria certificada.

## What Changes

- **Uso de periodo:** agregar `PeriodosEnUsoController`, consulta `ConsultarUsoDePeriodo`, puerto `IConsultaUsoDePeriodo` e implementación `ConsultaUsoDePeriodo` (`AsNoTracking()`).
- **M2M saliente:** agregar `ManejadorDeTokenDeServicio` (que reutiliza `CredencialesDeServicio`) y encadenarlo al cliente `ServicioOtpIdentidad` con `GESTION_BECAS_IDENTIDAD_*`, sin reintentos y mapeando `401`/`403` a `Otp.ServicioNoDisponible`.
- **Despachador:** corregir la selección de `ReporteAcademicoTardio` para que incluya a Reportería, e inyectar `escalaMaxima = 20` en `ProyeccionAcademicaCertificada`.
- **Compose:** añadir `GESTION_BECAS_IDENTIDAD_CLIENT_ID` por defecto en el bloque `gestion-de-becas`.

## Capabilities

### Modified Capabilities
- `seguimiento`: `GET /internos/periodos/{codigo}/en-uso` (CA-78.6), entrega de `ReporteAcademicoTardio` a Reportería y `escalaMaxima` explícita en la proyección certificada.
- `control-de-acceso`: envío de JWT M2M `client_credentials` (`GESTION_BECAS_IDENTIDAD_*`) desde Gestión de Becas hacia `/api/identidad/otp/*`, sin reintentos y mapeando `401`/`403` a `Otp.ServicioNoDisponible`.

## Impact y no objetivos

- **Alcance permitido:** `src/GestionDeBecas/**`, `docker-compose.yml` (solo bloque `gestion-de-becas`) y `openspec/`.
- **Sin migraciones EF Core:** no cambia el esquema de base de datos ni se añaden paquetes NuGet externos.
- **Estándar de pruebas:** `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers), prohibido `Moq`, y nomenclatura obligatoria de 3 segmentos `Metodo_Escenario_ResultadoEsperado` en todos los tests nuevos.
- **No objetivos:** no modifica código C# de otros microservicios, no modifica `deploy/keycloak/realm-ascenso.json`, no añade secretos, no toca `AREA7_CONFLICTOS_URL` (no hay duplicado en el bloque `gestion-de-becas` de Compose) ni cierra todavía `/api/identidad/otp/*` o `/internos/*` en Administración (eso va en el Change `15` tras completar el Change `14`).
