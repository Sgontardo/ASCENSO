# Contratos e Integraciones Pendientes — Área 4 (`Ascenso.Desembolsos`)

Este documento consolida los contratos y configuraciones que dependen de otras áreas para la integración productiva completa del Área 4 (HU-40 a HU-50). Los resultados con Testcontainers cubren PostgreSQL y receptores HTTP de prueba. Cada equipo debe aportar evidencia de su contrato en el entorno compartido antes del cierre productivo.

## Responsabilidad y evidencia de cierre

| Responsable | Entrega pendiente | Comprobación conjunta |
|---|---|---|
| Finanzas y Operaciones | Nombres y reglas de bancos aprobados, incluidos cambios históricos | Alta y modificación de una cuenta propia y otra de tercero. Rechazar longitudes incorrectas y bancos desconocidos. |
| Área 7 | Atributos de usuario, `defaultClientScopes` en `gestion-becas-desembolsos` y clientes M2M según §1 | Verificar identificación, alcance de programas (incluido `alcance: "Todos"`), OTP real y acceso a los endpoints internos con tokens del entorno. |
| Área 1 · Postulaciones | Rol `ServicioInterno` y `ValidIssuers` (interno + público) para consulta de nombre por persona | Obtener el nombre desde `GET /internos/personas/{personaId}/nombre` con token M2M en Compose durante una revisión vencida. |
| Área 3 | Presupuesto por periodo, convenio vigente (`disponible`) y recepción contable idempotente | Distinguir cifras de dos periodos, validar convenio vigente/vencido y conciliar pago, devolución y cancelación por cierre sin duplicar el mismo `eventoId`. |
| Área 5 | Evento de conclusión, proyección histórica y estado detallado del compromiso | Concluir una beca y repetir la entrega sin liberar dos veces. Verificar HU-49/50 tras la renovación. Para CA-42.4 acordar el estado textual, pues el booleano actual no distingue en revisión de rechazado. |
| Área 6 | Catálogo, proyección de eventos del §3 y enrutamiento de `OfertaAceptada` hacia Reportería | Verificar aviso único por evento y actualización de indicadores con `ProgramaId` en Reportería, además del acuse HTTP. |
| Operaciones | Migraciones, claves persistentes y credencial Firebase | Reiniciar, descifrar cuentas previas, exportar CSV/PDF y comprobar firma y expiración. |

### Configuración que mantiene el Área 4

- Aplicar todas las migraciones, incluidas `ReservarEntregasEIndicesDeConsulta` y `DistinguirRemanenteParcialEIndiceOutbox`, antes de iniciar la versión nueva. En producción ejecutar desde `src/Desembolsos` el comando `dotnet ef database update --project Ascenso.Desembolsos.Infrastructure` con la conexión del entorno. Detener los workers de la versión anterior durante el cambio.
- El banco de ejemplo solo se admite en desarrollo. Conservar las reglas bancarias de PostgreSQL en `desembolsos.reglas_de_cuenta_por_banco`. Si falta una entidad en la tabla, `DESEMBOLSOS_BANCOS_JSON` admite un objeto de nombres y longitudes, por ejemplo `{"Entidad de prueba":20}` únicamente para pruebas. Los patrones adicionales se administran en la tabla. En producción, sin catálogo operativo, `/health` responde 503.
- La confirmación debe respetar el tipo y el identificador programados. La fecha de pago se evalúa en `FUNDACION_ZONA_HORARIA` (por defecto `America/Caracas`). Para HU-44, Finanzas debe decidir si se admiten reprogramaciones fuera del periodo original antes de imponer otra restricción.
- En Compose las consultas usan nombres internos. Para HU-46 configurar cada pareja `REVISIONES_*_CLIENT_ID` y `REVISIONES_*_CLIENT_SECRET`. Sin ellas Development usa contexto simulado y producción rechaza el arranque.
- Mantener `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL` vacío solo mientras se prepara la integración. Para operar con pagos reales configurar `http://programas:8080/internos/eventos` y la pareja M2M. Revisar los movimientos anteriores y conciliar por `eventoId`. El envío es al menos una vez. Tras caída del worker la reserva expira en cinco minutos. Inspeccionar rechazos y mensajes con diez intentos antes de reintentarlos.
- Fuera de Development se exige una URL válida de autorización, bucket y archivo de credenciales existente. Montar la credencial Firebase solo para lectura usando el archivo adicional `compose.firebase.yml` en esta carpeta. Definir `DESEMBOLSOS_FIREBASE_ARCHIVO` con la ruta absoluta del host y `FIREBASE_STORAGE_BUCKET`. Desde la raíz usar `docker compose -f docker-compose.yml -f src/Desembolsos/compose.firebase.yml up -d desembolsos`. Ver [HU-50](HU-50.md) para la retención del bucket. Respaldar el volumen de claves y corregir permisos sin borrarlo.

