# Contratos y acuerdos interáreas de las Áreas 6 y 7

**Fecha de congelamiento:** 2026-12-20
**Alcance:** contratos de integración entre las Áreas 6 y 7 (`Ascenso.Comunicaciones`, `Ascenso.Reporteria`, `Ascenso.Administracion`) y las Áreas 1 a 5 (`Postulaciones`, `Evaluación`, `Programas`, `Desembolsos`, `Gestión de Becas`).
**Fuente de verdad:** este documento. Los changes de código `02` al `17` lo usan como contrato de referencia y no pueden cambiarlo sin actualizar antes este acuerdo.
**Verificación de base:** código de `origin/develop` en `8c5aebd`, complementado con `docs/ddd/area-6/`, `docs/ddd/area-7/`, `src/Desembolsos/CONTRATOS-PENDIENTES.md` y `deploy/keycloak/realm-ascenso.json`.

> **Alcance documental de este change:** este acuerdo no modifica código C#, migraciones, `docker-compose.yml`, `.env.example` ni `deploy/keycloak/realm-ascenso.json`. Las variables y clientes listados aquí son el contrato que implementarán los changes de código; los secretos nunca se escriben en el repositorio.

Documentos relacionados:

- [Decisiones y supuestos del Área 6](../ddd/area-6/20-decisiones-y-supuestos.md)
- [Decisiones y supuestos del Área 7](../ddd/area-7/19-decisiones-y-supuestos.md)
- [Agregado `TipoDeUsuario` y lista de permisos D-A7-08](../ddd/area-7/07-agregado-tipo-de-usuario.md)
- [Eventos de dominio y de integración del Área 6](../ddd/area-6/15-eventos-de-dominio.md)
- [Servicio de autorización del Área 7](../ddd/area-7/09-servicio-de-autorizacion.md)
- [Contratos e integraciones pendientes del Área 4](../../src/Desembolsos/CONTRATOS-PENDIENTES.md)
- [Base común: Docker Compose, PostgreSQL y Keycloak](base-comun-docker-compose.md)
- [Realm de Keycloak](../../deploy/keycloak/realm-ascenso.json)
- [README de Reportería](../../src/Reporteria/README.md), [README de Comunicaciones](../../src/Comunicaciones/README.md) y [README de Administración](../../src/Administracion/README.md)

Convenciones de este contrato:

- **MUST / MUST NOT** indican obligación contractual; las diferencias entre el código actual y el contrato se recogen en la sección 11.
- Los identificadores son UUID en texto; las fechas y horas son ISO-8601 con desplazamiento (`DateTimeOffset`); los importes llevan moneda ISO (`USD`); los JSON usan `camelCase` salvo que se indique lo contrario.
- Los eventos de integración viajan por el **sobre común** del proyecto: `{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }`. La entrega es **al menos una vez** desde el outbox y **idempotente por `eventoId`** en el receptor. `Postulaciones` usa hoy el sobre legado `{ eventoId, nombre, version, origen, ocurridoEn, actor, programaId, personaId, datos }`; `Comunicaciones` y `Reportería` lo aceptan, y este contrato exige que cualquier consumidor nuevo acepte también sus campos equivalentes.
- Ningún evento, respuesta HTTP ni registro de bitácora puede llevar ingreso familiar, composición familiar, contraseñas, códigos OTP, tokens, secretos de segundo factor ni números de cuenta completos (RD-25, RN-13).

---

## 1. Resumen ejecutivo y alcance

### 1.1 Servicios y responsabilidades

| Área | Servicio | Puerto local | Rol en este acuerdo |
|---|---|---|---|
| 6 | `Ascenso.Comunicaciones` | 5006 | Consume eventos para notificar, abrir/cumplir plazos y resolver contactos reales; publica notificaciones y su bitácora local. |
| 6 | `Ascenso.Reporteria` | 5008 | Consolida `RegistroDeBitacora`, proyecta promedio académico y nombre del becario, consulta documentos de auditoría y expone el panel con SignalR. |
| 7 | `Ascenso.Administracion` | 5007 | Identidad y acceso, tipos de usuario, autorización, OTP de operaciones sensibles, calendario académico y conflictos de interés. |

Las Áreas 1 a 5 colaboran sin leer bases de datos ajenas:

| Área | Servicio | Aporta al contrato |
|---|---|---|
| 1 | `Ascenso.Postulaciones` | Eventos de perfil con `identificacion`, contacto y búsqueda de postulantes, uso de periodo, `ValidIssuers`. |
| 2 | `Ascenso.Evaluacion` | Documentos de auditoría (actas y casos límite), eventos y bitácora consolidada. |
| 3 | `Ascenso.Programas` | Emisor de aperturas de reporte y renovación, eventos `BecarioHabilitado` con `nombre`, responsables de programa, documentos de auditoría, uso de periodo. |
| 4 | `Ascenso.Desembolsos` | OTP compartido, comprobantes de auditoría, clientes M2M del Área 4, bitácora consolidada y `identificacion` en el JWT. |
| 5 | `Ascenso.GestionDeBecas` | Eventos reales de seguimiento académico y renovación, OTP compartido, uso de periodo y emisión parcial de `RegistroDeBitacora`. |

### 1.2 Separación P0-A núcleo y P0-B integraciones

| Bloque | Definición | Estado de partida |
|---|---|---|
| **P0-A · Núcleo** | Capacidades internas de las Áreas 6 y 7 ya implementadas en sus servicios: notificaciones y recordatorios (HU-62 a HU-64), consultas (HU-65, HU-66), consentimiento, reporte de impacto, consolidado, bitácora/auditoría, exportación (HU-67 a HU-72), identidad, usuarios, tipos, autorización, calendario, conflictos y panel (HU-73 a HU-80). | Implementado y probado dentro de cada servicio; no depende de cambios en otros servicios, salvo los contratos de esta lista. |
| **P0-B · Integraciones** | Contratos entre áreas que cierran brechas de punta a punta: eventos reales del Área 5, contactos reales, propagación de `identificacion`, clientes M2M/política de rutas internas y transición OTP, lista definitiva de permisos, documentos de auditoría, uso de periodo y búsqueda de postulante, estándar de pruebas/CA-80.6, `RegistroDeBitacora` y `EVENTOS_DESTINOS`. | Congelado en este documento; se implementa en los changes `02` al `16` (contratos `17` de verificación). |

**Regla de dependencia:** ningún change de P0-B puede cambiar nombres de eventos, campos obligatorios, rutas, roles o audiencias sin modificar primero este acuerdo y su spec principal `contratos-interareas-areas6-7` (sección 4.3 de `tasks.md` del change de contratos).

---

## 2. Eventos de seguimiento académico y renovación (Área 5 → Área 6)

### 2.1 Sobre, entrega e idempotencia

`src/GestionDeBecas` publica por su outbox (`outbox_mensajes`, despachado cada 15 s por `DespachadorDeOutbox`) usando `SobreDeEvento`:

```json
{
  "eventoId": "22222222-2222-2222-2222-222222222222",
  "tipo": "ReporteAcademicoRecibido",
  "origen": "Ascenso.GestionDeBecas",
  "ocurridoEn": "2027-02-16T14:30:00Z",
  "correlacion": "33333333-3333-3333-3333-333333333333",
  "contenido": {}
}
```

- `eventoId` es la clave de idempotencia; el receptor MUST deduplicar por `eventoId` aunque el emisor reintente.
- El `correlacion` de los eventos de seguimiento es el `becaId`; en renovaciones es el `renovacionId`; en eventos universitarios es el `becaId`.
- Los destinos se resuelven con `EVENTOS_DESTINOS` y variables dedicadas (`GESTION_BECAS_COMUNICACIONES_EVENTOS_URL`, `GESTION_BECAS_REPORTERIA_EVENTOS_URL`, `GESTION_BECAS_PROGRAMAS_EVENTOS_URL`, `GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL`, `GESTION_BECAS_ADMINISTRACION_EVENTOS_URL`). El mapa operativo está en la sección 10.
- Comunicaciones elimina `promedio` antes de persistir o notificar eventos académicos. Reportería sí recibe el promedio y la escala para la proyección de impacto (HU-68).

### 2.2 `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (aperturas)

**Emisor congelado:** **Área 3 · `Ascenso.Programas`**, mediante su outbox y entrega autenticada a `POST http://gestion-de-becas:8080/internos/eventos` con el prefijo existente `PROGRAMAS_GESTION_BECAS_*` (rol `Integracion`, audiencia `gestion-becas-api`). El contrato descarta que las aperture un proceso interno del Área 5 o el calendario del Área 7: Programas es dueño de los plazos del programa (`PlazosDelPrograma` / `ReglasDeRenovacion.VentanaDeSolicitudEnDias`) y del calendario que consume.

#### 2.2.1 `PeriodoDeReporteAbierto`

Contenido exacto que deserializa `GestionDeBecas` (`ProcesarPeriodoDeReporteAbierto`):

```json
{
  "eventoId": "99999999-9999-9999-9999-999999999999",
  "tipo": "PeriodoDeReporteAbierto",
  "origen": "Ascenso.Programas",
  "ocurridoEn": "2027-02-01T12:00:00Z",
  "correlacion": "apertura-2026-2",
  "contenido": {
    "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
    "periodo": "2026-2",
    "fechaLimiteDeEntrega": "2027-02-15",
    "programaId": "66666666-6666-6666-6666-666666666666"
  }
}
```

Reglas congeladas:

- `periodoAcademicoId` es UUID no vacío y `periodo` debe coincidir exactamente con el código `AAAA-N` del calendario del Área 7. Si no coincide, `GestionDeBecas` responde validación (400).
- `fechaLimiteDeEntrega` es una fecha inclusiva `YYYY-MM-DD` en la zona horaria de la Fundación (`America/Caracas`).
- `programaId` puede omitirse o ser `null` para una apertura global. Para plazos distintos por programa se MUST emitir una apertura por programa, cada una con su propio UUID de `eventoId`. Un `programaId` igual a `Guid.Empty` es inválido.
- Al abrir, `GestionDeBecas` crea un `SeguimientoAcademico` por cada beca `Activa`, `Renovada` o `Suspendida` del periodo que aún no lo tenga. Reutilizar el mismo `eventoId` al reintentar; el manejador es idempotente por `eventos_procesados` (`ProcesarPeriodoDeReporteAbierto`). Si el periodo ya fue abierto con otro límite o código, responderá conflicto (409) y no debe reintentarse con el mismo `eventoId` y datos distintos.
- **Condiciones de emisión:** Programas MUST emitir la apertura cuando el plazo de reporte académico del programa quede configurado/vigente para el periodo (fecha límite derivada de `PlazosDelPrograma`) y el calendario confirme el periodo. Si Programas no puede consultar el calendario o falta la fecha límite, MUST NOT emitir una apertura incompleta; deja el trabajo pendiente y reintenta.
- **Fallo de entrega:** outbox con reintentos; el emisor MUST reutilizar `eventoId` en cada reintento. Un 409 por contradicción de datos exige revisión operativa y no se reintenta sin corregir el contenido con un `eventoId` nuevo.

#### 2.2.2 `VentanaDeRenovacionAbierta`

```json
{
  "eventoId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
  "tipo": "VentanaDeRenovacionAbierta",
  "origen": "Ascenso.Programas",
  "ocurridoEn": "2027-01-15T12:00:00Z",
  "correlacion": "ventana-2026-2",
  "contenido": {
    "programaId": "66666666-6666-6666-6666-666666666666",
    "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
    "periodo": "2026-2",
    "desde": "2027-01-15T04:00:00Z",
    "hasta": "2027-02-15T03:59:59Z",
    "version": 1
  }
}
```

Reglas congeladas:

- `programaId`, `periodoAcademicoId` y `periodo` son obligatorios; `periodo` debe coincidir con el calendario. `desde < hasta` y `version > 0`.
- `GestionDeBecas` solo acepta el evento si el claim `azp` del JWT coincide con `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID` (además de la política `Integracion` que acepta roles `Integracion` o `ServicioInterno`). El cliente M2M de Programas hacia Gestión de Becas (`PROGRAMAS_GESTION_BECAS_CLIENT_ID`) MUST configurarse también en `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID`.
- Hay una sola ventana por `(programaId, periodoAcademicoId)`. La inserción/actualización es idempotente por `eventoId` y versionada: una versión mayor reemplaza `desde`, `hasta` y `version`; la misma versión con el mismo `desde`/`hasta` es idempotente; una misma versión con datos distintos, o una versión menor, devuelve conflicto (409) y exige un `eventoId` nuevo solo si la versión aumenta.
- **Condiciones de emisión:** Programas MUST emitirla al abrir la ventana de solicitud del periodo para cada programa con `ReglasDeRenovacion.VentanaDeSolicitudEnDias` vigente y periodo siguiente resoluble en el calendario. Si el calendario o la configuración fallan, MUST NOT emitir datos parciales y reintenta en la siguiente ejecución (Hangfire). La ventana se usa para recordatorios de cierre y para `RenovacionSolicitada` (HU-56/HU-63).
- **Estado actual:** no existe todavía un emisor en `src/Programas`; `GestionDeBecas` ya tiene el manejador, el repositorio y las pruebas de ambos eventos. El change correspondiente del Área 3/5 implementa la emisión.

### 2.3 Payloads exactos de eventos emitidos por Gestión de Becas

Todos los contenidos siguientes son los que produce `TraductorDeEventosDeOutbox` (JSON `camelCase`, enums como texto, `Instante`/`instante` en la zona del evento). Los eventos que llevan `promedio` lo omiten en el envío a Comunicaciones; los demás campos se conservan.

#### 2.3.1 `ReporteAcademicoRecibido` y `ReporteAcademicoTardio`

```json
{
  "becaId": "33333333-3333-3333-3333-333333333333",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "periodo": "2026-2",
  "reporteId": "88888888-8888-8888-8888-888888888888",
  "version": 1,
  "origen": "Becario",
  "promedio": 16.8,
  "escalaMaxima": 20,
  "entregaTardia": false,
  "coordinadorId": "11111111-1111-1111-1111-111111111111",
  "fechaLimiteDeEntrega": "2027-02-15",
  "instante": "2027-02-10T14:30:00Z"
}
```

