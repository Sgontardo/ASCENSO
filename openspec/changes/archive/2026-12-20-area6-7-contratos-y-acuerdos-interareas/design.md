# Design — Contratos y acuerdos interáreas de las Áreas 6 y 7

## Context

Las Áreas 6 y 7 operan en tres microservicios .NET 8 hexagonales (`Ascenso.Comunicaciones`, `Ascenso.Reporteria`, `Ascenso.Administracion`) que colaboran exclusivamente mediante eventos de integración (outbox/inbox idempotentes por `eventoId`) y consultas HTTP internas autenticadas con JWT de Keycloak. No se leen bases de datos de otros servicios.

Estado observado en el código base (`origin/develop`, `8c5aebd`):
- `src/GestionDeBecas` ya emite `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `BecaRevocada`, `BecaReactivada`, `RenovacionSolicitada` y `RenovacionAprobada` (HU-47, HU-48, HU-51, HU-52, HU-55 y HU-56). También consume `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`, pero aún no existe un emisor único documentado para ambas aperturas.
- `src/GestionDeBecas` y `src/Desembolsos` consumen `/api/identidad/otp/emitir` y `/api/identidad/otp/validar` de `Administracion` (actualmente `[AllowAnonymous]`).
- `src/Administracion` ya propaga el atributo `becarioId` a Keycloak (PR #219), pero no recibe `identificacion` (cédula) desde el alta de cuenta en HU-73; la cédula nace en `src/Postulaciones` (HU-01).
- `src/Comunicaciones` y `src/Administracion` escriben bitácora local en `UnidadDeTrabajo`, pero todavía no publican `RegistroDeBitacora` en su outbox hacia `Reporteria`.
- `deploy/keycloak/realm-ascenso.json` define `gestion-becas-desembolsos` sin `defaultClientScopes: ["roles","basic"]`, y aún faltan clientes M2M para Área 4 y para las llamadas internas de Áreas 6–7.
- `src/Administracion/Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs` contiene la lista actual de permisos y las incompatibilidades de RD-24.

## Goals / Non-Goals

**Goals:**
- Consolidar en `docs/acuerdos/contratos-interareas-areas6-7.md` la fuente única de verdad de contratos HTTP, eventos, payloads JSON, clientes M2M, permisos D-A7-08 y frontera de pruebas.
- Alinear `docs/ddd/area-6/20-decisiones-y-supuestos.md`, `docs/ddd/area-7/19-decisiones-y-supuestos.md` y `docs/ddd/area-7/07-agregado-tipo-de-usuario.md` con el estado real del código.

**Non-Goals:**
- Escribir o modificar código C#, migraciones, `docker-compose.yml`, `.env.example` o `realm-ascenso.json` (se ejecutan en changes `02` al `16`).
- Redefinir pantallas del portal web (`src/Web`).

## Decisions

### 1. Eventos de seguimiento académico y renovación (Área 5 → Área 6)
- **Nombres congelados:** `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`, `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `ReservaDePresupuestoRechazada`.
- **Campos mínimos garantizados:**
  - `PeriodoDeReporteAbierto`: `{ eventoId, periodoAcademicoId, periodo, fechaLimiteDeEntrega, programaId? }` (emisor a confirmar entre `Programas` al abrir ciclo académico de reporte o proceso administrativo; `GestionDeBecas` ya lo consume).
  - `VentanaDeRenovacionAbierta`: `{ eventoId, programaId, periodoAcademicoId, periodo, desde, hasta, version }`.
  - `ReporteAcademicoRecibido` / `ReporteAcademicoTardio`: `{ becaId, becarioId, personaId, programaId, periodoAcademicoId, periodo, reporteId, version, origen, promedio, escalaMaxima, entregaTardia, coordinadorId, fechaLimiteDeEntrega, instante }`.
  - `ReporteAcademicoCertificadoPorUniversidad`: `{ becaId, becarioId, personaId, programaId, universidadId, periodoAcademicoId, periodo, coordinadorId, instante, pendientes, promedio?, origen }`.
  - `RenovacionSolicitada`: `{ renovacionId, becaId, becarioId, personaId, programaId, periodo, periodoAcademicoId, coordinadorId, avisarBecario, avisarCoordinador, informarADireccion, resultadoDeReserva, montoSolicitado?, moneda?, instante }`.
- **Normalización de promedio (HU-68):** `Reporteria` debe validar `escalaMaxima > 0` y normalizar o almacenar junto al promedio para evitar mezclar escalas (p. ej. 0–20 vs 0–100). `GestionDeBecas` también deberá despachar `ReporteAcademicoTardio` hacia `Reporteria`.

### 2. Contactos reales y `nombre` del becario
- Área 7 (`Administracion`): `GET /internos/usuarios/{usuarioId}/contacto` → `{ usuarioId, nombre, correo, activo, tipo }`.
- Área 1 (`Postulaciones`): `GET /internos/personas/{personaId}/contacto` → `{ personaId, cuentaId?, nombre, correo, telefono? }` (sin datos socioeconómicos).
- Área 3 (`Programas`): `GET /internos/programas/{programaId}/responsables` → `{ programaId, coordinadores: [{ usuarioId, nombre, correo }], direccion?: ... }`.
- Evento `BecarioHabilitado` (Área 3 → `Reporteria`): agregar campo opcional/esperado `nombre` para perfiles individuales con consentimiento (HU-68).

