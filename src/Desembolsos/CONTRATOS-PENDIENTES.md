# Contratos e Integraciones Pendientes — Área 4 (`Ascenso.Desembolsos`)

Este documento consolida los contratos y configuraciones que dependen de otras áreas para la integración productiva completa del Área 4 (HU-40 a HU-50). Todas las integraciones del lado de `Ascenso.Desembolsos` ya están implementadas detrás de puertos y adaptadores con soporte M2M (`client_credentials`).

---

## 1. Área 7 — Administración y Keycloak

### 1.1. Atributo `identificacion` en usuarios de Keycloak (Prioridad Crítica — HU-40 / HU-41)
- **Situación actual:** El *protocol mapper* `identificacion` ya fue agregado al cliente `ascenso-web` en `deploy/keycloak/realm-ascenso.json` (incluyendo el claim en `access_token`, `id_token` y `userinfo`).
- **Pendiente en Área 7:** Asegurar que `Ascenso.Administracion` propague el atributo de usuario `identificacion` al crear o actualizar usuarios en Keycloak (análogo al PR #219 para `becarioId`). Sin ese atributo en el usuario, `UsuarioActual.Identificacion` llega vacío y toda cuenta registrada por un `Becario` se marca como cuenta de tercero (`esTercero = true`).

### 1.2. Cuentas de servicio M2M (`client_credentials`) y usuarios demo
- **Clientes M2M requeridos en `realm-ascenso.json` (con rol de realm `Integracion`):**
  - `desembolsos-programas` (audiencia `programas-api`): usado por `PublicadorParaProgramas`, `PresupuestoProgramaAdapter` y `DatosDePagoDelConvenioAdapter`.
  - `desembolsos-seguimiento` (audiencia `gestion-becas-api`/`seguimiento-api`): usado por `ConsultaEstadoBecaSeguimiento` y `BecaOtorgadaPortAdapter`.
  - `revisiones-programas`, `revisiones-gestion-becas`, `revisiones-postulaciones` (HU-46): usados por `ContextoDeBecaAdapter`.
- **Script `deploy/keycloak/aprovisionar-demo.ps1`:**
  - Aprovisionar el secreto de `gestion-becas-desembolsos` (`GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET`) y de los clientes M2M anteriores en `.env`.
  - Crear usuarios demo con roles `AdministradorFinanciero`, `Direccion` y `Becario` (con atributos `becarioId` e `identificacion`).

---

## 2. Área 3 — Programas y Presupuesto

### 2.1. Presupuesto por periodo para reporte financiero (HU-50 / RF-23)
- **Endpoint consumido:** `GET /api/programas/presupuesto` y `GET /api/programas/{programaId}/presupuesto?periodo={AAAA-N}` (con JWT M2M `desembolsos-programas`, rol `Integracion`).
- **Discrepancias actuales:**
  1. `PresupuestoDeProgramasController` exige rol humano + 2FA (`amr=otp`), incompatible con llamadas M2M en segundo plano desde Hangfire.
  2. El detalle actual devuelve acumulados globales sin filtrar por `?periodo=`.
- **Contrato esperado:** Aceptar JWT `Integracion` y devolver `cifras` y `aportesPorDonante` **al mismo nivel en la raíz del JSON** (coincidiendo con `PresupuestoProgramaAdapter` y `DetalleDelPresupuestoDto`):

```json
{
  "cifras": {
    "programaId": "00000000-0000-0000-0000-000000000001",
    "nombre": "Programa Excelencia",
    "periodo": "2026-1",
    "moneda": "USD",
    "presupuestoTotal": 50000.00,
    "ofertasEmitidas": 10000.00,
    "becasSinDesembolsar": 9600.00,
    "renovacionesPendientes": 400.00,
    "liberadoPorRevocacion": 600.00
  },
  "aportesPorDonante": [
    { "donanteId": "00000000-0000-0000-0000-000000000010", "nombre": "Fundación X", "neto": 50000.00 }
  ]
}
```

Ver detalle completo en [HU-50.md](HU-50.md).

### 2.2. Datos bancarios de universidad aliada (HU-42)
- **Endpoint consumido:** `GET /api/programas/universidades/{universidadId}` (`DatosDePagoDelConvenioAdapter`, con JWT M2M `desembolsos-programas`).
- **Discrepancia actual:** `UniversidadesAliadasController` exige rol humano (`Coordinador`/`Direccion`) + 2FA (`amr=otp`).
- **Contrato esperado:** Permitir rol `Integracion` en este endpoint o exponer `GET /internos/universidades/{universidadId}` con `{ datosBancarios: { banco, cuentaEnmascarada } }`.

---

## 3. Área 6 — Comunicaciones y Reportería

### 3.1. Eventos pendientes en `CatalogoDeNotificaciones.cs` (`src/Comunicaciones`)
Desembolsos publica estos eventos vía outbox hacia `POST /internos/eventos`, pero actualmente Comunicaciones los descarta por no estar en el catálogo:

| Evento | Destinatario | Campos clave en `contenido` |
|---|---|---|
| `DatosDePagoRegistrados` (HU-40) | Becario / Finanzas | `becarioId`, `banco`, `ultimosCuatro`, `esTercero` |
| `ReporteFinancieroListo` (HU-50) | Solicitante (`usuarioId`) | `reporteId`, `usuarioId`, `formato`, `fechaDeCorte`, `estado`, `archivoDisponible` (sin URL firmada) |
| `DesembolsoReprogramado` (HU-44) | Becario | `becaId`, `becarioId`, `desembolsoOrigenId`, `nuevoDesembolsoId`, `nuevaFechaProgramada`, `monto`, `moneda` |

### 3.2. Reportería (HU-70)
- `docker-compose.yml` ya incluye `http://reporteria:8080/internos/eventos` en `EVENTOS_DESTINOS` de `desembolsos`.
- Queda por acordar si Área 4 debe emitir además `RegistroDeBitacora` consolidado hacia Reportería para auditoría externa.

---

## 4. Área 5 — Gestión de Becas

- **Habilitado en Área 4:** `GET /api/desembolsos/programados` ya acepta tanto `AdministradorFinanciero` (+ 2FA) como JWT de servicio con rol `Integracion` para consultas desde `GestionDeBecas` (HU-58 / HU-60).
- **Pendiente en Área 5:**
  - Emitir el evento `BecaConcluida` hacia `POST http://desembolsos:8080/internos/eventos` al concluir una beca (HU-58); `BecaEventosAdapter` ya está listo para procesarlo.
  - Definir si se requerirá una proyección histórica por periodo para reportes de periodos anteriores tras renovaciones (HU-50).
