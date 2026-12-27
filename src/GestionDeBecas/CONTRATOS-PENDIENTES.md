# Estado de Contratos e Integraciones — Área 5 (`Ascenso.GestionDeBecas`)

Este documento consolida el estado real de los contratos e integraciones del Área 5 (HU-45 a HU-48 y HU-51 a HU-61) con los demás microservicios y con la operación del entorno. Actualizado contra `develop` tras el cierre de integraciones interáreas.

## 1. Resumen de estado

| Área / Dependencia | Contrato | Estado en código | Verificación restante |
|---|---|---|---|
| **Área 3 · Programas** | `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` con JWT M2M (`GESTION_BECAS_CONFIGURACION_ACADEMICA_*`) | **Implementado** (`src/Programas/Ascenso.Programas.Api/Controllers/IntegracionAreasController.cs`) | Validar en vivo entrega de reporte (HU-51), permanencia (HU-54), conclusión (HU-58) y pausas (HU-59) contra Programas en Compose. |
| **Área 4 · Desembolsos** | Eventos de ciclo de vida hacia `POST /internos/eventos` y consulta D14 `GET /api/desembolsos/programados?becaId=&periodo=` con JWT M2M | **Implementado y verificado** (integración cerrada de extremo a extremo) | Certificar `E2E-02` (revocación y cancelación de cuotas) y `E2E-03` (reactivación) en vivo. |
| **Área 6A · Comunicaciones** | Los 11 eventos del Área 5 en `CatalogoDeNotificaciones` (`ConsecuenciaDescartada`, `RenovacionRechazada`, `RenovacionNoSolicitada`, `SolicitudTardiaAutorizada`, `AvisoDeConclusion`, `BecaConcluida`, `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada`, `PausaRechazada`, `PausaNoAplicada`) | **Implementado** (`CatalogoDeNotificaciones` en `src/Comunicaciones`) | Confirmar entrega de notificaciones en vivo durante la certificación del Excel. |
| **Área 6B · Reportería** | Contrato D8 `GET /internos/becas/{becaId}/linea-de-tiempo` con JWT M2M (`GESTION_BECAS_D8_*`) | **Implementado** (`src/Reporteria/Ascenso.Reporteria.Api/Controllers/LineaDeTiempoInternaController.cs` y `GESTION_BECAS_D8_URL` en `docker-compose.yml`) | Verificar línea de tiempo consolidada (`vistaParcial = false`) en HU-61 en vivo. |
| **Área 7 · Administración y Keycloak** | Clientes M2M en `deploy/keycloak/realm-ascenso.json` (`gestion-becas-desembolsos`, `gestion-becas-programas`, `gestion-becas-configuracion-academica`, `gestion-becas-presupuesto`, `gestion-becas-d8`, `gestion-becas-identidad`, `gestion-becas-administracion`, `gestion-becas-eventos`) con `defaultClientScopes: ["roles", "basic"]` y `client-secret` | **Implementado** (`realm-ascenso.json` y `aprovisionar-demo.ps1`) | Validar flujos con OTP real (HU-48, HU-55) y consulta de línea de tiempo con `AdministradorFinanciero` en vivo. |
| **Universidad Aliada (Mock)** | Adaptadores Pull y Push para Universidad A y Universidad B (HU-52 / HU-53) y colección Postman | **Implementado** (pruebas automatizadas en verde; sin validar contra Mock publicado) | Probar Pull y Push en vivo con el Mock de Postman activo. |
| **Operaciones / Infraestructura** | Migraciones EF Core sobre `ascenso_seguimiento` y credencial Firebase vía `compose.firebase.yml` | **Implementado** (respaldo local en desarrollo; `compose.firebase.yml` para producción) | Validar con credencial Firebase real antes de despliegue productivo. |

---

## 2. Notas de arquitectura y puntos vigentes

- **Autorización y alcance por programa:** `GestionDeBecas` resuelve el alcance y los conflictos de interés mediante políticas explícitas y validaciones en handlers/controladores (consumiendo `AREA7_AUTORIZACION_URL` y `AREA7_CONFLICTOS_URL`), con degradación segura y rechazo de adaptadores simulados fuera de `Development`.
- **Línea de tiempo (HU-61):** cuando `GESTION_BECAS_D8_URL` responde correctamente, la consulta devuelve `vistaParcial: false` con hitos internos y externos deduplicados; ante indisponibilidad temporal de Reportería degrada de forma controlada a `200 OK` con `vistaParcial: true`.
- **Semilla para `E2E-02` (beca cancelable):** `Ascenso.Demo.Areas45` siembra una beca dedicada (`45de0000-0000-4000-8000-000000000300`) en `ascenso_seguimiento` y `ascenso_desembolsos` para demostrar revocación con OTP sin afectar las becas `0100` y `0200`. Para observar la disminución del monto comprometido y el incremento de cupo en `ascenso_programas` durante `E2E-02`, coordinar la reserva correspondiente en la semilla del Área 3.

---

## 3. Operación y despliegue (Área 5)

- **Migraciones:** en producción ejecutar desde `src/GestionDeBecas`:
  ```powershell
  dotnet ef database update --project Ascenso.GestionDeBecas.Infrastructure
  ```
- **Firebase:** fuera de `Development` se exigen `FIREBASE_STORAGE_BUCKET` y archivo montado en `FIREBASE_CREDENTIALS_PATH`. Usar:
  ```powershell
  docker compose -f docker-compose.yml -f src/GestionDeBecas/compose.firebase.yml up -d gestion-de-becas
  ```
- **Salud:** `/health` valida conectividad real con PostgreSQL (devuelve `503` si la base no responde). `/salud` se mantiene como alias liviano.