---

## 1. Área 7 — Administración y Keycloak

### 1.1. Atributo `identificacion` en usuarios de Keycloak (Prioridad Crítica — HU-40 / HU-41)
- **Situación actual:** El *protocol mapper* `identificacion` ya fue agregado al cliente `ascenso-web` en `deploy/keycloak/realm-ascenso.json` (incluyendo el claim en `access_token`, `id_token` y `userinfo`).
- **Pendiente en Área 7:** Asegurar que `Ascenso.Administracion` propague el atributo de usuario `identificacion` al crear o actualizar usuarios en Keycloak (análogo al PR #219 para `becarioId`). Sin ese atributo en el usuario, `UsuarioActual.Identificacion` llega vacío y toda cuenta registrada por un `Becario` se marca como cuenta de tercero (`esTercero = true`).

### 1.2. Cuentas de servicio M2M (`client_credentials`) y usuarios demo
- **Clientes M2M requeridos en `realm-ascenso.json` (rol `Integracion` salvo Postulaciones):**
  - `desembolsos-programas` (audiencia `programas-api`): usado por `PublicadorParaProgramas`, `PresupuestoProgramaAdapter` y `DatosDePagoDelConvenioAdapter`.
  - `desembolsos-seguimiento` (audiencia `gestion-becas-api`/`seguimiento-api`): usado por `ConsultaEstadoBecaSeguimiento` y `BecaOtorgadaPortAdapter`.
  - `revisiones-programas` y `revisiones-gestion-becas` usan `Integracion`. Para `revisiones-postulaciones` se requiere `ServicioInterno` y audiencia `postulaciones-api`.
- **Cliente `gestion-becas-desembolsos` en `deploy/keycloak/realm-ascenso.json`:** agregar `"defaultClientScopes": ["roles", "basic"]`, `"clientAuthenticatorType": "client-secret"` y `"fullScopeAllowed": true` (como el resto de clientes M2M) para asegurar que el token incluya `realm_access.roles` (`Integracion`) al invocar `POST /internos/eventos` de Desembolsos.
- **Script `deploy/keycloak/aprovisionar-demo.ps1`:**
  - Aprovisionar el secreto de `gestion-becas-desembolsos` (`GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET`) y de los clientes M2M anteriores en `.env`.
  - Crear usuarios demo con roles `AdministradorFinanciero`, `Direccion` y `Becario` (con atributos `becarioId` e `identificacion`).

### 1.3. Alcance global (`alcance: "Todos"`) en `GET /internos/autorizacion/contexto/{usuarioId}`
- `Ascenso.Desembolsos` ya interpreta `alcance: "Todos"` tanto en HU-46 (`AlcanceDeAlertasHttp`) como en HU-50 (`AlcanceDeProgramasHttp`), alineándose con `AdaptadoresDeAutorizacion` del Área 7 cuando `Coordinador` tiene alcance global o está habilitado `Autorizacion:PermitirPersonalSinAlta` en entornos de prueba.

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
- **Contrato esperado:** Permitir rol `Integracion` en este endpoint o exponer `GET /internos/universidades/{universidadId}` con `{ disponible, datosBancarios: { banco, cuentaEnmascarada } }`. `DatosDePagoDelConvenioAdapter` ya rechaza convenios con `disponible: false` como `Convenio.SinDatosDePago`.

---

## 3. Área 6 — Comunicaciones y Reportería

### 3.1. Eventos pendientes en `CatalogoDeNotificaciones.cs` (`src/Comunicaciones`)
Desembolsos publica estos eventos vía outbox hacia `POST /internos/eventos`, pero actualmente Comunicaciones los descarta por no estar en el catálogo:

| Evento | Destinatario | Campos clave en `contenido` |
|---|---|---|
| `DatosDePagoRegistrados` (HU-40) | Becario / Finanzas | `becarioId`, `ultimosCuatro`, `titularTerceroConfirmado`, `ocurridoEn` |
| `ReporteFinancieroListo` (HU-50) | Solicitante (`usuarioId`) | `reporteId`, `usuarioId`, `formato`, `fechaDeCorte`, `estado`, `archivoDisponible` (sin URL firmada) |
| `DesembolsoReprogramado` (HU-44) | Becario | `becaId`, `becarioId`, `desembolsoOrigenId`, `desembolsoId`, `fechaProgramada`, `monto`, `moneda`, `estado`, `destinatarioTipo`, `destinatarioId`, `ocurridoEn` |

### 3.2. Reportería (HU-70)
- `docker-compose.yml` ya incluye `http://reporteria:8080/internos/eventos` en `EVENTOS_DESTINOS` de `desembolsos`.
- Para que las proyecciones de `DesembolsoPagado` y `DesembolsoDevuelto` en Reportería queden asociadas a su `ProgramaId` (`BecaProyectada`), el servicio `programas` en `docker-compose.yml` (o `EVENTOS_DESTINOS` en `.env`) también debe entregar `OfertaAceptada` hacia `http://reporteria:8080/internos/eventos`.
- Queda por acordar si Área 4 debe emitir además `RegistroDeBitacora` consolidado hacia Reportería para auditoría externa.

---

## 4. Área 5 — Gestión de Becas

- **Habilitado en Área 4:** `GET /api/desembolsos/programados` ya acepta tanto `AdministradorFinanciero` (+ 2FA) como JWT de servicio con rol `Integracion` para consultas desde `GestionDeBecas` (HU-58 / HU-60).
- **Pendiente en Área 5:**
  - Emitir el evento `BecaConcluida` hacia `POST http://desembolsos:8080/internos/eventos` al concluir una beca (HU-58); `BecaEventosAdapter` ya está listo para procesarlo.
  - Definir si se requerirá una proyección histórica por periodo para reportes de periodos anteriores tras renovaciones (HU-50).

---

## 5. Área 1 — Postulaciones

### 5.1. Validación de emisores JWT (`ValidIssuers`) para consultas M2M en Docker Compose (HU-46)
- **Endpoint consumido:** `GET /internos/personas/{personaId}/nombre` (`ContextoDeBecaAdapter`, con JWT M2M `revisiones-postulaciones`, rol `ServicioInterno`, audiencia `postulaciones-api`).
- **Discrepancia actual:** `src/Postulaciones/Ascenso.Postulaciones.Api/Seguridad/ConfiguracionDeSeguridad.cs` configura `ValidIssuer` (singular) con el emisor público en lugar de `ValidIssuers` (emisor interno + público, como Programas, Desembolsos y Gestión de Becas).
- **Contrato esperado:** Aceptar tanto el emisor interno (`http://keycloak:8080/realms/ascenso`) como el emisor público (`POSTULACIONES_KEYCLOAK_ISSUER`) para evitar `401 Unauthorized` en llamadas M2M dentro de Docker Compose.
