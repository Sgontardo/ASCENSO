## Why

El Área 4 (`Ascenso.Desembolsos`) ya completó su bitácora consolidada (`RegistroDeBitacora`), 2FA, `AREA7_AUTORIZACION_URL` y el contrato D14 en los PR #239 y #240. Restan tres piezas concretas según `docs/acuerdos/contratos-interareas-areas6-7.md` (§5.3, §5.4, §7.1, §7.2) y `src/Desembolsos/CONTRATOS-PENDIENTES.md`, imprescindibles antes de cerrar los 11 endpoints internos anónimos en el Change `15`:

- **Tarea 5.3 (§7.1 y §7.2):** exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con JWT M2M (`Integracion` + `azp` opcional) para servir en PDF el `ComprobanteDeDesembolso` de pagos confirmados, con cuenta destino únicamente enmascarada y sin datos sensibles (RD-25, CA-72.4).
- **Transición M2M hacia Administración y bus de eventos (§5.4):** adjuntar JWT `client_credentials` (`DESEMBOLSOS_IDENTIDAD_CLIENT_ID`/`DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET`, cliente `desembolsos-identidad`) en `ServicioOtpIdentidad`, `AlcanceDeProgramasHttp` y `AlcanceDeAlertasHttp`, y soporte M2M opcional (`DESEMBOLSOS_EVENTOS_CLIENT_ID`/`DESEMBOLSOS_EVENTOS_CLIENT_SECRET`) en `PublicadorDeIntegracionHttp`.
- **Activación de eventos contables hacia Programas en Compose:** activar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL` por defecto a `http://programas:8080/internos/eventos` y fijar `DESEMBOLSOS_IDENTIDAD_CLIENT_ID` en `docker-compose.yml`.

## What Changes

- **Comprobante de auditoría PDF:** agregar `PoliticaAuditoriaInterna`, `AuditoriaDocumentosController`, consulta `ObtenerComprobanteDeAuditoria`, puerto `IComprobanteDeAuditoriaQueries`, implementación `ComprobanteDeAuditoriaQueries` y `GeneradorComprobanteAuditoriaPdf` usando `QuestPDF` (ya referenciado en `Infrastructure`).
- **Clientes M2M salientes:** encadenar `ManejadorTokenDeServicio` (ya existente) en `OtpExtensions.AgregarServicioOtp`, `AlcanceDeProgramasHttp`, `RevisionesExtensions.AgregarTrabajosDeRevision` (`AlcanceDeAlertasHttp`) y `MensajeriaExtensions` (`PublicadorDeIntegracionHttp`), asegurando `AgregarProveedorDeTokenDeServicio` antes de cada registro.
- **Compose y entorno:** actualizar solo el bloque `desembolsos` en `docker-compose.yml` y añadir las 3 variables vacías nuevas en `.env.example` (sin duplicar `DESEMBOLSOS_IDENTIDAD_*`, que ya existen).

## Capabilities

### Modified Capabilities
- `desembolsos`: endpoint interno `GET /internos/auditoria/documentos/{documentoId}` para `ComprobanteDeDesembolso` en PDF (RD-25, CA-72.4), entrega contable hacia Programas en Compose y soporte M2M en `PublicadorDeIntegracionHttp`.
- `control-de-acceso`: envío de JWT M2M `client_credentials` (`DESEMBOLSOS_IDENTIDAD_*`) desde Desembolsos hacia `/api/identidad/otp/*` y `/internos/autorizacion/contexto/*` de Administración, sin reintentos en OTP y mapeando `401`/`403` a `Otp.ServicioNoDisponible`.

## Impact y no objetivos

- **Alcance permitido:** `src/Desembolsos/**`, `docker-compose.yml` (solo bloque `desembolsos`), `.env.example` (solo variables vacías sin duplicar) y `openspec/`.
- **Sin migraciones EF Core:** no cambia el esquema de base de datos ni se añaden paquetes NuGet externos.
- **Estándar de pruebas:** `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers), prohibido `Moq`, y nomenclatura obligatoria de 3 segmentos `Metodo_Escenario_ResultadoEsperado` en todos los tests nuevos.
- **No objetivos:** no modifica código C# de otros microservicios, no modifica `deploy/keycloak/realm-ascenso.json`, no añade secretos ni cierra todavía `/api/identidad/otp/*` o `/internos/*` en Administración (eso va en el Change `15` tras completar el Change `14`).