### 3. Propagación de `identificacion` a Keycloak (Área 1 → Área 7)
- `Postulaciones` emite `PerfilDePostulanteActualizado` al registrar o actualizar perfil (`RegistrarPerfilCommandHandler` / `ActualizarPerfilCommandHandler`): `{ cuentaId, personaId, identificacion, ocurridoEn }`.
- `Administracion` consume el evento de forma idempotente por `eventoId` y actualiza el atributo de usuario `identificacion` en Keycloak (reutilizando el mecanismo de `EstablecerAtributoAsync` del PR #219).

### 4. Documentos de soporte de auditoría externa (Áreas 2, 3 y 4 → Reportería)
- Endpoint estándar en Áreas 2 (actas de ranking/casos límite), 3 (cartas y convenios) y 4 (comprobantes de desembolso):
  `GET /internos/auditoria/documentos/{documentoId}` → stream binario con `Content-Type` y `Content-Disposition`, o `404` cuando no exista.
- `Reporteria` trata `404` de forma fail-soft añadiendo la entrada a `faltantes.csv` (HU-72 FA-2).

### 5. Uso de periodo académico (HU-78 CA-78.6) y búsqueda de postulante (HU-79)
- Áreas 1, 3 y 5: `GET /internos/periodos/{codigo}/en-uso` → `{ codigo, enUso, motivo? }`. Fuera de `Development`, `Administracion` opera en modo fail-closed (no elimina si algún área reporta error o timeout).
- Área 1: `GET /internos/postulantes/buscar?termino=&programaId=` → lista de `{ personaId, postulacionId?, nombre, identificacion, programaId, nombrePrograma }` sin ingresos, composición familiar ni documentos (RD-25).

### 6. Estándar de pruebas y frontera `CA-80.6`
- Pruebas de los changes `02`–`17`: **`xUnit + NSubstitute + FluentAssertions`** (+ Testcontainers en integración). No migrar pruebas existentes a Moq.
- `CA-80.6` (reconexión SignalR): en el alcance backend se verifica con cliente `HubConnection` automatizado (desconexión controlada, emisión de evento mientras está caído, reconexión y consulta completa del panel).

## Authorization Matrix (endpoints internos del contrato)

| Endpoint | Dueño | Consumidor(es) | Política JWT / Rol | Audiencia |
|---|---|---|---|---|
| `GET /internos/usuarios/{id}/contacto` | Área 7 | Comunicaciones | `Integracion` / `ServicioInterno` | `administracion-api` |
| `GET /internos/autorizacion/*` | Área 7 | Áreas 1–6 | `Integracion` / `ServicioInterno` (transición en change `03`/`15`) | `administracion-api` |
| `POST /api/identidad/otp/{emitir,validar}` | Área 7 | Desembolsos (4) y Gestión de Becas (5) | `Integracion` (se exige solo en change `15`, tras changes `13` y `14`) | `administracion-api` |
| `GET /internos/personas/{personaId}/contacto` | Área 1 | Comunicaciones | `ServicioInterno` | `postulaciones-api` |
| `GET /internos/postulantes/buscar` | Área 1 | Administración / portal vía BFF | `ServicioInterno` o personal con `DeclararConflictoDeInteres` + 2FA | `postulaciones-api` |
| `GET /internos/programas/{id}/responsables` | Área 3 | Comunicaciones | `Integracion` | `programas-api` |
| `GET /internos/auditoria/documentos/{id}` | Áreas 2, 3, 4 | Reportería | `Integracion` | audiencia de cada servicio |
| `GET /internos/periodos/{codigo}/en-uso` | Áreas 1, 3, 5 | Administración | `Integracion` / `ServicioInterno` | audiencia de cada servicio |

Clientes M2M a documentar en `docs/acuerdos/contratos-interareas-areas6-7.md` con `defaultClientScopes: ["roles","basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`:
- Área 4 (de `CONTRATOS-PENDIENTES.md`): `desembolsos-programas`, `desembolsos-seguimiento`, `revisiones-programas`, `revisiones-gestion-becas`, `revisiones-postulaciones` (rol `ServicioInterno`), `gestion-becas-desembolsos` (corregir scopes).
- Áreas 6–7 y OTP: `comunicaciones-administracion`, `comunicaciones-postulaciones`, `comunicaciones-programas`, `reporteria-administracion`, `reporteria-auditoria`, `administracion-calendario`, `desembolsos-identidad`, `gestion-becas-identidad` (todos sin secretos en el repo; nombres de variables vacías para `.env.example`).

## Risks / Trade-offs

- [Supuesto desalineado en `docs/ddd/` respecto al código real] → Mitigación: la tarea 1 exige verificar nombres y campos exactos en `src/` antes de redactar el acuerdo.
- [Cierre prematuro de `/api/identidad/otp/*` rompe pagos o revocaciones] → Mitigación: el acuerdo deja explícita la secuencia obligatoria: clientes M2M (change `03`) → consumidores Área 4 y 5 (`13`, `14`) → obligatoriedad en Área 7 (`15`).
- [Emisor de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`] → Mitigación: documentar el emisor elegido y las condiciones de fallo/idempotencia en el acuerdo antes del change `07` y `14`.