- `ReporteAcademicoRecibido` se emite por cada versión aceptada del reporte, con `origen` `Becario` o `Universidad`. Si la entrega es tardía, se emite además `ReporteAcademicoTardio` (mismo contenido, distinto `eventoId`, solo en la primera entrega tardía; las correcciones conservan la marca de tardanza original y solo generan el evento de recepción).
- En `ReporteAcademicoTardio` el campo `entregaTardia` es `true`.
- Ruteo observado: `ReporteAcademicoRecibido` se entrega a Comunicaciones (sin `promedio`), a Reportería (con `promedio` y `escalaMaxima`) y a Programas (historial) cuando hay destino configurado; `ReporteAcademicoTardio` se entrega a Comunicaciones (sin `promedio`) y a Programas, pero **el contrato exige** que también se entregue a Reportería en el change de integración correspondiente (hoy el `DespachadorDeOutbox` solo lo envía a Comunicaciones/Programas).

#### 2.3.2 `ReporteAcademicoCertificadoPorUniversidad`

```json
{
  "becaId": "33333333-3333-3333-3333-333333333333",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "universidadId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "periodo": "2026-2",
  "coordinadorId": "11111111-1111-1111-1111-111111111111",
  "instante": "2027-02-16T14:30:00Z",
  "pendientes": [],
  "promedio": 16.8,
  "origen": "Universidad"
}
```

- `pendientes` es un arreglo de nombres de condiciones obligatorias aún no informadas; puede ser vacío.
- `promedio` es opcional/nullable; cuando viene, ya está normalizado por Gestión de Becas a la escala común 0–20 (`HechoUniversitario.Promedio = e.Nota`). El contrato exige que el evento lleve explícitamente la escala o que el receptor asuma 0–20 solo para este tipo certificado; ver §2.6.
- `ReporteAcademicoCertificadoPorUniversidad` se envía a Comunicaciones sin `promedio`. Si `pendientes` está vacío, Gestión de Becas añade en la misma transacción un mensaje de outbox `ProyeccionAcademicaCertificada` que el despachador entrega a Reportería **etiquetado como `ReporteAcademicoRecibido`** (mismo contenido de `HechoUniversitario`, sin `promedio` eliminado). Esta es una discrepancia de contrato que el change de Reportería/Gestión de Becas debe resolver conservando `escalaMaxima` o usando el tipo certificado de forma explícita.
- En Comunicaciones, `ReporteAcademicoCertificadoPorUniversidad` cumple el plazo de reporte académico (CA-63.5), igual que `ReporteAcademicoRecibido`/`ReporteAcademicoTardio`; el plazo no se puede anular ni recordar después de recibido.

#### 2.3.3 `RenovacionSolicitada`

```json
{
  "renovacionId": "cccccccc-cccc-cccc-cccc-cccccccccccc",
  "becaId": "33333333-3333-3333-3333-333333333333",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "periodo": "2026-2",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "coordinadorId": "11111111-1111-1111-1111-111111111111",
  "avisarBecario": true,
  "avisarCoordinador": true,
  "informarADireccion": false,
  "resultadoDeReserva": "ReservaSolicitada",
  "montoSolicitado": 900.0,
  "moneda": "USD",
  "instante": "2027-02-01T15:00:00Z"
}
```

- `resultadoDeReserva` solo toma `"ReservaSolicitada"` (cuando `montoSolicitado` tiene valor) o `"MontoPendienteDeCalcular"` (cuando es nulo; en ese caso `informarADireccion` es `true`). `montoSolicitado` y `moneda` pueden ser `null`.
- `avisarBecario` y `avisarCoordinador` son `true` en el envío actual; Comunicaciones MUST usar `RenovacionSolicitada` para cumplir el plazo `VentanaDeRenovacion` e impedir recordatorios posteriores (escenario "Renovación ya solicitada").
- Ruteo actual: se envía a Comunicaciones (rama explícita del despachador) y su `RegistroDeBitacora` a Reportería.

#### 2.3.4 `RenovacionAprobada`

```json
{
  "renovacionId": "cccccccc-cccc-cccc-cccc-cccccccccccc",
  "becaId": "33333333-3333-3333-3333-333333333333",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "periodo": "2026-2",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "instante": "2027-02-05T15:00:00Z"
}
```

#### 2.3.5 `ReservaDePresupuestoRechazada`

```json
{
  "becaId": "33333333-3333-3333-3333-333333333333",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "renovacionId": "cccccccc-cccc-cccc-cccc-cccccccccccc",
  "operacionId": "cccccccc-cccc-cccc-cccc-cccccccccccc",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "periodo": "2026-2",
  "coordinadorId": "11111111-1111-1111-1111-111111111111",
  "reservaId": "dddddddd-dddd-dddd-dddd-dddddddddddd",
  "monto": 900.0,
  "moneda": "USD",
  "avisarCoordinador": true,
  "motivo": "PresupuestoInsuficiente",
  "instante": "2027-02-02T15:00:00Z"
}
```

- `reservaId` y `monto`/`moneda` pueden ser `null` si la solicitud no llegó a reservar; `motivo` es `"PresupuestoInsuficiente"` en este evento. `renovacionId` y `operacionId` comparten el id de la solicitud de renovación.
- Ruteo actual: Comunicaciones (rama explícita) y `RegistroDeBitacora` a Reportería.

#### 2.3.6 `BecaRevocada`

```json
{
  "becaId": "33333333-3333-3333-3333-333333333333",
  "suspensionId": "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "estadoAnterior": "Activa",
  "causa": "InformacionFalsa",
  "motivo": "Información falsa comprobada",
  "versionDeEstado": 5,
  "versionFinancieraAnterior": 4,
  "instante": "2027-02-06T15:00:00Z"
}
```

- `suspensionId` puede ser `null` en revocación directa sin suspensión; `estadoAnterior` toma valores del enum `EstadoBeca` (`Otorgada`, `Activa`, `Renovada`, `Suspendida`); `causa` toma `RetiroDeLaUniversidad`, `InformacionFalsa`, `IncumplimientoGrave`, `CompromisoNoEntregado` u `Otra`.
- Comunicaciones MUST notificar al becario (motivo), a la Dirección (causa) y al Administrador financiero (aviso legal de cese de pagos), y anular los plazos del becario (HU-63). Reportería proyecta el estado `Revocada` y su fecha de finalización.

#### 2.3.7 `BecaReactivada`

```json
{
  "becaId": "33333333-3333-3333-3333-333333333333",
  "suspensionId": "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "programaId": "66666666-6666-6666-6666-666666666666",
  "periodoVigente": "2027-1",
  "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
  "versionDeEstado": 6,
  "versionFinancieraAnterior": 5,
  "instante": "2027-02-07T15:00:00Z"
}
```

- Comunicaciones notifica al becario la reactivación y el periodo vigente; Desembolsos consume el evento para reanudar pagos; Reportería vuelve a proyectar estado `Activa`.

### 2.4 Ruteo actual de los eventos del Área 5 en el outbox

| Evento | Comunicaciones | Reportería | Programas | Otros |
|---|---|---|---|---|
| `ReporteAcademicoRecibido` | Sí, sin `promedio` | Sí, con `promedio` y `escalaMaxima` | Sí, si hay destino | — |
| `ReporteAcademicoTardio` | Sí, sin `promedio` | **No actualmente (pendiente del contrato)** | Sí, si hay destino | — |
| `ReporteAcademicoCertificadoPorUniversidad` | Sí, sin `promedio` | Solo por `ProyeccionAcademicaCertificada` cuando `pendientes=[]`, reetiquetado como `ReporteAcademicoRecibido` | — | — |
| `RenovacionSolicitada` | Sí | `RegistroDeBitacora` | — | — |
| `RenovacionAprobada` | Sí (rama general de `EVENTOS_DESTINOS`) | Sí (rama general, cuando Reportería es destino) | — | — |
| `ReservaDePresupuestoRechazada` | Sí | `RegistroDeBitacora` | — | — |
| `BecaRevocada` | Sí | Sí (rama general, cuando Reportería es destino) | — | Desembolsos si es destino |
| `BecaReactivada` | Sí | Sí (rama general; también actualiza riesgo/estado) | — | Desembolsos (rama general con JWT) |
| `PeriodoDeReporteAbierto` | — | — | — | Entrada a Gestión de Becas (emisor Programas) |
| `VentanaDeRenovacionAbierta` | — | — | — | Entrada a Gestión de Becas (emisor Programas) |

`ReporteAcademicoNoEntregado`, `ResumenDeReportesAcademicosNoEntregados`, `ConsecuenciaPorReporteNoEntregadoPropuesta`, `ConfiguracionDeReporteAcademicoFaltante` ya se entregan a Comunicaciones (con filtro de vigencia) y `RegistroDeBitacora` a Reportería; no se modifican aquí.

### 2.5 Lo que MUST implementar Comunicaciones y Reportería con estos eventos

- **Comunicaciones · plazos (HU-63):**
  - `PeriodoDeReporteAbierto` → abrir plazo `ReporteAcademico` usando `fechaLimiteDeEntrega` (fecha inclusiva; `programaId` opcional; plazo por beca/periodo).
  - `ReporteAcademicoRecibido`, `ReporteAcademicoTardio` y `ReporteAcademicoCertificadoPorUniversidad` → cumplir el plazo (CA-63.5); si el reporte es tardío, no crear recordatorio posterior.
  - `VentanaDeRenovacionAbierta` → abrir plazo `VentanaDeRenovacion` con `hasta` como cierre.
  - `RenovacionSolicitada` → cumplir el plazo de ventana del becario/programa/periodo para impedir recordatorios posteriores.
  - `BecaRevocada` (y `BecaConcluida` cuando exista) → anular todos los plazos pendientes de la beca/becario.
  - Estado actual: `CatalogoDePlazos` no contiene aún estas entradas; debe agregarlas en el change de Comunicaciones (HU-63).
