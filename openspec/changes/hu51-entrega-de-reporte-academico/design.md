# Design: HU-51 Entregar el reporte académico del periodo

## Context

Ver `proposal.md` (Why) y `specs/seguimiento/spec.md` (requisitos). La solución base `Ascenso.GestionDeBecas`, el agregado `Beca` (`Otorgar`, `Activar`, `EstadoBeca`), el receptor de `OfertaAceptada`/`CompromisoAprobado` desde Programas, la bitácora, el outbox y la consulta de estado para pagos ya los provee el change de primera etapa `area5-primera-etapa-receptor-otorgamiento`. El modelo está en `docs/ddd/area-5/`:

- Agregado `SeguimientoAcademico`: `07-agregado-seguimiento-academico.md`.
- Términos, VO, eventos, casos de uso, trazabilidad y decisiones: `02`, `08`, `10`, `11`, `13`, `15`.

Restricciones:
- Servicio `Ascenso.GestionDeBecas` en puerto `5005` (base `ascenso_seguimiento` en primera etapa; prefijo definitivo `/api/becas` y renombrado sujetos a D13).
- Usuarios, roles y 2FA los gestiona Keycloak (Área 7).
- La configuración del programa es del Área 3 (`GET /api/programas/{id}/configuracion`).
- La bitácora la escribe **este servicio** en su transacción; Reportería la consolida (RN-03).
- Coherencia con las áreas 2, 3 y 4: MediatR, behaviors, FluentValidation, `Result<T>`/`Error`, sobre común de integración (`SobreDeEvento`).

## Goals / Non-Goals

**Goals:**
- Reutilizar la solución hexagonal, persistencia, bitácora, outbox y el agregado `Beca` provistos por `area5-primera-etapa-receptor-otorgamiento`.
- Implementar `SeguimientoAcademico` con `Abrir`, `RecibirReporteDelBecario` y `CorregirReporte`.
- Consumo idempotente de `PeriodoDeReporteAbierto`.
- API del becario para consultar el formulario, entregar y corregir reportes con almacenamiento de constancias en Firebase.

**Non-Goals:**
- Nacimiento y activación de `Beca` desde Programas y consulta de estado para pagos (ya cubiertos en `area5-primera-etapa-receptor-otorgamiento`).
- Traslado de Otorgamiento (HU-34 a HU-39) y comandos directos de HU-45 a HU-48 (segunda etapa).
- Pantallas de Next.js.
- La evaluación de permanencia (HU-54): aquí el reporte `Recibido` solo publica el evento.
- El reporte desde la universidad (HU-52) y la alerta de no entrega (HU-53).

## Decisions

### 1. Servicio base
Reutilizar `src/GestionDeBecas/Ascenso.GestionDeBecas.sln`, `GestionDeBecasDbContext`, bitácora, outbox, `Beca` y pruebas de arquitectura de `area5-primera-etapa-receptor-otorgamiento`. HU-51 incorpora `SeguimientoAcademico`, sus casos de uso, migración incremental y los endpoints del becario.

### 2. Apertura del seguimiento por `PeriodoDeReporteAbierto`
El manejador en el receptor de integración abre un `SeguimientoAcademico` por cada beca `Activa`, `Renovada` o `Suspendida` que cubre el periodo (`IBecasQueries`); es idempotente (clave `BecaId` + `PeriodoAcademico`). El evento trae la fecha límite de entrega. El emisor (Área 3 o Área 7) queda por confirmar (D2): el manejador no depende de quién lo emita.

### 3. Reporte del becario
`SeguimientoAcademico.RecibirReporteDelBecario(datos, constancias, condiciones, hoy)` valida el reporte completo (INV-SEG-01), marca `EntregaTardia` si `hoy` supera la fecha límite sin rechazarlo (INV-SEG-02) y publica `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`). Si la universidad ya certificó los datos académicos (FA-3), el agregado acepta solo las condiciones propias del programa faltantes sin sobrescribir el reporte certificado. `CorregirReporte` reemplaza el reporte solo mientras no esté `Evaluado` y conserva la versión anterior (INV-SEG-04). `Promedio` valida el rango según la escala de la universidad.
Las condiciones del programa salen de `IConfiguracionDelPrograma` (adaptador HTTP hacia el Área 3). Las constancias se guardan con `IAlmacenDeArchivos` (Firebase) y el agregado solo guarda la `ReferenciaDeArchivo`.

### 4. API del becario y autorización
JWT de Keycloak (`AddJwtBearer`); política `Becario` con el claim `becarioId`, que sale del token, nunca de la URL.

| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/reportes/{periodo}` | consulta del formulario (fecha límite, condiciones, reporte certificado si existe) | `Becario` |
| `POST /mi-beca/reportes` | comando `EntregarReporteAcademico` | `Becario` |
| `PUT /mi-beca/reportes/{reporteId}` | comando `CorregirReporte` | `Becario` |

`ResultadoHttp`: `*.AccesoDenegado` → 403; `*.NoEncontrado` → 404; `Concurrencia.Conflicto` → 409; `Validacion.*` → 400; resto de errores de negocio → 422 con `ProblemDetails`.

### 5. Eventos hacia otros servicios
Todos usan el sobre común e incluyen ids y datos mínimos:
- `ReporteAcademicoRecibido` / `ReporteAcademicoTardio`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `origen`, `instante`.
Mientras Otorgamiento permanezca en Programas (primera etapa), Programas puede consumir estos eventos si mantiene el historial de reportes hasta la segunda etapa; una vez trasladado el historial, la proyección queda local en Gestión de la Beca.

### 6. Persistencia incremental
- Migración incremental de EF Core agregando `seguimientos_academicos`, `reportes_academicos` y `periodos_de_reporte` (con índice único `beca_id` + `periodo` y concurrencia optimista con `xmin`).
- Reutiliza `IUnidadDeTrabajo.ConfirmarAsync()` (bitácora inmutable + `outbox_mensajes` en la misma transacción) y `eventos_procesados` de la base creada en `area5-primera-etapa-receptor-otorgamiento`.

## Risks / Trade-offs

- [Emisor de `PeriodoDeReporteAbierto` pendiente de confirmar] → El manejador valida el payload y deduplica por `eventoId` sin acoplarse al origen (D2).
- [Constancias en Firebase] → En desarrollo puede usar almacén local simulado si `FIREBASE_STORAGE_BUCKET` está vacío, igual que en Programas y Postulaciones.

## Migration Plan

Aplicar la migración incremental de HU-51 sobre la base de `area5-primera-etapa-receptor-otorgamiento`. Rollback: revertir la migración incremental eliminando las tablas de seguimiento y reportes académicos.

## Open Questions

- Emisor de `PeriodoDeReporteAbierto` (Área 3 o Área 7) y contrato exacto con la fecha límite (D2).
- Nombres de los claims `becarioId` y `personaId` en Keycloak (Área 7, D7).
- Acceso autenticado de servicio (`Integracion`) a `GET /api/programas/{id}/configuracion` (D5).
