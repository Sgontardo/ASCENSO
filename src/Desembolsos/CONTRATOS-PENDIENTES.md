# Estado de Contratos e Integraciones — Área 4 (`Ascenso.Desembolsos`)

Este documento consolida el estado real de los contratos e integraciones del Área 4 (HU-40 a HU-50) con los demás microservicios y con la operación del entorno. Actualizado contra `develop` tras el cierre de integraciones interáreas.

## 1. Resumen de estado

| Área / Dependencia | Contrato | Estado en código | Verificación restante |
|---|---|---|---|
| **Área 7 · Administración y Keycloak** | Atributo `identificacion` y mapper en `ascenso-web`, clientes M2M (`desembolsos-programas`, `desembolsos-seguimiento`, `revisiones-*`, `gestion-becas-desembolsos`, `desembolsos-identidad`, `desembolsos-eventos`) con `defaultClientScopes: ["roles", "basic"]` y `client-secret`, usuarios demo y `alcance: "Todos"` | **Implementado** (`realm-ascenso.json`, `IdentificacionEnKeycloakTests.cs`, `aprovisionar-demo.ps1`) | Certificar en vivo los casos del Excel con Keycloak real (HU-40, HU-41, HU-43, HU-46, HU-50). |
| **Área 1 · Postulaciones** | `GET /internos/personas/{personaId}/nombre` con rol `ServicioInterno` y `ValidIssuers` (emisor interno + público) | **Implementado** (`src/Postulaciones/Ascenso.Postulaciones.Api/Seguridad/ConfiguracionDeSeguridad.cs`) | Comprobar resolución de nombre real en alerta de revisión vencida (HU-46) en Compose. |
| **Área 3 · Programas** | `GET /api/programas/presupuesto`, `GET /api/programas/{id}/presupuesto?periodo=` (`PoliticaPresupuestoDelPrograma`), `GET /api/programas/universidades/{id}` (`PoliticaConveniosParaIntegracion`) y recepción idempotente de eventos en `POST /internos/eventos` | **Implementado** (`PresupuestoDeProgramasController.cs`, `UniversidadesAliadasController.cs`) | Validar conciliación en vivo (pago, devolución, cancelación) y reserva en Programas para la beca cancelable de `E2E-02`. |
| **Área 5 · Gestión de Becas** | Eventos `BecaOtorgada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida` hacia `POST /internos/eventos` y consulta D14 `GET /api/desembolsos/programados` con rol `Integracion` | **Implementado** (`ContratoConclusionTests.cs`, `BecaEventosAdapter`) | Validar el flujo completo de revocación y cancelación de cuotas en vivo (`E2E-02` y `E2E-03`). |
| **Área 6A · Comunicaciones** | Catálogo de notificaciones para `DatosDePagoRegistrados`, `ReporteFinancieroListo` y `DesembolsoReprogramado` | **Implementado** (`CatalogoDeNotificaciones` en `src/Comunicaciones`) | Confirmar entrega de avisos en vivo en el centro de notificaciones / Mailpit. |
| **Área 6B · Reportería** | Enrutamiento en `docker-compose.yml` hacia `http://reporteria:8080/internos/eventos` para proyectar `DesembolsoPagado`, `DesembolsoDevuelto` y `OfertaAceptada` | **Implementado** (`docker-compose.yml`) | Confirmar indicadores proyectados en el consolidado tras ejecutar pagos en vivo. |
| **Operaciones / Infraestructura** | Migraciones EF Core, anillo de claves persistente de Data Protection y almacenamiento Firebase para reportes (HU-50) | **Implementado** (soporte de respaldo local en desarrollo y `compose.firebase.yml` para producción) | Validar con credencial Firebase real antes de despliegue productivo. |

---

## 2. Configuración operativa que mantiene el Área 4

- **Migraciones:** antes de iniciar una versión nueva en producción, ejecutar desde `src/Desembolsos`:
  ```powershell
  dotnet ef database update --project Ascenso.Desembolsos.Infrastructure
  ```
  deteniendo previamente los workers de la versión anterior.
- **Catálogo de bancos (`desembolsos.reglas_de_cuenta_por_banco`):** el banco de ejemplo solo se admite en `Development`. En pruebas puede complementarse con `DESEMBOLSOS_BANCOS_JSON` (p. ej. `{"Entidad de prueba":20}`). En producción, sin catálogo operativo, `/health` responde `503`.
- **Zona horaria y confirmación:** la fecha de pago se evalúa en `FUNDACION_ZONA_HORARIA` (por defecto `America/Caracas`). Los adaptadores simulados se rechazan automáticamente fuera de `Development`.
- **Integraciones M2M en Compose:** para HU-46 configurar las parejas `REVISIONES_*_CLIENT_ID` y `REVISIONES_*_CLIENT_SECRET`; para eventos contables hacia Programas configurar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL=http://programas:8080/internos/eventos` y su pareja M2M.
- **Firebase en producción (HU-50):** fuera de `Development` se exige bucket y credencial montada en solo lectura mediante `src/Desembolsos/compose.firebase.yml` (`DESEMBOLSOS_FIREBASE_ARCHIVO` y `FIREBASE_STORAGE_BUCKET`):
  ```powershell
  docker compose -f docker-compose.yml -f src/Desembolsos/compose.firebase.yml up -d desembolsos
  ```
  Conservar y respaldar el volumen de claves de Data Protection (`DESEMBOLSOS_CLAVES_RUTA`) para no perder capacidad de descifrado sobre cuentas existentes.