- **Comunicaciones · notificaciones (HU-62):** el catálogo actual conoce `BecaRevocada` y `BecaReactivada`, pero no tiene plantillas para `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `PeriodoDeReporteAbierto` ni `VentanaDeRenovacionAbierta`. El contrato fija que:
  - `ReporteAcademicoRecibido` confirma al becario (sin `promedio`).
  - `ReporteAcademicoTardio` alerta al coordinador (sin `promedio`).
  - `ReporteAcademicoCertificadoPorUniversidad` confirma al becario (y avisa pendientes si los hay, sin `promedio`).
  - `RenovacionSolicitada` confirma al becario y avisa al coordinador; `RenovacionAprobada` avisa al becario; `ReservaDePresupuestoRechazada` avisa al coordinador con `motivo`; `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` no generan notificación directa (solo plazos), salvo que el catálogo lo requiera en el change de Comunicaciones.
- **Reportería · riesgo y promedio (HU-68, HU-80):** `ReporteAcademicoNoEntregado` enciende `ReporteVencido` y `ReporteAcademicoRecibido` lo apaga (ya implementado); `ReporteAcademicoTardio` no debe apagar/duplicar el estado de forma incorrecta (idempotencia por `eventoId` y `becaId`/`periodo`). El promedio MUST validarse/normalizarse según §2.6 antes de proyectarse.

### 2.6 Regla obligatoria de `escalaMaxima` para promedio académico (HU-68)

El promedio académico NO se puede almacenar ni agregar sin su escala. Regla congelada para `Reporteria` (y para cualquier consumidor del promedio):

1. **Validación de entrada:** `escalaMaxima` MUST ser un número decimal `> 0`; `promedio` MUST ser decimal no nulo y cumplir `0 <= promedio <= escalaMaxima`. Si falta `escalaMaxima`, es `<= 0`, o el promedio está fuera de rango, el evento se considera inválido/incompleto: no se proyecta el promedio y se registra el error para revisión/reintento (no se descarta silenciosamente ni se mezcla con otra escala).
2. **Normalización a escala común 0–20:** `promedioNormalizado = promedio * 20 / escalaMaxima` (base mínima 0, coherente con `Promedio.NormalizarA20` del Área 5). Se conserva además el valor original y su `escalaMaxima` para trazabilidad; para el reporte de impacto se agrega usando el valor normalizado (redondeo a 2 decimales solo al presentar, no en el cálculo).
3. **Eventos certificados por universidad:** `ReporteAcademicoCertificadoPorUniversidad`/`HechoUniversitario` ya trae el promedio normalizado a 0–20 por Gestión de Becas; el contrato exige que el evento lleve explícitamente `escalaMaxima: 20` (o que el receptor documente la regla fija 20 para ese tipo) para evitar que el reetiquetado `ProyeccionAcademicaCertificada → ReporteAcademicoRecibido` pierda la escala. Si un `ReporteAcademicoRecibido` llega sin `escalaMaxima`, el contrato no permite asumir 20 salvo que el emisor/evento sea certificado y lo declare.
4. **Agregación:** un promedio de grupo solo se muestra si hay al menos el umbral de becarios (5 por defecto, `ReporteDeImpacto__Umbral`, CA-68.4) y todos los valores agregados usan la misma escala normalizada; los datos individuales solo se muestran si existe consentimiento `Otorgado` aplicable y el dato `Promedio`/`Nombre` está autorizado (HU-67/68).
5. **Estado actual:** `ProyeccionesDeImpacto` acepta `RendimientoAcademicoRegistrado`, `ReporteAcademicoRecibido` y `ReporteAcademicoValidado`, valida `promedio` en `0..100` y no lee `escalaMaxima`; `PromedioProyectado` no guarda la escala. El change de Reportería debe implementar esta regla y ampliar/ajustar la proyección.

---

## 3. Contactos reales y nombre del becario

### 3.1 Endpoints internos de contacto

Todos los endpoints de esta sección son de uso exclusivamente servicio a servicio (fuera del gateway del portal), con JWT de Keycloak validado en la API, y MUST NOT devolver datos socioeconómicos, documentos, dirección ni credenciales (RD-25).

| Endpoint | Dueño | Consumidor | Respuesta 200 | Errores |
|---|---|---|---|---|
| `GET /internos/usuarios/{usuarioId}/contacto` | Área 7 · Administración | Comunicaciones | `{ usuarioId, nombre, correo, activo, tipo }` | 401/403 JWT; 404 si no existe; 503 si falla la lectura local |
| `GET /internos/personas/{personaId}/contacto` | Área 1 · Postulaciones | Comunicaciones | `{ personaId, cuentaId?, nombre, correo, telefono? }` | 400 id inválido; 401/403; 404 si no hay postulante; 503 si no se puede resolver el nombre en Área 7 |
| `GET /internos/programas/{programaId}/responsables` | Área 3 · Programas | Comunicaciones | `{ programaId, coordinadores: [{ usuarioId, nombre, correo }], direccion?: ... }` | 400; 401/403; 404 si no existe el programa; 503 si no se puede resolver contacto |

Detalle congelado:

- **Área 7 · `GET /internos/usuarios/{usuarioId}/contacto`**: DTO ya implementado `ContactoDelUsuarioDto(usuarioId, nombre, correo, activo, tipo)`. Resuelve usuarios internos y cuentas de postulantes/becarios (para estas últimas `tipo = "Postulante"` y `activo` según estado de cuenta). No incluye permisos ni datos de perfil. La ruta `GET /internos/usuarios/{id}/permisos` conserva su DTO `{ usuarioId, activo, clase, tipo, permisos, alcance, programas }` para el servicio de autorización. Ambas rutas están hoy `[AllowAnonymous]` y el objetivo de seguridad es `PoliticaServicioInterno` (sección 5).
- **Área 1 · `GET /internos/personas/{personaId}/contacto`**: `personaId` es el identificador de persona usado por el Área 1 (`PostulanteId` en el modelo actual; el endpoint existente `/internos/personas/{personaId}/nombre` usa la misma correspondencia). `nombre` se obtiene de la cuenta en Administración (`/internos/usuarios/{cuentaId}/contacto` o caché corta); `correo` y `telefono` salen del perfil del postulante. `cuentaId` puede ser `null` en datos legados; si falta el postulante responder 404. Debe existir además `GET /internos/personas/{personaId}/nombre` → `{ "nombre": "..." }` (ya existe, política `ServicioInterno`, consumido por Desembolsos).
- **Área 3 · `GET /internos/programas/{programaId}/responsables`**: el endpoint actual `/internos/programas/{programaId}/responsable` devuelve `{ nombre, coordinadorId }` donde `nombre` es el nombre del programa (no del coordinador). El contrato fija la ruta plural y la forma con `coordinadores` (al menos el coordinador responsable con `usuarioId`, `nombre` y `correo`) y `direccion?` cuando corresponda. Programas no guarda el correo del coordinador: debe resolverlo contra Área 7 (`/internos/usuarios/{coordinadorId}/contacto`) con el cliente M2M del Área 3 (`PROGRAMAS_ADMINISTRACION_*` o cliente que defina el change); si el contacto no está disponible responde 503 para que Comunicaciones reintente, sin devolver un correo inventado.

### 3.2 Implementación de Comunicaciones

- El `IDirectorioDeDestinatarios` real MUST usar:
  - `Usuario(usuarioId)` / `Rol` con contactos de Área 7 (`GET /internos/usuarios/{id}/contacto`), resolviendo roles internos por los usuarios que correspondan según el contrato de autorización/contacto.
  - `Postulante(personaId)` y `Becario(becarioId)` con `GET /internos/personas/{personaId}/contacto` (el `becarioId` se mapea a `personaId` por la proyección de `BecarioHabilitado`/eventos del Área 3/1).
  - `CoordinadorDe(programaId)` con `GET /internos/programas/{programaId}/responsables`.
  - `Donante` con los datos del evento de Reportería (`ReporteDeImpactoEnviado` trae nombre/correo del donante; el donante es externo y no tiene cuenta).
- El simulador (`DirectorioDeDestinatarios:UsarSimulado`) solo puede usarse en `Development`; fuera de `Development` el servicio MUST usar los adaptadores HTTP con JWT M2M y, ante fallo, dejar el evento en la bandeja para reintento (nunca perder el aviso ni usar datos ficticios). El cliente de eventos que no se pueda entregar por falta de contacto queda registrado para reintento, sin consumir intentos de forma indefinida sin alerta.
- Las llamadas usan `client_credentials` con los clientes `comunicaciones-administracion`, `comunicaciones-postulaciones` y `comunicaciones-programas` (sección 5) y audiencias `administracion-api`, `postulaciones-api` y `programas-api` respectivamente.

### 3.3 `BecarioHabilitado` con `nombre` (Área 3 → Reportería, HU-68)

Payload actual de Programas (`TraductorDeEventosDeIntegracion`):

```json
{
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "postulanteId": "55555555-5555-5555-5555-555555555555",
  "usuarioId": "12345678-1234-1234-1234-123456789012",
  "ofertaId": "99999999-9999-9999-9999-999999999999",
  "actorId": "11111111-1111-1111-1111-111111111111",
  "actorRol": "Postulante"
}
```

Contrato congelado: Programas MUST agregar el campo opcional `nombre` (nombre real del becario, texto no vacío cuando se conozca) al contenido de `BecarioHabilitado` que recibe Reportería:

```json
{
  "becarioId": "44444444-4444-4444-4444-444444444444",
  "postulanteId": "55555555-5555-5555-5555-555555555555",
  "usuarioId": "12345678-1234-1234-1234-123456789012",
  "ofertaId": "99999999-9999-9999-9999-999999999999",
  "nombre": "María Fernanda Rojas",
  "actorId": "11111111-1111-1111-1111-111111111111",
  "actorRol": "Postulante"
}
```

- El campo es retrocompatible: Administración lo ignora al asignar el rol `Becario`; Comunicaciones lo ignora; Reportería lo guarda en `BecarioProyectado.Nombre` (ya acepta `nombre` o `nombreCompleto` como respaldo, pero el nombre canónico es `nombre`).
- **Regla de privacidad (HU-67/HU-68, RD-25):** el nombre recibido solo puede mostrarse en la sección individual del reporte de impacto si existe un consentimiento de presentación `Otorgado` para esa beca que incluya el dato `Nombre` y aplique a la fecha de corte; en reportes agregados nunca se muestra un nombre individual. El evento MUST NOT llevar `identificacion`, correo del becario, ingreso, composición familiar ni documentos.
- **Estado actual:** Programas no envía `nombre` todavía (discrepancia registrada en la sección 11). El change del Área 3/Reportería lo agrega y proyecta.

---

## 4. Propagación de `identificacion` hacia Keycloak (Área 1 → Área 7)

### 4.1 Evento `PerfilDePostulanteActualizado`

`Ascenso.Postulaciones` MUST emitir `PerfilDePostulanteActualizado` al **registrar** el perfil (`POST /perfil`, `RegistrarPerfilCommandHandler`) y al **actualizarlo** (`PUT /perfil`, `ActualizarPerfilCommandHandler`), a través de su outbox transaccional, con el contenido mínimo:

```json
{
  "cuentaId": "12345678-1234-1234-1234-123456789012",
  "personaId": "55555555-5555-5555-5555-555555555555",
  "identificacion": "V-12345678",
  "ocurridoEn": "2026-12-20T15:00:00Z"
}
```

Reglas congeladas:

- `cuentaId` es el `sub` de Keycloak del usuario (cadena UUID); `personaId` es el `PostulanteId` del Área 1; `identificacion` es el texto normalizado `{Tipo}-{NumeroNormalizado}` (por ejemplo `V-12345678`, `E-...`, `P-...`, tal como lo produce `Identificacion.ToString()`).
- El evento puede conservar campos adicionales compatibles (`postulanteId`, `camposCambiados`, `eventoId`, `ocurridoEn`) y MUST llevar `eventoId` único para idempotencia. Los campos adicionales deben seguir sin exponer ingreso familiar, composición familiar ni dirección (RD-25).
- En el alta y en la actualización debe llegar siempre el valor vigente de `identificacion`; si se conserva `PerfilDePostulanteRegistrado` para el alta, Administración MUST consumir también ese evento o Postulaciones MUST emitir `PerfilDePostulanteActualizado` en ambos casos. El contrato exige una de estas dos opciones y deja `PerfilDePostulanteActualizado` como nombre canónico del contrato.
- El sobre del evento debe ser el sobre común del proyecto (`{ eventoId, tipo, origen, ocurridoEn, correlacion, contenido }`) o el sobre legado de Postulaciones (`{ eventoId, nombre, version, origen, ocurridoEn, actor, programaId, personaId, datos }`) aceptado por Comunicaciones y Reportería. Administración MUST aceptar el formato elegido (hoy su `EventosInternosController.SobreRecibido` solo lee `tipo` y `contenido`; el change debe admitir `nombre`/`datos` o Postulaciones debe emitir el sobre común).

### 4.2 Consumo y efecto en Keycloak (Área 7)

`Ascenso.Administracion` MUST:

1. Recibir el evento en su inbox (`eventos_recibidos`) y deduplicar por `eventoId` (entrega al menos una vez; un reenvío con el mismo `eventoId` no debe volver a escribir en Keycloak).
2. Identificar la cuenta de Keycloak por `cuentaId` (mismo UUID que el `sub` del usuario; el agregado `Cuenta` de HU-73 usa ese mismo identificador).
3. Actualizar el atributo de usuario `identificacion` en Keycloak con `ProveedorDeIdentidadKeycloak.EstablecerAtributoAsync(new UsuarioId(cuentaId), "identificacion", identificacion, ct)`, preservando todos los atributos existentes (en particular `becarioId`, `programas` y flags de segundo factor) y enviando el valor en el arreglo de atributos de Keycloak.
4. Ser idempotente y tolerante a carreras: si el evento llega antes de que la cuenta exista o Keycloak no está disponible, el manejador devuelve error y el inbox lo reintenta (no se descarta); cuando la cuenta existe, deja el atributo aplicado.
5. No propagar `identificacion` a ningún evento de notificación ni registro de bitácora en claro más allá de lo permitido por RD-25; el dato queda en Keycloak y en la respuesta del perfil propio del postulante.

El realm `ascenso` ya define el mapper `oidc-usermodel-attribute-mapper` con `user.attribute = identificacion`, `claim.name = identificacion` en `access_token`, `id_token` y `userinfo` del cliente `ascenso-web`; no se requieren cambios de realm para que el siguiente JWT del usuario incluya el valor. **Resultado esperado (HU-40/41):** Desembolsos lee `UsuarioActual.Identificacion` no vacío desde el JWT y deja de marcar como cuenta de tercero a una cuenta propia del becario; el JWT debe emitirse de nuevo tras la actualización (no se invalida la sesión existente).

**Estado actual (discrepancia):** los eventos de dominio `PerfilDePostulanteRegistrado` y `PerfilDePostulanteActualizado` solo llevan `EventoId`, `PostulanteId`, `CuentaId`, `CamposCambiados` y `OcurridoEn`; no llevan el valor `identificacion` (solo el nombre del campo en `CamposCambiados`). El repositorio serializa el evento con `JsonSerializer.Serialize(evento, evento.GetType())` (PascalCase) bajo `datos`, y Administración aún no tiene manejador para este evento. El change del Área 1/7 debe ampliar el payload y agregar el consumo.

---

## 5. Clientes M2M de Keycloak, política de rutas `/internos/*` y transición de OTP

### 5.1 Requisitos de todos los clientes M2M

Cada cliente de la tabla de §5.2 MUST definirse en `deploy/keycloak/realm-ascenso.json` (o aprovisionarse en el entorno) con:

```json
{
  "clientId": "<nombre-del-cliente>",
  "publicClient": false,
  "protocol": "openid-connect",
  "clientAuthenticatorType": "client-secret",
  "standardFlowEnabled": false,
  "directAccessGrantsEnabled": false,
  "serviceAccountsEnabled": true,
  "fullScopeAllowed": true,
  "defaultClientScopes": ["roles", "basic"],
  "protocolMappers": [
    {
      "name": "audiencia <servicio>-api",
      "protocol": "openid-connect",
      "protocolMapper": "oidc-audience-mapper",
      "consentRequired": false,
      "config": {
        "included.custom.audience": "<servicio>-api",
        "access.token.claim": "true",
        "id.token.claim": "false",
        "introspection.token.claim": "true"
      }
    }
  ]
}
```

- Cada cliente tiene su usuario de servicio `service-account-<clientId>` con el rol de realm indicado (o los indicados) en la tabla.
- Los secretos se generan en cada entorno (`client_credentials`) y nunca se escriben en el realm versionado, en el código, en el compose ni en la documentación; en `.env.example` solo aparecen los nombres con valor vacío.
- Los servicios validan en cada endpoint el JWT de Keycloak: firma, emisor válido (interno y público cuando aplique), audiencia del servicio, rol de realm requerido y, cuando corresponda, `azp` autorizado. La política común de servicio interno se llama `PoliticaServicioInterno` (política `ServicioInterno` en Administración, Comunicaciones y Reportería) y acepta los roles `Integracion` o `ServicioInterno`, salvo que una ruta exija un rol más estricto (por ejemplo Postulaciones exige `ServicioInterno`).

### 5.2 Catálogo de clientes M2M

| Cliente | Consumidor → dueño / uso | Rol de realm | Audiencia(s) | Variables en `.env.example` (vacías) | Estado / acción |
|---|---|---|---|---|---|
| `desembolsos-programas` | Desembolsos → Programas: presupuesto, datos bancarios de universidad, eventos autenticados | `Integracion` | `programas-api` | `DESEMBOLSOS_PROGRAMAS_CLIENT_ID=`, `DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET=` | Existe en `.env.example`/compose; crear cliente en realm |
| `desembolsos-seguimiento` | Desembolsos → Gestión de Becas: estado de beca y eventos | `Integracion` | `gestion-becas-api`, `seguimiento-api` | `DESEMBOLSOS_SEGUIMIENTO_CLIENT_ID=`, `DESEMBOLSOS_SEGUIMIENTO_CLIENT_SECRET=` | Existe en `.env.example`/compose; crear cliente en realm |
| `revisiones-programas` | Desembolsos → Programas: avisos de revisión de suspensión | `Integracion` | `programas-api` | `REVISIONES_PROGRAMAS_CLIENT_ID=`, `REVISIONES_PROGRAMAS_CLIENT_SECRET=` | Existe en `.env.example`/compose; crear cliente en realm |
| `revisiones-gestion-becas` | Desembolsos → Gestión de Becas: avisos de revisión | `Integracion` | `gestion-becas-api` | `REVISIONES_GESTION_BECAS_CLIENT_ID=`, `REVISIONES_GESTION_BECAS_CLIENT_SECRET=` | Existe en `.env.example`/compose; crear cliente en realm |
| `revisiones-postulaciones` | Desembolsos → Postulaciones: `GET /internos/personas/{personaId}/nombre` | `ServicioInterno` | `postulaciones-api` | `REVISIONES_POSTULACIONES_CLIENT_ID=`, `REVISIONES_POSTULACIONES_CLIENT_SECRET=` | Existe en `.env.example`/compose; crear cliente en realm (rol `ServicioInterno`) |
| `gestion-becas-desembolsos` | Gestión de Becas → Desembolsos: `POST /internos/eventos` | `Integracion` | `desembolsos-api` | `GESTION_BECAS_DESEMBOLSOS_CLIENT_ID=`, `GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET=` | Ya existe en realm; corregir `defaultClientScopes:["roles","basic"]`, `clientAuthenticatorType:"client-secret"` y `fullScopeAllowed:true` |
| `comunicaciones-administracion` | Comunicaciones → Administración: contacto de usuarios, autorización, eventos internos | `ServicioInterno` (la política acepta `Integracion`/`ServicioInterno`) | `administracion-api` | `COMUNICACIONES_ADMINISTRACION_CLIENT_ID=`, `COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET=` | Nuevo |
| `comunicaciones-postulaciones` | Comunicaciones → Postulaciones: `GET /internos/personas/{personaId}/contacto` | `ServicioInterno` | `postulaciones-api` | `COMUNICACIONES_POSTULACIONES_CLIENT_ID=`, `COMUNICACIONES_POSTULACIONES_CLIENT_SECRET=` | Nuevo |
| `comunicaciones-programas` | Comunicaciones → Programas: `GET /internos/programas/{programaId}/responsables` | `Integracion` | `programas-api` | `COMUNICACIONES_PROGRAMAS_CLIENT_ID=`, `COMUNICACIONES_PROGRAMAS_CLIENT_SECRET=` | Nuevo |
| `reporteria-administracion` | Reportería → Administración: `/internos/autorizacion/*`, calendario | `ServicioInterno` (la política acepta `Integracion`/`ServicioInterno`) | `administracion-api` | `REPORTERIA_ADMINISTRACION_CLIENT_ID=`, `REPORTERIA_ADMINISTRACION_CLIENT_SECRET=` | Nuevo |
| `reporteria-auditoria` | Reportería → Evaluación, Programas y Desembolsos: `/internos/auditoria/documentos/{documentoId}` | `Integracion` | `evaluacion-api`, `programas-api`, `desembolsos-api` | `REPORTERIA_AUDITORIA_CLIENT_ID=`, `REPORTERIA_AUDITORIA_CLIENT_SECRET=` + `AREA2_EVALUACION_URL=`, `AREA3_PROGRAMAS_URL=`, `AREA4_DESEMBOLSOS_URL=` | Nuevo; un mapper de audiencia por servicio |
| `administracion-calendario` | Administración → Postulaciones, Programas y Gestión de Becas: `GET /internos/periodos/{codigo}/en-uso` (CA-78.6) | `Integracion` y `ServicioInterno` | `postulaciones-api`, `programas-api`, `gestion-becas-api` | `ADMINISTRACION_CALENDARIO_CLIENT_ID=`, `ADMINISTRACION_CALENDARIO_CLIENT_SECRET=` + `AREA1_POSTULACIONES_URL=`, `AREA3_PROGRAMAS_URL=`, `AREA5_GESTION_BECAS_URL=` | Nuevo; un mapper de audiencia por servicio |
| `desembolsos-identidad` | Desembolsos → Administración: `/api/identidad/otp/emitir` y `/validar` (HU-41/HU-43/HU-48) | `Integracion` | `administracion-api` | `DESEMBOLSOS_IDENTIDAD_CLIENT_ID=`, `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET=` | Nuevo; consumidor del OTP compartido (§5.4) |
| `gestion-becas-identidad` | Gestión de Becas → Administración: `/api/identidad/otp/emitir` y `/validar` (HU-48/HU-55/HU-56) | `Integracion` | `administracion-api` | `GESTION_BECAS_IDENTIDAD_CLIENT_ID=`, `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET=` | Nuevo; consumidor del OTP compartido (§5.4) |

Clientes existentes que se mantienen y que el acuerdo referencia:

- `programas-gestion-becas` (prefijo `PROGRAMAS_GESTION_BECAS_*`): Programas → Gestión de Becas para `OfertaAceptada`, `CompromisoAprobado` y, según §2.2, `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`. Debe existir en el realm con rol `Integracion` y audiencia `gestion-becas-api`; `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID` se configura con su `client_id` (no es un secreto).
- `programas-administracion` (`PROGRAMAS_ADMINISTRACION_*`, p. ej. `BecarioHabilitado` autenticado), `programas-comunicaciones` (`PROGRAMAS_COMUNICACIONES_*`), `evaluacion-programas`, `evaluacion-postulaciones`, `programas-evaluacion`, `gestion-becas-programas`, `gestion-becas-administracion` y `administracion-admin` (servicio de administración de Keycloak, con `realm-management`): conservan su configuración actual; cualquier alta pendiente sigue el mismo patrón de §5.1.

Variables nuevas que se agregarán vacías a `.env.example` en el change de infraestructura/Keycloak (listado de nombres, sin valores):

```dotenv
# Clientes M2M de las Áreas 6 y 7 (los secretos se generan en cada entorno)
COMUNICACIONES_ADMINISTRACION_CLIENT_ID=
COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET=
COMUNICACIONES_POSTULACIONES_CLIENT_ID=
COMUNICACIONES_POSTULACIONES_CLIENT_SECRET=
COMUNICACIONES_PROGRAMAS_CLIENT_ID=
COMUNICACIONES_PROGRAMAS_CLIENT_SECRET=
REPORTERIA_ADMINISTRACION_CLIENT_ID=
REPORTERIA_ADMINISTRACION_CLIENT_SECRET=
REPORTERIA_AUDITORIA_CLIENT_ID=
REPORTERIA_AUDITORIA_CLIENT_SECRET=
DESEMBOLSOS_IDENTIDAD_CLIENT_ID=
DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET=
GESTION_BECAS_IDENTIDAD_CLIENT_ID=
GESTION_BECAS_IDENTIDAD_CLIENT_SECRET=
ADMINISTRACION_CALENDARIO_CLIENT_ID=
ADMINISTRACION_CALENDARIO_CLIENT_SECRET=

# URLs base de los recursos internos consumidos
COMUNICACIONES_ADMINISTRACION_URL=
COMUNICACIONES_POSTULACIONES_URL=
COMUNICACIONES_PROGRAMAS_URL=
AREA1_POSTULACIONES_URL=
AREA2_EVALUACION_URL=
AREA4_DESEMBOLSOS_URL=
AREA5_GESTION_BECAS_URL=
```

`GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID` ya existe en `.env.example` como variable sin secreto; en Compose/entorno debe valer el `client_id` de `programas-gestion-becas` (`PROGRAMAS_GESTION_BECAS_CLIENT_ID`).

### 5.3 Política de autenticación en rutas `/internos/*`

| Ruta | Dueño | Consumidor(es) | Estado actual verificado | Política objetivo y audiencia |
|---|---|---|---|---|
| `POST /internos/eventos` | Todos los servicios | Publicadores de eventos | Gestión de Becas: política `Integracion` (acepta `Integracion`/`ServicioInterno`); Programas: `IntegracionDeEventos` (`Integracion` o `Direccion`+2FA); Desembolsos: `Integracion`; Evaluación: `IntegracionDeEventos` (`Integracion` o `Coordinador`+2FA); Comunicaciones, Reportería y Administración: `[AllowAnonymous]` | Mantener las políticas ya estrictas; en Comunicaciones/Reportería/Administración pasar a `PoliticaServicioInterno` cuando los publicadores envíen su M2M (en el marco de los changes 02–16). Audiencia: `gestion-becas-api`, `programas-api`, `desembolsos-api`, `evaluacion-api`, `comunicaciones-api`, `reporteria-api`, `administracion-api` según destino |
| `GET /internos/usuarios/{id}/contacto` | Administración (7) | Comunicaciones | `[AllowAnonymous]` | `PoliticaServicioInterno` (`Integracion`/`ServicioInterno`); audiencia `administracion-api`; cliente `comunicaciones-administracion` |
| `GET /internos/usuarios/{id}/permisos` | Administración (7) | Servicios de autorización / otros | `[AllowAnonymous]` | `PoliticaServicioInterno`; audiencia `administracion-api` |
| `GET /internos/autorizacion/contexto/{usuarioId}`, `POST /internos/autorizacion/decidir`, `POST /internos/autorizacion/accesos-denegados` | Administración (7) | Áreas 1–6 (Comunicaciones, Reportería, etc.) | `[AllowAnonymous]` | `PoliticaServicioInterno`; audiencia `administracion-api`; clientes `comunicaciones-administracion`, `reporteria-administracion` y los que definan los demás changes |
| `POST /api/identidad/otp/emitir` y `/validar` | Administración (7) | Desembolsos (4), Gestión de Becas (5) | `[AllowAnonymous]` | Transición obligatoria §5.4: al final `PoliticaServicioInterno`; rol `Integracion`; audiencia `administracion-api`; clientes `desembolsos-identidad` y `gestion-becas-identidad` |
| `GET /api/conflictos-de-interes?declaranteId=&postulanteId=` | Administración (7) | Evaluación (2) | `[AllowAnonymous]` | Mantener contrato de respuesta `{ tieneConflicto }`; pasar a `PoliticaServicioInterno` cuando Evaluación envíe su M2M (`evaluacion-programas`/cliente que corresponda), audiencia `administracion-api` |
| `GET /internos/personas/{personaId}/nombre` | Postulaciones (1) | Desembolsos (`revisiones-postulaciones`) | `[Authorize(Policy = ServicioInterno)]` (rol `ServicioInterno` únicamente) | Mantener; audiencia `postulaciones-api`; corregir `ValidIssuers` a emisor interno + público |
| `GET /internos/personas/{personaId}/contacto` | Postulaciones (1) | Comunicaciones | No existe | `ServicioInterno` (rol `ServicioInterno`); audiencia `postulaciones-api`; cliente `comunicaciones-postulaciones` |
| `GET /internos/postulantes/buscar?termino=&programaId=` | Postulaciones (1) | Administración / portal vía BFF | No existe | `ServicioInterno` (rol `ServicioInterno`) **o** personal con `DeclararConflictoDeInteres` + 2FA (`amr=otp`); audiencia `postulaciones-api`; ver §8.2 |
| `GET /internos/programas/{programaId}/responsables` | Programas (3) | Comunicaciones | No existe (sí `/responsable` singular con política `Integracion`) | `Integracion` (rol `Integracion`); audiencia `programas-api`; cliente `comunicaciones-programas` |
| `GET /internos/auditoria/documentos/{documentoId}` | Evaluación, Programas y Desembolsos (2, 3, 4) | Reportería | No existe | `Integracion` (rol `Integracion`); audiencia de cada servicio (`evaluacion-api`, `programas-api`, `desembolsos-api`); cliente `reporteria-auditoria` |
| `GET /internos/periodos/{codigo}/en-uso` | Postulaciones, Programas y Gestión de Becas (1, 3, 5) | Administración | No existe | `Integracion` / `ServicioInterno` según dueño (Área 1 acepta rol `ServicioInterno`; Áreas 3 y 5 aceptan `Integracion`/`ServicioInterno`); audiencias `postulaciones-api`, `programas-api`, `gestion-becas-api`; cliente `administracion-calendario` |
| `/api/calendario/periodo-actual`, `/api/calendario/periodos*` | Administración (7) | Todas las áreas | `[AllowAnonymous]` (son datos no sensibles) | Se mantiene anónimo por ahora; si el equipo decide protegerlo, usar `PoliticaServicioInterno` con `administracion-calendario` y los clientes existentes, sin romper consumidores |

Reglas de error y seguridad para todas las rutas internas:

- Sin JWT, token vencido, emisor no aceptado o audiencia distinta → `401 Unauthorized`; rol ausente, `azp` no autorizado o alcance denegado → `403 Forbidden` con respuesta uniforme (no revelar existencia del dato; `ServicioDeAutorizacion` usa "No tiene permiso para esta operación.").
- Validación de entrada → `400 Bad Request`; recurso inexistente → `404`; conflicto de estado/concurrencia o versión → `409`; regla de negocio/no procesable → `422`; cupo/OTP → `429`; dependencia caída o timeout → `503`.
- El formato de error puede ser `ProblemDetails` (`title = código`, `detail = mensaje`, `status`) en Administración/Gestión de Becas/Programas, o `{ codigo, mensaje, errores }` en Postulaciones; los consumidores MUST tolerar ambos y no interpretar el texto para decisiones de negocio.
- Las rutas internas no se publican en el gateway del portal; `Postulaciones` debe corregir `ValidIssuer` singular por `ValidIssuers` con `emisorInterno = {KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}` y `emisorPublico = POSTULACIONES_KEYCLOAK_ISSUER` (como ya hacen Administración, Programas, Desembolsos y Gestión de Becas). Comunicaciones y Reportería deben admitir el emisor público cuando difiera del interno (`KEYCLOAK_URL`) mediante `ValidIssuers` o la metadata configurada, y documentar el emisor usado en Compose.

### 5.4 Transición segura de `/api/identidad/otp/*` para Desembolsos y Gestión de Becas

El OTP de operaciones sensibles vive en Administración (Área 7) y es compartido por **Área 4 · Desembolsos** (HU-41, HU-43, HU-48) y **Área 5 · Gestión de Becas** (HU-48, HU-55, HU-56 y operaciones sensibles que lo requieran). Hoy ambos consumidores llaman sin token (`ServicioOtpIdentidad` en `src/Desembolsos/.../Seguridad/ServicioOtpIdentidad.cs` y `src/GestionDeBecas/.../Seguridad/ServicioOtpIdentidad.cs`) y Administración responde `[AllowAnonymous]`. El cierre de la ruta MUST seguir este orden estricto, sin saltarse pasos:

1. **Change `03` (clientes M2M, sin cerrar la ruta):** crear en Keycloak `desembolsos-identidad` y `gestion-becas-identidad` con rol `Integracion`, audiencia `administracion-api`, `defaultClientScopes: ["roles","basic"]`, `clientAuthenticatorType: "client-secret"`, `fullScopeAllowed: true`; agregar las variables vacías de §5.2 a `.env.example`. `/api/identidad/otp/*` sigue `[AllowAnonymous]`.
2. **Changes `13` y `14` (consumidores, antes de exigir):**
   - Change `13`: Desembolsos solicita token `client_credentials` con `DESEMBOLSOS_IDENTIDAD_CLIENT_ID/SECRET` al endpoint de token de Keycloak y envía `Authorization: Bearer` en `POST /api/identidad/otp/emitir` y `/validar` (reutilizando caché de token con renovación antes de vencer). Mantiene `IDENTIDAD_URL` como base (Compose: `http://administracion:8080`). No reintenta automáticamente `emitir` ni `validar` (no son idempotentes y `validar` consume intentos). `IDENTIDAD_SIMULADO` sigue solo en Development.
   - Change `14`: Gestión de Becas hace lo mismo con `GESTION_BECAS_IDENTIDAD_CLIENT_ID/SECRET`.
   - Ambos consumidores pueden desplegarse mientras Administración aún ignora el token (compatibilidad hacia atrás); ante 401/403 deben tratarlo como dependencia no disponible controlada, no como OTP incorrecto.
3. **Change `15` (Administración, solo después de que ambos consumidores estén desplegados):** reemplazar `[AllowAnonymous]` de `CodigosDeVerificacionController` por `[Authorize(Policy = PoliticaServicioInterno)]` (roles `Integracion`/`ServicioInterno`), exigir JWT M2M en `/api/identidad/otp/emitir` y `/api/identidad/otp/validar`, opcionalmente restringir `azp` a `desembolsos-identidad` y `gestion-becas-identidad`, y documentar que las rutas siguen fuera del gateway. Solo este cambio puede endurecer la autorización; nunca antes de `13` y `14`.

Contrato HTTP vigente que se conserva en toda la transición:

- `POST /api/identidad/otp/emitir` — cuerpo `{ "actorId": "uuid", "operacion": "texto hasta 100 caracteres", "huella": "texto hasta 200 caracteres" }` → `200 { "venceEn": "2026-12-20T15:05:00Z" }` (código de 6 dígitos, vigente 5 minutos; se envía por correo al titular; se reemplaza el código anterior de la misma operación/huella; máximo 5 emisiones por actor cada 15 minutos).
- `POST /api/identidad/otp/validar` — cuerpo `{ "actorId": "uuid", "operacion": "texto", "huella": "texto", "codigo": "123456" }` → `200 { "validadoEn": "2026-12-20T15:04:00Z" }`; errores `422 { "codigo": "Otp.Incorrecto|Otp.Vencido|Otp.IntentosAgotados|Otp.YaUsado|Otp.NoSolicitado|Otp.SinCorreo", "mensaje": "...", "intentosRestantes": 2|null }`; `429 { "codigo": "Otp.DemasiadasSolicitudes", ... }`; `400` datos incompletos (`Validacion.Datos` u otro código de validación); `503` si no se puede consultar la cuenta o enviar el correo.
- El campo `operacion` es el propósito de negocio (por ejemplo, el que usan los adaptadores de Desembolsos/Gestión de Becas) y `huella` liga la operación a los datos concretos; nunca se registran el código en claro ni la huella completa en bitácora/eventos.

### 5.5 Estado actual de Keycloak y clientes

Verificado en `deploy/keycloak/realm-ascenso.json`: existen `ascenso-web`, `gestion-becas-desembolsos`, `administracion-admin`, `evaluacion-programas`, `evaluacion-postulaciones`, `programas-evaluacion`, `gestion-becas-programas` y usuarios de servicio asociados. `gestion-becas-desembolsos` no tiene `defaultClientScopes`, `clientAuthenticatorType` ni `fullScopeAllowed`; no existen todavía los clientes nuevos `desembolsos-*`, `revisiones-*`, `comunicaciones-*`, `reporteria-*`, `administracion-calendario`, `desembolsos-identidad` ni `gestion-becas-identidad`. El realm no contiene secretos.

---

## 6. Lista definitiva de permisos del personal (D-A7-08) y pares incompatibles (RD-24)

Esta sección es la lista **definitiva y congelada** (D-A7-08), alineada al 100 % con `src/Administracion/Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs` (constantes de `Permisos`, constantes de `TipoDeUsuario` y `CatalogoDeIncompatibilidades.Pares`). No quedan permisos "en propuesta" para las Áreas 1–5.

### 6.1 Catálogo fijo de 39 permisos

| Grupo | Permiso | Tipo(s) base que lo tienen |
|---|---|---|
| Área 1 | `VerificarPostulaciones`, `AnularResultadoNoElegible`, `PublicarConvocatorias` | `Coordinador` |
| Área 2 | `ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite` | `Coordinador` |
| Área 2 | `EvaluarPostulaciones` | `MiembroDelComite` |
| Área 3 | `RegistrarProgramas`, `AprobarProgramas`, `RegistrarDonantesYAportes`, `RegistrarConvenios` | `Direccion` |
| Área 3 | `ConfigurarProgramas`, `EmitirOfertas`, `RevisarCompromisos` | `Coordinador` |
| Área 4 | `ProgramarDesembolsos`, `ConfirmarDesembolsos`, `RegistrarIncidenciasDeDesembolso`, `ModificarDatosDePago` | `AdministradorFinanciero` |
| Área 4 | `SuspenderBecas`, `RevocarBecas` | `Coordinador` |
| Área 5 | `EvaluarPermanencia`, `EvaluarRenovaciones`, `EvaluarPausas` | `Coordinador` |
| Área 6 | `ResponderConsultas` | `Coordinador`, `AdministradorFinanciero` (solo derivadas) |
| Área 6 | `ConfigurarComunicacionesDelPrograma` | `Coordinador`, `Direccion` |
| Área 6 | `GenerarReporteDeImpacto`, `VerConsolidadoInstitucional` | `Direccion` |
| Área 6 | `ConsultarBitacora` | `Direccion`, `Coordinador` (con su alcance) |
| Área 6 | `ExportarParaAuditoria`, `ExportarReportes` | `AdministradorFinanciero`, `Direccion` |
| Área 7 | `GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario` | `Direccion` |
| Área 7 | `VerPanelDeIndicadores` | `Direccion` |
| Área 7 | `VerDatosSocioeconomicos` | `Coordinador`, `MiembroDelComite` (solo asignadas) |
| Área 7 | `DeclararConflictoDeInteres` | `Coordinador`, `Direccion` |

Conjuntos base exactos (semilla de base y pruebas):

- **`Coordinador`** (código `Coordinador`, nombre "Coordinador de programa", rol de realm `Coordinador`): `VerificarPostulaciones`, `AnularResultadoNoElegible`, `PublicarConvocatorias`, `ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite`, `ConfigurarProgramas`, `EmitirOfertas`, `RevisarCompromisos`, `SuspenderBecas`, `RevocarBecas`, `EvaluarPermanencia`, `EvaluarRenovaciones`, `EvaluarPausas`, `ResponderConsultas`, `ConfigurarComunicacionesDelPrograma`, `ConsultarBitacora`, `VerDatosSocioeconomicos`, `DeclararConflictoDeInteres`.
- **`MiembroDelComite`** (nombre "Miembro del comité evaluador"): `EvaluarPostulaciones`, `VerDatosSocioeconomicos`.
- **`AdministradorFinanciero`** (nombre "Administrador financiero"): `ProgramarDesembolsos`, `ConfirmarDesembolsos`, `RegistrarIncidenciasDeDesembolso`, `ModificarDatosDePago`, `ResponderConsultas`, `ExportarParaAuditoria`, `ExportarReportes`.
- **`Direccion`** (nombre "Dirección"): `RegistrarProgramas`, `AprobarProgramas`, `RegistrarDonantesYAportes`, `RegistrarConvenios`, `ConfigurarComunicacionesDelPrograma`, `GenerarReporteDeImpacto`, `VerConsolidadoInstitucional`, `ConsultarBitacora`, `ExportarParaAuditoria`, `ExportarReportes`, `GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario`, `VerPanelDeIndicadores`, `DeclararConflictoDeInteres`.

Reglas de tipos y roles:

- Los cuatro tipos base son `EsBase = true` y no se eliminan; los tipos creados por la Dirección usan el rol de realm `PersonalInterno` (`TipoDeUsuario.RolPersonalInterno = "PersonalInterno"`), nunca un rol nuevo por tipo. Los tipos externos fijos son `Postulante`, `Becario` (el código incluye además `BecarioA` en `RolesExternos` por compatibilidad); no son tipos editables (HU-76 FA-5).
- `RequiereSegundoFactor` es siempre `true` para todo tipo interno y no tiene método para cambiarlo (RN-12, D-A7-07).
- Invariantes: I-T1 sin permisos incompatibles; I-T2 `Direccion` conserva `GestionarUsuarios` y `GestionarTiposDeUsuario`; I-T3 un tipo con usuarios activos no se elimina; I-T4 un cambio de permisos rige desde la siguiente operación (sin esperar nueva sesión); I-T5 Postulante y Becario no son tipos editables.
- **La autorización es por permiso y alcance, nunca por el nombre del rol del JWT.** Cada microservicio MUST consultar el contexto/decidir de Administración (`/internos/autorizacion/contexto/{usuarioId}` o `/internos/autorizacion/decidir`) usando el catálogo anterior; los roles base del token solo sirven para reconocer a Postulante/Becario y como compatibilidad de transición para personal aún no dado de alta (`Autorizacion:PermitirPersonalSinAlta` en Development/pruebas).

### 6.2 Pares incompatibles (RD-24) y decisión D-A7-04

`CatalogoDeIncompatibilidades.Pares` contiene exactamente estos tres pares:

| Permiso A | Permiso B | Fuente |
|---|---|---|
| `ConfigurarRubrica` | `ProgramarDesembolsos` | RF-37 ("finanzas no modifica rúbricas"), RD-24 |
| `ConfigurarRubrica` | `ConfirmarDesembolsos` | RF-37, RD-24 |
| `EvaluarPostulaciones` | `EmitirRanking` | HU-76 FA-1 (quien puntúa no consolida) |

- **No** es un par incompatible `ProgramarDesembolsos` + `ConfirmarDesembolsos`: se mantiene la decisión **D-A7-04** porque el tipo base `AdministradorFinanciero` programa (HU-42) y confirma (HU-43), y con esa incompatibilidad el tipo base violaría RD-24.
- Invariante: un par no puede repetirse ni ser de un permiso consigo mismo; cambiar el catálogo es una acción de Dirección registrada en la bitácora.
- Cualquier tipo que combine un par de la lista (incluidos tipos personalizados) MUST rechazarse indicando cuáles chocan (HU-76 FA-1, CA-76.2).

**Estado actual (discrepancia):** la lista de permisos e incompatibilidades de `TiposDeUsuario.cs` coincide exactamente con estas tablas; sin embargo, el comentario XML de la clase `Permisos` aún describe los permisos de las Áreas 1–5 como "propuesta" y el README de Administración lo repite en "Pendiente". Este acuerdo deja D-A7-08 cerrada; los comentarios/README de código podrán actualizarse en el change correspondiente sin cambiar la lista.

---

## 7. Documentos de soporte para auditoría externa (Áreas 2, 3 y 4 → Reportería)

### 7.1 Endpoint estándar

En cada uno de los servicios dueños de documentos (Área 2 Evaluación, Área 3 Programas y Área 4 Desembolsos) se expone:

`GET /internos/auditoria/documentos/{documentoId}`

- **Autenticación:** JWT de servicio M2M `reporteria-auditoria` (`client_credentials`, rol `Integracion`, audiencia correspondiente al servicio dueño: `evaluacion-api`, `programas-api` o `desembolsos-api`). Sin token/audiencia incorrecta → `401`; rol/azp incorrecto → `403`.
- **Respuesta exitosa:** `200 OK` con el archivo binario en el cuerpo, `Content-Type` real del archivo (`application/pdf`, `image/png`, `image/jpeg`, etc.) y `Content-Disposition: attachment; filename="..."` con un nombre saneado (sin rutas ni datos sensibles).
- **Errores:** `404 Not Found` si el documento no existe o no está disponible (sin revelar detalles internos); `400` id inválido; `503` si el almacenamiento del dueño está temporalmente indisponible.
- Los servicios que ya exponen documentos propios (cartas, convenios, actas) conservan sus endpoints de negocio; este endpoint es la vista de lectura para auditoría, no modifica el archivo.

### 7.2 Correspondencia por tipo de documento

`Reporteria` identifica cada `DocumentoDeSoporte` por `Tipo` y `ReferenciaId` (`documentoId`); el tipo determina el servicio dueño:

| Tipo (`TiposDeDocumento`) | `ReferenciaId` (`documentoId`) | Servicio dueño | Origen del documento |
|---|---|---|---|
| `ComprobanteDeDesembolso` | `desembolsoId` | Área 4 · Desembolsos | Comprobante bancario del pago |
| `CartaDeOtorgamiento` | `becaId` | Área 3 · Programas | Carta de otorgamiento de la beca |
| `ConvenioConUniversidad` | `convenioId` | Área 3 · Programas | Convenio con universidad aliada |
| `ActaDelComite` | `cicloId` | Área 2 · Evaluación | Acta del ranking emitido del ciclo |
| `CasoLimiteDelComite` | `casoLimiteId` | Área 2 · Evaluación | Decisión de caso límite |

Reportería MUST reemplazar `RecuperadorDeDocumentosNoDisponible` (que hoy devuelve siempre error) por un adaptador HTTP que, según el `Tipo`, construya la URL del dueño con `AREA2_EVALUACION_URL`, `AREA3_PROGRAMAS_URL` o `AREA4_DESEMBOLSOS_URL`, solicite el JWT con `REPORTERIA_AUDITORIA_CLIENT_ID/SECRET` y descargue el documento con timeout acotado. En `Development` puede conservarse `DocumentosDeAuditoria:UsarSimulado`; fuera de `Development` el simulado no es válido.

### 7.3 Política fail-soft y `faltantes.csv` (HU-72 FA-2)

- Si el dueño responde `404` (documento inexistente o ausente del almacenamiento), Reportería MUST registrar el documento en la lista de faltantes con `Tipo`, `Referencia` (`documentoId`) y `Motivo`, y continuar generando el paquete ZIP; `faltantes.csv` se incluye en el ZIP con columnas `Tipo;Referencia;Motivo` (formato de `GeneradorDePaqueteZip`) y el paquete termina en estado `Generada` con el conteo de faltantes.
- La ausencia de un documento MUST NOT abortar la exportación ni impedir que se incluyan los demás documentos, ni cambiar el estado a `Fallida`; la notificación `ExportacionParaAuditoriaGenerada` indica la cantidad de faltantes (`documentosFaltantes > 0`) para que el solicitante los revise.
- **Otros fallos:** ante `401/403` (configuración/credenciales incorrectas) o `5xx`/timeout, Reportería aplica la misma política fail-soft (registra el faltante con motivo distinguible, reintenta de forma acotada los fallos transitorios y continúa), sin abortar el ZIP; si todos los documentos faltan pero hay movimientos (desembolsos o aportes), el paquete igual se genera. Solo la falta total de movimientos produce `SinDatos` (FA-1), no el fallo de un documento.
- El ZIP no incluye datos socioeconómicos ni cuentas completas (CA-72.4); el nombre del archivo dentro de `documentos/{tipo}/...` se sanea (`Limpio`) como ya hace el generador.

**Estado actual:** `Reporteria` ya tiene el generador de `faltantes.csv` y las pruebas de que un documento perdido queda listado sin abortar (HU-72); sin embargo, no existe el endpoint `GET /internos/auditoria/documentos/{documentoId}` en Evaluación, Programas ni Desembolsos, y el recuperador de Reportería en producción es `RecuperadorDeDocumentosNoDisponible` (todos los documentos quedan como faltantes). Los changes de las Áreas 2/3/4 y Reportería implementan el endpoint y el adaptador.

---

## 8. Uso de periodo académico (CA-78.6) y búsqueda de postulante para conflicto de interés (HU-79)

### 8.1 `GET /internos/periodos/{codigo}/en-uso` (Áreas 1, 3 y 5)

Cada una de las Áreas 1 (Postulaciones), 3 (Programas) y 5 (Gestión de Becas) MUST exponer en su API interna:

`GET /internos/periodos/{codigo}/en-uso`

- **Autenticación:** JWT M2M `administracion-calendario` (rol `Integracion`/`ServicioInterno` según la política del dueño, audiencia del servicio: `postulaciones-api`, `programas-api` o `gestion-becas-api`). `codigo` es el código `AAAA-N` del calendario; si el formato es inválido → `400`; si no hay datos ligados → `200` con `enUso: false`.
- **Respuesta 200:**

```json
{
  "codigo": "2026-2",
  "enUso": true,
  "motivo": "El periodo tiene programas ligados"
}
```

`motivo` es texto opcional para diagnóstico; el campo que decide es booleano `enUso`.

- **Criterio de "en uso" por área** (verificado contra el modelo de cada una para que cubra la regla "programas, ciclos ni becas ligados" de HU-78 FA-4/CA-78.6):
  - **Área 1 · Postulaciones:** `enUso = true` si existe al menos un ciclo de postulación (`CicloPostulacion`) cuyo periodo académico sea `codigo` (en cualquier estado), o una postulación ligada a ese ciclo; el periodo de un ciclo se identifica por `PeriodoAcademico`/código.
  - **Área 3 · Programas:** `enUso = true` si existe un programa, oferta, aporte, presupuesto, costo de matrícula o reserva que referencie el periodo (`periodoAcademicoId` o código) en cualquier estado que preserve integridad histórica.
  - **Área 5 · Gestión de Becas:** `enUso = true` si existe una beca (`Beca.PeriodoAcademicoId` o periodo vigente), renovación, seguimiento académico, reporte académico o ventana de renovación ligada al periodo, incluidas becas concluidas/revocadas para no romper su trazabilidad.
- Las tres consultas MUST ser de solo lectura, acotadas y con timeout; un error interno responde `503` para que Administración aplique el modo fail-closed.

**Comportamiento de Administración (CA-78.6, fail-closed):**

- `IConsultaDeUsoDePeriodo.EstaLigadoAsync(codigo)` consulta las tres áreas usando `ADMINISTRACION_CALENDARIO_CLIENT_ID/SECRET` y las URLs `AREA1_POSTULACIONES_URL`, `AREA3_PROGRAMAS_URL`, `AREA5_GESTION_BECAS_URL` (o la URL base que corresponda a cada API), con timeout y sin asumir `false` por defecto.
- Al intentar `DELETE /api/calendario/periodos/{codigo}` (solo para periodos en estado `Futuro`):
  - Si alguna área responde `enUso = true` → la eliminación se rechaza con `422` y código `Calendario.PeriodoEnUso` (el periodo no se elimina).
  - Si alguna área responde error, timeout, JSON inválido, `401/403/404/5xx` o no se puede verificar → **fail-closed**: no se elimina y se responde `503` con código `Integracion.UsoDePeriodoNoVerificable` (mensaje "No se pudo verificar con las otras áreas si el periodo está en uso; inténtelo más tarde.").
  - Solo si las tres responden `200` con `enUso = false` se permite eliminar.
- En `Development` puede usarse `UsoDePeriodo:UsarSimulado` (simulado que responde sin uso); fuera de `Development` el simulado MUST rechazarse al arrancar y no se usa. Hoy `Administracion` ya implementa el comportamiento fail-closed devolviendo `null` en `ConsultaDeUsoDePeriodoNoDisponible` mientras las áreas no expongan el endpoint; el contrato mantiene esa garantía hasta reemplazarlo por el adaptador real.

### 8.2 `GET /internos/postulantes/buscar` (Área 1 · Postulaciones, HU-79)

`Ascenso.Postulaciones` MUST exponer, para la pantalla de declaración de conflicto de interés del Coordinador/Dirección y para el BFF/Administración:

`GET /internos/postulantes/buscar?termino={texto}&programaId={uuid opcional}`

- **Autenticación:** `PoliticaServicioInterno` con rol `ServicioInterno` (para llamadas del BFF/Administración con JWT M2M) **o** JWT de personal con segundo factor (`amr=otp`) y permiso `DeclararConflictoDeInteres` vigente para Coordinador/Dirección, verificado contra el servicio de autorización de Administración (contexto/decidir) y con alcance sobre el programa solicitado. Nunca se autoriza solo por el nombre del rol del token; si no hay permiso/alcance → `403` uniforme. Audiencia `postulaciones-api`.
- **Parámetros:** `termino` obligatorio (texto no vacío, mínimo 2 caracteres, búsqueda por nombre o cédula/identificación normalizada; `400` si falta o es demasiado corto); `programaId` opcional (UUID; filtra a postulantes con postulación en ese programa; si el usuario es Coordinador, el programa debe estar en su alcance).
- **Respuesta 200:** arreglo JSON (máximo 20 resultados, sin paginación) con solo los campos mínimos para identificar al postulante y declarar el conflicto:

```json
[
  {
    "personaId": "55555555-5555-5555-5555-555555555555",
    "postulacionId": "66666666-6666-6666-6666-666666666666",
    "nombre": "María Fernanda Rojas",
    "identificacion": "V-12345678",
    "programaId": "77777777-7777-7777-7777-777777777777",
    "nombrePrograma": "Programa Excelencia"
  }
]
```

- `postulacionId` es opcional/nullable si la persona aún no tiene postulación en el programa; `programaId`/`nombrePrograma` corresponden a la postulación filtrada. Si no hay coincidencias: `200 []`.
- **Prohibición RD-25:** la respuesta MUST NOT incluir ingreso familiar, composición familiar, documento/expediente, dirección, teléfono, correo, datos académicos ni contenido de la postulación; el Coordinador solo obtiene lo necesario para declarar el conflicto (nombre, cédula, programa). La búsqueda no abre el expediente ni expone si la persona tiene otros programas fuera del alcance.

**Estado actual:** el endpoint no existe en `Postulaciones` (solo existe `GET /perfil`, `GET /postulantes/{id}` con autorización de Coordinador y `/internos/personas/{id}/nombre`); el README de Administración lo lista como pendiente del Área 1. Su implementación corresponde al change del Área 1/Administración.

---

## 9. Estándar de pruebas y verificación de CA-80.6

### 9.1 Estándar obligatorio para los changes 02–17

- **Framework:** **xUnit** para todas las pruebas nuevas y modificadas de los changes de cierre.
- **Dobles de prueba:** **NSubstitute** (`NSubstitute 5.1.0` ya referenciado en los proyectos de aplicación e integración). **No migrar** las pruebas existentes a Moq ni introducir otro framework de mocking.
- **Aserciones:** **FluentAssertions** (`6.12.0` ya referenciado en todos los proyectos de pruebas).
- **Integración:** **Testcontainers** (`Testcontainers.PostgreSql 3.10.0`) para PostgreSQL real en pruebas de integración de persistencia/outbox/inbox; HTTP de prueba con `WebApplicationFactory` y receptores simulados; SignalR con `Microsoft.AspNetCore.SignalR.Client` (`8.0.10`, ya presente en Comunicaciones.Integration.Tests y Reporteria.Integration.Tests).
- **Organización:** pirámide de pruebas por servicio: `Domain.Tests` (reglas puras, sin mocks), `Application.Tests` (handlers con NSubstitute), `Integration.Tests` (API + PostgreSQL Testcontainers + outbox/inbox), `ArchitectureTests` (reglas de dependencias hexagonales). TDD: escribir primero la prueba que falla (rojo → verde → refactor) en cada change.
- Los cambios que toquen otra área deben incluir pruebas de contrato en el receptor (payload real con los nombres de campo de este documento) y, cuando aplique, una prueba de integración con el adaptador HTTP simulado que valide cabecera `Authorization: Bearer`, rol/audiencia y manejo de errores 401/403/404/503.

### 9.2 Verificación de `CA-80.6` (reconexión del panel SignalR)

`CA-80.6` ("Dada una caída de la conexión en tiempo real, el panel muestra la hora de la última actualización y se pone al día al reconectar") se verifica en el alcance backend con un **cliente `HubConnection` automatizado** en `Ascenso.Reporteria.Integration.Tests` (archivo de `Indicadores/PanelDeIndicadoresTests.cs` o clase equivalente), sin depender de una pantalla del portal:

1. **Conexión inicial:** crear `HubConnection` al hub `/hubs/indicadores` con JWT de Dirección con 2FA y `HttpTransportType.LongPolling`/handler de prueba; suscribir `indicadoresActualizados`; esperar a que el grupo `panel-de-indicadores` esté activo; consultar `GET api/reporteria/panel-de-indicadores?periodo=...&programaId=...` y guardar `actualizadoEn` y el valor inicial (por ejemplo, `presupuesto.desembolsado`).
2. **Desconexión controlada:** detener/cerrar la conexión (`StopAsync`/`DisposeAsync` o pérdida controlada de transporte) y confirmar `HubConnectionState.Disconnected`. Mientras el cliente está desconectado, publicar y procesar un evento que cambie un indicador (por ejemplo, `PresupuestoDelProgramaActualizado` con `desembolsado` mayor o `DesembolsoPagado`) mediante el inbox/proyección.
3. **Reconexión y puesta al día:** volver a conectar (nuevo `HubConnection` o `WithAutomaticReconnect`), verificar que el hub acepta la conexión y registra el grupo; consultar de nuevo el panel completo (`GET api/reporteria/panel-de-indicadores`) y afirmar que el indicador refleja el evento ocurrido durante la caída y que `actualizadoEn` avanzó. El panel del portal usa ese `actualizadoEn` para mostrar "Datos actualizados a las HH:MM" (FA-2); el backend garantiza que la consulta completa devuelve el estado actualizado y que, tras reconectar, un evento posterior vuelve a emitir `indicadoresActualizados` al grupo.
4. **Limpieza:** cancelar suscripciones y disponer la conexión; no dejar conexiones colgadas que afecten otras pruebas.

Pruebas existentes relacionadas que se conservan: `CA_80_2_UnPagoActualizaElPanelAbiertoSinRecargar` (actualización en tiempo real con `indicadoresActualizados` y nueva consulta del panel) y `FA_4_ElHubCierraLaConexionDeUnCoordinador` (sin permiso el hub aborta la conexión). **Falta** la prueba automatizada específica de reconexión `CA_80_6`; el change de Reportería debe agregarla con el cliente SignalR y el estándar anterior. `EmisorDelPanel` revisa cada 2 s (`PanelDeIndicadores:SegundosEntreRevisiones`) y no reenvía un aviso si `_ultima` no cambió, por lo que la prueba de reconexión debe comprobar la recarga completa del panel, no depender de un reenvío mágico del evento perdido.

---

## 10. Bitácora consolidada (`RegistroDeBitacora`) y enrutamiento de `EVENTOS_DESTINOS` en Compose

### 10.1 Contrato del evento `RegistroDeBitacora`

Cada servicio escribe su bitácora local en la misma transacción que la decisión (D-A6-02, RN-03, HU-70 FA-1). Para consolidarla en Reportería y Cumplimiento, el servicio MUST añadir en su `UnidadDeTrabajo` (junto al evento de dominio) un mensaje de outbox de tipo `RegistroDeBitacora` con el sobre común:

```json
{
  "eventoId": "33333333-3333-3333-3333-333333333333",
  "tipo": "RegistroDeBitacora",
  "origen": "Ascenso.Comunicaciones",
  "ocurridoEn": "2026-12-20T15:00:00Z",
  "correlacion": "correlacion-opcional",
  "contenido": {}
}
```

Forma completa recomendada del `contenido` (contrato de `src/Reporteria/README.md`, leída por `LectorDeRegistroRecibido`):

```json
{
  "registroId": "33333333-3333-3333-3333-333333333333",
  "accion": "BecaRevocada",
  "ocurridoEn": "2026-12-20T15:00:00Z",
  "actor": {
    "tipo": "Usuario",
    "usuarioId": "11111111-1111-1111-1111-111111111111",
    "rol": "Coordinador",
    "nombre": null
  },
  "entidad": { "tipo": "Beca", "id": "44444444-4444-4444-4444-444444444444" },
  "programaId": "66666666-6666-6666-6666-666666666666",
  "personaAfectadaId": "55555555-5555-5555-5555-555555555555",
  "estadoAnterior": "Activa",
  "estadoNuevo": "Revocada",
  "justificacion": "Información falsa comprobada",
  "datos": {}
}
```

También es aceptada la forma mínima de la fila local (`{ eventoId, evento, agregado, actorId, actorRol, ocurridoEn, datos }`), que es la recomendada para reutilizar directamente el registro local de Comunicaciones/Administración; `datos` puede ser objeto o cadena JSON y `LectorDeRegistroRecibido` extrae entidad, programa, persona, estados y justificación de los datos cuando no vienen explícitos. Reglas:

- `registroId`/`eventoId` es la clave de idempotencia (índice único por id de registro de origen; un reenvío con otro sobre pero mismo id no duplica). Para el emisor, usar el `EventoId` del evento de dominio o un UUID nuevo por fila local.
- Para procesos programados (`actor.tipo = "Sistema"` o `actorRol = "Sistema"`), indicar el nombre del proceso en `actor.nombre` o `proceso` (CA-70.2).
- Las acciones que exigen justificación están en `src/Reporteria/Domain/Bitacora/CatalogoDeAcciones.cs` (`UsuarioDesactivado`, `ConflictoDeInteresDeclarado`, `ResponsableReasignado`, `AporteAjustado`, `ResultadoNoElegibleAnulado`, `ExcepcionDeEvaluadorUnicoAutorizada`, `CasoLimiteResuelto`, `DiscrepanciaResuelta`, `BecaSuspendida`, `BecaRevocada`, `BecaReactivada`, `ConsecuenciaAjustada`, `ConsecuenciaDescartada`, `RenovacionRechazada`, `PausaRechazada`, `SolicitudTardiaAutorizada`, `DocumentoRechazado`, `CompromisoRechazado`, `ProgramaDeBecaDevuelto`, entre otras). La justificación se valida al decidir en el servicio dueño; si llega sin ella, Reportería la guarda con advertencia en el log (no bloquea la consolidación).
- Los datos sensibles se enmascaran antes de guardar/exportar (RD-25): nunca códigos OTP, contraseñas, tokens, secretos de 2FA, ingreso/composición familiar ni cuentas completas.
- Reportería consolida en la cadena sellada (`registro_de_bitacora`) con sello anterior/hash y no se autopublica: sus propias decisiones se escriben directamente en la cadena desde su `UnidadDeTrabajo`.

### 10.2 Tabla de servicios y eventos pendientes de `RegistroDeBitacora`

Estado verificado contra el código actual (2026-12-20):

| Servicio / Área | Bitácora local en la misma transacción | ¿Publica hoy un mensaje de outbox `RegistroDeBitacora`? | Eventos pendientes / brecha a cerrar | Destino en Compose |
|---|---|---|---|---|
| **Comunicaciones** (6A) | Sí: `UnidadDeTrabajo` añade fila `RegistroDeBitacora` por evento de dominio. | **No.** El outbox solo encola el evento de dominio con `Tipo = nombre del evento`. | **Debe publicar `RegistroDeBitacora` en su `UnidadDeTrabajo`** por cada evento con decisión/bitácora (notificaciones fallidas, recordatorios enviados, cambios de política de comunicación, apertura/cierre/derivación/respuesta de consultas, etc.), con la forma mínima/full de §10.1 y el mismo `EventoId`/datos de la fila local. | Añadir `http://reporteria:8080/internos/eventos` a su `EVENTOS_DESTINOS` (hoy no tiene override en Compose; usa el `.env` global). |
| **Administración** (7) | Sí: `UnidadDeTrabajo` añade fila `RegistroDeBitacora` por evento de dominio. | **No.** El outbox solo encola el evento de dominio. | **Debe publicar `RegistroDeBitacora` en su `UnidadDeTrabajo`** para sus decisiones/eventos: cuentas (`CuentaCreada`, `CorreoVerificado`, `CuentaBloqueada`, `ContrasenaRestablecida`, `RolDeBecarioAsignado`), usuarios y tipos (`UsuarioInternoCreado`, `PermisosDeUsuarioCambiados`, `UsuarioDesactivado`, `UsuarioReactivado`, `SegundoFactorRestablecido`, `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida`, `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados`, `TipoDeUsuarioEliminado`), calendario (`PeriodoAcademicoCreado`, `PeriodoAcademicoModificado`, `PeriodoAcademicoEliminado`, `PeriodoActualCambiado`, `PeriodoSiguienteFaltante`), conflictos/autorización (`ConflictoDeInteresDeclarado`, `ConflictoDelComiteConsolidado`, `ResponsableReasignado`, `AccesoDenegado`, `AccesosDenegadosRepetidos`) y verificación (`CodigoDeVerificacionEmitido`, `CodigoDeVerificacionUsado`, `CodigoDeVerificacionBloqueado`, sin código en claro ni huella sensible). | Añadir `http://comunicaciones:8080/internos/eventos` y `http://reporteria:8080/internos/eventos` (hoy no tiene override en Compose; necesita Reportería para `PeriodoActualCambiado` y bitácora, y Comunicaciones para avisos). |
| **Postulaciones** (1) | Sí (fila `Bitacora` en la transacción del agregado). | No (solo eventos de dominio en el outbox; no hay mensaje `RegistroDeBitacora`). | Publicar `RegistroDeBitacora` junto con los eventos de postulación/perfil/verificación/cierre (incluido `PerfilDePostulanteActualizado` y anulaciones/retiros), reutilizando la fila local. | Configurar `POSTULACIONES_EVENTOS_DESTINO_URL` (o soporte multidestino) con `http://comunicaciones:8080/internos/eventos` y `http://reporteria:8080/internos/eventos`; hoy no está configurado en Compose y el publicador solo habla en log. |
| **Evaluación** (2) | Sí (fila `RegistroDeBitacora` local en su Unidad de Trabajo). | No (solo evento de dominio en outbox). | Publicar `RegistroDeBitacora` para sus decisiones (asignaciones, evaluaciones, cierre, ranking, discrepancias, casos límite, listas de espera, conflictos de comité), incluidas las que exigen justificación. | Añadir `http://reporteria:8080/internos/eventos` a `EVENTOS_DESTINOS` (hoy usa el `.env` global/`EVALUACION_EVENTOS_DESTINO_URL`; ya publica a Comunicaciones por el compose de otras áreas). |
| **Programas** (3) | Sí (bitácora local por handlers/outbox en la transacción). | No (traduce eventos de dominio, no agrega `RegistroDeBitacora`). | Publicar `RegistroDeBitacora` para programas/ofertas/compromisos/aportes/convenios/donantes/presupuestos (sin datos sensibles de donantes), usando el mismo patrón de §10.1. | `EVENTOS_DESTINOS` actual: `comunicaciones;${EVENTOS_DESTINOS}`; añadir explícitamente `http://reporteria:8080/internos/eventos` (para `RegistroDeBitacora`, `BecarioHabilitado` con `nombre` y eventos de auditoría). |
| **Desembolsos** (4) | Sí (bitácora local en su Unidad de Trabajo). | No (outbox solo eventos de dominio). | Publicar `RegistroDeBitacora` para programación, modificación de datos de pago, confirmación, pagos fallidos/devueltos, reprogramaciones, cancelaciones y reportes financieros, sin cuentas completas ni códigos OTP. | Compose ya incluye `http://reporteria:8080/internos/eventos` en su `EVENTOS_DESTINOS`; falta emitir el mensaje `RegistroDeBitacora`. |
| **Gestión de Becas** (5) | Sí (fila `Bitacora` local en la misma transacción). | **Parcialmente sí:** agrega `RegistroDeBitacora` para `RenovacionSolicitada`, `ResultadoPresupuestario` (`PresupuestoReservado`/`ReservaDePresupuestoRechazada`), consecuencias, permanencia, alertas, `ReporteAcademicoRecibido`/`Tardio` y eventos universitarios (`ReporteAcademicoCertificadoPorUniversidad`, etc.). | Completar para el resto de decisiones de la beca que hoy no generan ese mensaje (por ejemplo `BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaRenovada`, `BecaConcluida`, consecuencias/decisiones que correspondan), con `registroId` = `eventoId`. | `GESTION_BECAS_REPORTERIA_EVENTOS_URL` por defecto `http://reporteria:8080/internos/eventos`; el despachador envía `RegistroDeBitacora` solo a Reportería. Mantener `http://comunicaciones:8080/internos/eventos` en `EVENTOS_DESTINOS`. |
| **Reportería** (6B) | Sí: su `UnidadDeTrabajo` escribe directamente en la cadena sellada (`registro_de_bitacora`) sus propias decisiones. | No aplica (no se autopublica). | No tiene pendiente de `RegistroDeBitacora` propio; debe consumir/validar los de los demás servicios (tabla `eventos_recibidos` → `ConsolidarAlRecibirRegistroDeBitacora`). | Debe recibir eventos de todos los servicios en `POST /internos/eventos`; añadir `EVENTOS_DESTINOS` de salida hacia Comunicaciones para sus propias notificaciones (`ConsentimientoOtorgado/Retirado`, `ReporteDeImpactoEnviado`, `ExportacionParaAuditoriaGenerada`, etc.). |

Nota de corrección documental: la sección 3 de `docs/ddd/area-6/20-decisiones-y-supuestos.md` decía que "hoy lo hacen Postulaciones, Evaluación, Comunicaciones y Administración"; verificado el código, **solo Gestión de Becas publica parcialmente `RegistroDeBitacora`** y **Comunicaciones y Administración aún deben publicarlo en su `UnidadDeTrabajo`**, al igual que las demás áreas. Esta tabla es el estado real y el pendiente contractual.

### 10.3 Mapa de `EVENTOS_DESTINOS` en `docker-compose.yml`

El compose actual asigna `EVENTOS_DESTINOS` por servicio con sobrescrituras y variables dedicadas. Este es el mapa verificado y la configuración objetivo del contrato (los cambios de compose se harán en los changes de código, no en este change documental):

| Servicio (Compose) | Configuración actual verificada | Destinos/servicios que necesita el contrato | Acción pendiente (change de código) |
|---|---|---|---|
| `postulacion` (Área 1) | No define `EVENTOS_DESTINOS` ni `POSTULACIONES_EVENTOS_DESTINO_URL` en compose; su publicador usa solo `POSTULACIONES_EVENTOS_DESTINO_URL` (vacío → log). | Comunicaciones (`POST http://comunicaciones:8080/internos/eventos`) y Reportería (`http://reporteria:8080/internos/eventos`) para hitos, consolidado, auditoría y `RegistroDeBitacora`. | Agregar variable(s) y soporte de múltiples destinos o destinos dedicados (además de `ValidIssuers` y audiencia `postulaciones-api`). |
| `evaluacion` (Área 2) | Sin `EVENTOS_DESTINOS` propio en compose (usa `.env` global); respaldo `EVALUACION_EVENTOS_DESTINO_URL`. | Comunicaciones y Reportería; destinos autenticados ya existentes a Programas (`EVALUACION_PROGRAMAS_EVENTOS_URL`). | Fijar `EVENTOS_DESTINOS` con Comunicaciones y Reportería (o en `.env`); añadir `RegistroDeBitacora` y documentos de auditoría. |
| `programas` (Área 3) | `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`; `PROGRAMAS_GESTION_BECAS_EVENTOS_URL` por defecto `http://gestion-de-becas:8080/internos/eventos`. | Comunicaciones, Reportería y Gestión de Becas (ya existente); `BecarioHabilitado`/eventos de auditoría también a Reportería; aperturas a Gestión de Becas por el prefijo `PROGRAMAS_GESTION_BECAS_*`. | Añadir `http://reporteria:8080/internos/eventos` a su `EVENTOS_DESTINOS`; provisionar `PROGRAMAS_GESTION_BECAS_CLIENT_ID/SECRET` y `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID`; implementar emisor de aperturas y `nombre` en `BecarioHabilitado`. |
| `desembolsos` (Área 4) | `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-};${DESEMBOLSOS_EVENTOS_DESTINO_URL:-}"`; `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL: ${DESEMBOLSOS_PROGRAMAS_EVENTOS_URL:-}` (vacío por defecto). | Comunicaciones y Reportería (ya están); Programas (presupuesto/eventos autenticados) cuando se opere con pagos reales; Administración (OTP) por `IDENTIDAD_URL`, no por eventos. | Configurar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL=http://programas:8080/internos/eventos` y sus clientes para operación real; añadir `RegistroDeBitacora`; conectar clientes `desembolsos-identidad`, etc. |
| `gestion-de-becas` (Área 5) | `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`; `GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL=http://desembolsos:8080/internos/eventos`; `GESTION_BECAS_REPORTERIA_EVENTOS_URL` por defecto `http://reporteria:8080/internos/eventos`; `IDENTIDAD_URL=http://administracion:8080`. | Comunicaciones, Reportería, Desembolsos, Programas, Administración (eventos/OTP). | Añadir explícitamente `http://reporteria:8080/internos/eventos` en su `EVENTOS_DESTINOS`; configurar `GESTION_BECAS_IDENTIDAD_CLIENT_ID/SECRET`; completar `RegistroDeBitacora`; configurar `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID`. |
| `comunicaciones` (Área 6A) | Sin `EVENTOS_DESTINOS` propio en compose (usa `.env` global). | Reportería (`http://reporteria:8080/internos/eventos`) para `RegistroDeBitacora`; Administración/Postulaciones/Programas por HTTP con clientes M2M (no eventos). | Añadir `EVENTOS_DESTINOS: "http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-}"` (o equivalente) y publicar `RegistroDeBitacora`; agregar URLs/clientes de contactos. |
| `reporteria` (Área 6B) | Sin `EVENTOS_DESTINOS` propio en compose (usa `.env` global); tiene `AREA7_AUTORIZACION_URL`, `AREA7_CALENDARIO_URL`, `AREA3_PROGRAMAS_URL`. | Comunicaciones (`http://comunicaciones:8080/internos/eventos`) para sus notificaciones de salida; Evaluación/Programas/Desembolsos por HTTP para documentos de auditoría; Administración para autorización/calendario. | Añadir `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`, `AREA2_EVALUACION_URL`, `AREA4_DESEMBOLSOS_URL` y clientes M2M; implementar recuperador HTTP de documentos. |
| `administracion` (Área 7) | Sin `EVENTOS_DESTINOS` propio en compose (usa `.env` global); `IDENTIDAD`/Keycloak/PostgreSQL propios. | Comunicaciones y Reportería para `PeriodoActualCambiado` (programación de reportes de impacto), avisos y `RegistroDeBitacora`; Postulaciones/Programas/Gestión de Becas por HTTP para `/internos/periodos/{codigo}/en-uso`. | Añadir `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`, `AREA1_POSTULACIONES_URL`, `AREA3_PROGRAMAS_URL`, `AREA5_GESTION_BECAS_URL` y cliente `administracion-calendario`; publicar `RegistroDeBitacora`; quitar `[AllowAnonymous]` de OTP/contacto/autorización/eventos en la secuencia de §5.4. |

Reglas operativas del mapa:

- `EVENTOS_DESTINOS` es una lista separada por `;` o `,`; cada destino es la URL completa de `POST /internos/eventos` (si se da solo el host, varios publicadores agregan `/internos/eventos`). Los receptores deben responder `200` a duplicados y a tipos que no consumen (ya lo hacen Comunicaciones/Reportería/Administración/Gestión de Becas/Programas; Desembolsos responde `202`/`409`).
- Un mensaje de outbox se considera entregado cuando todos los destinos configurados responden éxito; el fallo de un destino deja el mensaje pendiente para reintento (entrega al menos una vez). Los mensajes `RegistroDeBitacora` y los eventos de seguimiento se despachan con prioridad en Gestión de Becas y no deben perderse si un destino no esencial está caído; el orden por agregado se conserva con la clave `correlacion`.
- Las direcciones internas usan nombres de servicio Compose (`comunicaciones`, `reporteria`, `administracion`, `programas`, `desembolsos`, `gestion-de-becas`, `postulacion`, `evaluacion`) en el puerto interno `8080`; nunca se ponen secretos en URLs ni en `docker-compose.yml` (solo variables).
- Para nuevos destinos autenticados, usar variables con prefijo por servicio y sufijo `_CLIENT_ID`/`_CLIENT_SECRET` (patrón existente `PREFIJO_CLIENT_ID`); los secretos se completan solo en `.env` local/entorno.

---

## 11. Verificación contra el código real y discrepancias encontradas

Esta sección resume lo observado al contrastar el contrato con el código antes de implementar los changes de código. Ninguna de estas discrepancias se corrigió en este change documental.

| # | Tema | Evidencia en código | Contrato congelado / acción esperada |
|---|---|---|---|
| 1 | `PerfilDePostulanteActualizado` sin `identificacion` | `src/Postulaciones/Ascenso.Postulaciones.Domain/Postulantes/EventosDelPostulante.cs`: solo `PostulanteId`, `CuentaId`, `CamposCambiados`, `OcurridoEn`; `Repositorios.cs` serializa el evento con opciones por defecto (PascalCase) bajo `datos`; no hay `identificacion` como valor; el alta emite `PerfilDePostulanteRegistrado`. | Agregar `identificacion` al payload en alta y actualización (sección 4); Administración debe aceptar el sobre/forma elegida. |
| 2 | `ValidIssuers` de Postulaciones | `src/Postulaciones/Ascenso.Postulaciones.Api/Seguridad/ConfiguracionDeSeguridad.cs` línea 43: `ValidIssuer = emisorPublico` (singular); audiencia por defecto `"ascenso-postulaciones"` si `KEYCLOAK_AUDIENCE` está vacío; en Compose se fija `postulaciones-api`. | Cambiar a `ValidIssuers` con emisor interno + público y alinear audiencia `postulaciones-api`; el contrato de `/internos/personas/{id}/nombre` sigue exigiendo rol `ServicioInterno`. |
| 3 | `BecarioHabilitado` sin `nombre` | `src/Programas/.../TraductorDeEventosDeIntegracion.cs` línea 84 emite `{ becarioId, postulanteId, usuarioId, ofertaId }`; `Reporteria/.../AdaptadoresDeBecas.cs` ya lee `nombre`/`nombreCompleto` de forma opcional; `Administracion` solo usa `usuarioId`/`cuentaId`/`actor`. | Agregar `nombre` opcional en Programas (sección 3.3) sin datos sensibles; Reportería lo muestra solo con consentimiento. |
| 4 | Emisor de aperturas inexistente | Búsqueda en `src` de `PeriodoDeReporteAbierto`/`VentanaDeRenovacionAbierta`: solo aparecen en `GestionDeBecas` (consumo, repositorio, pruebas) y documentación; no hay emisor en Programas ni Administración. `EventosInternosController` de Gestión de Becas exige `azp = GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID` para la ventana; `ProcesarPeriodoDeReporteAbierto` rechaza `programaId == Guid.Empty` (permite `null`). | Emisor único **Programas** (sección 2.2), con outbox, reintentos, idempotencia y versionado; configurar `PROGRAMAS_GESTION_BECAS_*` y `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID`. |
| 5 | `ReporteAcademicoTardio` no va a Reportería; certificado se reetiqueta sin escala | `GestionDeBecas/.../OutboxYDespachador.cs` líneas 265-266, 335-338: `ReporteAcademicoTardio` solo se entrega a Comunicaciones; `ProyeccionAcademicaCertificada` se envía a Reportería con `Tipo = "ReporteAcademicoRecibido"` usando `HechoUniversitario` (sin `escalaMaxima`). | Entregar también `ReporteAcademicoTardio` a Reportería; conservar escala explícita del certificado (20) o tipo propio (sección 2.6). |
| 6 | `escalaMaxima` no usada en Reportería | `Reporteria/.../ProyeccionesDeImpacto.cs` líneas 146-154: acepta `promedio` en `0..100`, ignora `escalaMaxima`; `PromedioProyectado` no almacena escala; eventos aceptados: `RendimientoAcademicoRegistrado`, `ReporteAcademicoRecibido`, `ReporteAcademicoValidado`. | Implementar validación/normalización de sección 2.6 y guardar escala/original. |
| 7 | Catálogo de plazos/notificaciones incompleto | `Comunicaciones/.../Recordatorios/CatalogoDePlazos.cs` no tiene entradas para los eventos del Área 5 de la sección 2; `CatalogoDeNotificaciones.cs` no tiene plantillas para `ReporteAcademicoRecibido`, `Tardio`, `Certificado`, `Renovacion*` ni aperturas; sí tiene `BecaRevocada`/`BecaReactivada`. | Agregar en los changes de Comunicaciones (HU-63/62) con los campos exactos de este contrato; no incluir `promedio` en avisos. |
| 8 | Permisos D-A7-08 "propuesta" en código/README | `TiposDeUsuario.cs` tiene exactamente los 39 permisos y 3 pares de la sección 6, pero el comentario XML de `Permisos` dice "propuesta"; `src/Administracion/README.md` mantiene "Lista definitiva de permisos ... (hoy es la propuesta)". | Lista congelada en este acuerdo y en `area-7/07`; actualizar comentario/README cuando se toque Administración sin cambiar el catálogo. |
| 9 | Rutas internas de Administración anónimas; OTP sin JWT | `UsuariosController.cs` (`UsuariosInternosController`) `[AllowAnonymous]`; `AutorizacionController.cs` `[AllowAnonymous]`; `EventosInternosController.cs` `[AllowAnonymous]`; `CodigosDeVerificacionController.cs` `[AllowAnonymous]`; `PoliticaServicioInterno` definida en `ConfiguracionDeSeguridad.cs` pero sin uso en controllers; `ServicioOtpIdentidad` de Desembolsos y Gestión de Becas no envía token. | Aplicar política `PoliticaServicioInterno` y la secuencia de transición OTP de §5.4 (cliente M2M → consumidores 13/14 → cierre en 15). |
| 10 | Clientes M2M y realm incompletos | `deploy/keycloak/realm-ascenso.json`: `gestion-becas-desembolsos` sin `defaultClientScopes`/`clientAuthenticatorType`/`fullScopeAllowed`; no existen los clientes nuevos de §5.2; `programas-gestion-becas` no está en el realm aunque `.env.example` lo referencia. | Crear/ajustar clientes en el change de Keycloak (03) con secretos solo en `.env`; no versionar secretos. |
| 11 | `ValidIssuer`/emisores en Áreas 6 y 7 | `Comunicaciones` y `Reporteria` ConfiguracionDeSeguridad no fijan `ValidIssuers` (solo `Authority`/`Audience`); `Administracion`, `Programas`, `Desembolsos`, `GestionDeBecas` sí aceptan dos emisores cuando se configura el público; `Postulaciones` solo `ValidIssuer` público. | Alinear emisores interno/público y documentar `KEYCLOAK_*_ISSUER` en Compose; no romper tokens de navegador ni de servicio. |
| 12 | Bitácora consolidada pendiente | `Comunicaciones` y `Administracion` `UnidadDeTrabajo` agregan fila local pero el outbox solo lleva el evento de dominio; `Postulaciones`, `Evaluación`, `Programas` y `Desembolsos` tampoco agregan `RegistroDeBitacora`; `GestionDeBecas` solo lo agrega en ramas concretas de `UnidadDeTrabajo.cs` (renovación, resultado presupuestario, consecuencias/permanencia/alertas/reportes académicos/universitarios). `docs/ddd/area-6/20` decía que ya lo hacían Postulaciones, Evaluación, Comunicaciones y Administración. | Publicar `RegistroDeBitacora` en la `UnidadDeTrabajo` de Comunicaciones y Administración (y completar las demás áreas); enrutar a Reportería; corregir `area-6/20` §3. |
| 13 | Endpoint de documentos de auditoría inexistente | No hay `GET /internos/auditoria/documentos/{documentoId}` en Evaluación, Programas ni Desembolsos; `Reporteria/.../AdaptadoresDeExportacion.cs` usa `RecuperadorDeDocumentosNoDisponible` fuera de Development; `faltantes.csv` y la prueba de documento perdido sí existen. | Implementar endpoint estándar + adaptador HTTP con `reporteria-auditoria`; mantener fail-soft a `faltantes.csv`. |
| 14 | Endpoint de uso de periodo inexistente | No hay `/internos/periodos/{codigo}/en-uso` en Áreas 1/3/5; `Administracion/.../AdaptadoresDelCalendario.cs` `ConsultaDeUsoDePeriodoNoDisponible` devuelve `null` fuera de Development (fail-closed actual) y `ConsultaDeUsoDePeriodoSimulada` solo Development. | Implementar las tres consultas y el adaptador real en Administración; conservar fail-closed ante error/timeout. |
| 15 | Búsqueda HU-79 inexistente | No hay `/internos/postulantes/buscar` en `Postulaciones`; `docs/ddd/area-7/README.md`/`Administracion` lo marcan pendiente; sí existe `GET /api/postulaciones/postulantes/{id}` y `/internos/personas/{id}/nombre`. | Implementar búsqueda con los campos mínimos de §8.2, autorización por permiso+2FA o M2M y RD-25. |
| 16 | `/responsables` plural y contacto de programas | `Programas/.../CondicionesParaCiclosController.cs` expone `/internos/programas/{id}/responsable` → `ResponsableDeProgramaDto(string Nombre, Guid CoordinadorId)` (Nombre es el del programa, no el del coordinador); no hay correo ni arreglo de coordinadores. | Implementar `/responsables` con `coordinadores: [{ usuarioId, nombre, correo }]` resolviendo contacto en Administración; mantener `/responsable` por compatibilidad con consumidores existentes. |
| 17 | `EVENTOS_DESTINOS` y Compose incompletos | Verificado en `docker-compose.yml`: `postulacion` sin destino de eventos; `evaluacion`/`comunicaciones`/`reporteria`/`administracion` sin override propio; `programas` sin Reportería; `desembolsos-programas` con URL vacía por defecto; `gestion-de-becas` tiene Reportería por variable dedicada pero no en la lista `EVENTOS_DESTINOS`. | Aplicar mapa de §10.3 en cambios de código/infraestructura; no editar compose en este change documental. |
| 18 | Prueba automatizada CA-80.6 ausente | `Reporteria/tests/.../PanelDeIndicadoresTests.cs` cubre `CA_80_2` y `FA_4` con `HubConnection`; no hay prueba de desconexión/reconexión `CA_80_6`; el paquete `Microsoft.AspNetCore.SignalR.Client 8.0.10` ya está referenciado en Reporteria y Comunicaciones Integration.Tests. | Agregar la prueba de reconexión descrita en §9.2 y mantener xUnit + NSubstitute + FluentAssertions + Testcontainers. |
| 19 | Sobre de Postulaciones en Administración | `Comunicaciones` y `Reporteria` `EventosInternosController` aceptan `nombre`/`datos` del sobre legado de Postulaciones; `Administracion` solo define `Tipo`/`Contenido` y no acepta `nombre`/`datos`. | Para `PerfilDePostulanteActualizado` (y futuros eventos del Área 1), Administración debe aceptar el sobre común o el legado; definir en el change. |
| 20 | `GestionDeBecas` y `Desembolsos` OTP ya implementados como consumidores | Ambos tienen `ServicioOtpIdentidad` con el mismo contrato HTTP y sin Bearer; `IDENTIDAD_URL` en Compose apunta a `http://administracion:8080`; sus pruebas existentes usan simulados en Development. | Mantener compatibilidad del contrato OTP y aplicar la transición de §5.4 sin romper HU-41/43/48/55/56. |
