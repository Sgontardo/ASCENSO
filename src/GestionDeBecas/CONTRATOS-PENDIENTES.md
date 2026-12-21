# Contratos e Integraciones Pendientes — Área 5 (`Ascenso.GestionDeBecas`)

Este documento consolida los contratos y configuraciones que dependen de otras áreas para la integración productiva completa del Área 5 (HU-45 a HU-48 y HU-51 a HU-61). La integración entre Área 4 (`Desembolsos`) y Área 5 (`GestionDeBecas`) ya está cerrada de extremo a extremo, incluido D14 (`GET /api/desembolsos/programados?becaId=&periodo=`).

## Responsabilidad y evidencia de cierre

| Responsable | Entrega pendiente | Comprobación conjunta |
|---|---|---|
| Área 3 · Programas | Exponer `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` | Verificar entrega de reporte (HU-51), certificación universitaria (HU-52), evaluación de permanencia (HU-54), conclusión (HU-58) y pausas (HU-59) con JWT M2M. |
| Área 6A · Comunicaciones | Incorporar los 11 eventos faltantes del Área 5 en `CatalogoDeNotificaciones.cs` | Confirmar recepción y generación de notificaciones para pausas, conclusión y renovaciones sin descartes silenciosos. |
| Área 6B · Reportería | Exponer contrato D8 `GET /internos/becas/{becaId}/linea-de-tiempo` con JWT M2M | Verificar línea de tiempo consolidada (`vistaParcial = false`) en HU-61 con hitos financieros y externos deduplicados. |
| Área 7 · Administración y Keycloak | Clientes M2M en `realm-ascenso.json`, `defaultClientScopes` en `gestion-becas-desembolsos` y permiso funcional de lectura para `AdministradorFinanciero` en HU-61 | Validar tokens M2M en Compose (incluyendo `AREA7_CONFLICTOS_URL` y `AREA7_AUTORIZACION_URL`) y consulta de línea de tiempo con roles múltiples. |
| Operaciones | Migraciones EF Core y credencial Firebase vía `compose.firebase.yml` | Aplicar migraciones sobre `ascenso_seguimiento`, montar `GESTION_BECAS_FIREBASE_ARCHIVO` y comprobar `/health`. |

---

## 1. Área 3 — Programas

### 1.1. Configuración académica por programa y universidad (Prioridad Crítica — HU-51, HU-52, HU-54, HU-58, HU-59)
- **Endpoint consumido:** `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` (`ConfiguracionAcademicaHttp`, con JWT M2M `GESTION_BECAS_CONFIGURACION_ACADEMICA_*`).
- **Situación actual:** El endpoint aún no existe en `src/Programas`, por lo que las operaciones académicas y de pausa responden `503 Service Unavailable` contra el contenedor real de Programas.
- **Campos esperados:** `coordinadorId`, `escalaMinima`, `escalaMaxima`, `condiciones[]` (`nombre`, `tipoDeDato`, `campoAcademico`, `consecuencia`, umbrales), `consecuenciaPorReporteNoEntregado`, `excepcionAConclusionAutomatica` y `duracionMaximaDePausaEnDias`.

---

## 2. Área 6 — Comunicaciones y Reportería

### 2.1. Eventos pendientes en `CatalogoDeNotificaciones.cs` (`src/Comunicaciones`)
El outbox de Área 5 publica estos eventos hacia `POST /internos/eventos`, pero actualmente Comunicaciones los descarta por no estar en el catálogo:
- **HU-55:** `ConsecuenciaDescartada`
- **HU-57 / HU-58:** `RenovacionRechazada`, `RenovacionNoSolicitada`, `SolicitudTardiaAutorizada`, `AvisoDeConclusion`, `BecaConcluida`
- **HU-59 / HU-60:** `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada`, `PausaRechazada`, `PausaNoAplicada`

### 2.2. Contrato D8 en Reportería (HU-61)
- **Endpoint esperado:** `GET /internos/becas/{becaId}/linea-de-tiempo` con JWT M2M (`GESTION_BECAS_D8_*`), devolviendo `{ becaId, completa, registros: [{ registroId, eventoId, becaId, accion, tipo, ocurridoEn, periodo, actorUsuarioId, actorRol }] }` sin datos bancarios ni textos libres sensibles.
- Mientras `GESTION_BECAS_D8_URL` esté vacío o Reportería no exponga el endpoint, HU-61 degrada de forma controlada a `200 OK` con `vistaParcial: true`.

---

## 3. Área 7 — Administración y Keycloak

- **Cliente `gestion-becas-desembolsos`:** completar `defaultClientScopes: ["roles", "basic"]`, `clientAuthenticatorType: "client-secret"` y `fullScopeAllowed: true` en `deploy/keycloak/realm-ascenso.json` (se reutiliza tanto para `POST /internos/eventos` como para `GET /api/desembolsos/programados` D14).
- **Clientes M2M pendientes en `realm-ascenso.json`:**
  - `GESTION_BECAS_CONFIGURACION_ACADEMICA_*` (audiencia `programas-api`)
  - `GESTION_BECAS_PRESUPUESTO_*` (audiencia `programas-api`)
  - `GESTION_BECAS_RENOVACIONES_FUENTE_*` (audiencia `gestion-becas-api`)
  - `GESTION_BECAS_D8_*` (audiencia `reporteria-api`)
- **Permiso de lectura en HU-61:** acordar un permiso específico para que `AdministradorFinanciero` pueda consultar la línea de tiempo vía `ServicioDeAutorizacion` (hoy se valida mediante rol + 2FA + `GET /internos/autorizacion/contexto/{usuarioId}` comprobando `activo`, `alcance` y conflictos).

---

## 4. Operación y despliegue (Área 5)

- **Migraciones:** en producción ejecutar `dotnet ef database update --project Ascenso.GestionDeBecas.Infrastructure` desde `src/GestionDeBecas` antes de iniciar la nueva versión.
- **Firebase:** fuera de Development se exigen `FIREBASE_STORAGE_BUCKET` y archivo montado en `FIREBASE_CREDENTIALS_PATH`. Usar `docker compose -f docker-compose.yml -f src/GestionDeBecas/compose.firebase.yml up -d gestion-de-becas`.
- **Salud:** `/health` valida conectividad real con PostgreSQL (devuelve `503` si la base no responde). `/salud` se mantiene como alias liviano.
