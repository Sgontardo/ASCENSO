# Design: HU-51 Entregar el reporte académico del periodo

## Context

Ver `proposal.md` (Why) y `specs/seguimiento/spec.md` (requisitos). La solución base y el traslado de otorgamiento corresponden al change de refactorización. El modelo está en `docs/ddd/area-5/`:

- Agregado `Beca` (solo nacimiento y estados en esta HU): `06-agregado-beca.md`.
- Agregado `SeguimientoAcademico`: `07-agregado-seguimiento-academico.md`.
- Términos, VO, eventos, casos de uso, trazabilidad y decisiones: `02`, `08`, `10`, `11`, `13`, `15`.

Restricciones:
- Servicio objetivo `GestionDeBecas`, puerto `5005`. Prefijo propuesto `/api/becas`, base propuesta `ascenso_becas` y esquema `becas`, sujetos a D13.
- Usuarios, roles y 2FA los gestiona Keycloak (Área 7).
- La configuración del programa es del Área 3 (`GET /api/programas/{id}/configuracion`).
- La bitácora la escribe **este servicio** en su transacción; Reportería la consolida (RN-03).
- Coherencia con las áreas 2, 3 y 4: MediatR, behaviors, FluentValidation, `Result<T>`/`Error`, sobre común de integración (`SobreDeEvento`).
- Shared Kernel: `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp`.

## Goals / Non-Goals

**Goals:**
- Reutilizar la solución hexagonal y la infraestructura base de Gestión de la Beca.
- `Beca` con el conjunto completo de estados y la tabla de transiciones (`EstadoBeca.PuedePasarA`), pero con solo `Otorgar` y `Activar` como comportamiento.
- `SeguimientoAcademico` con `Abrir`, `RecibirReporteDelBecario` y `CorregirReporte`.
- Coordinación idempotente del otorgamiento y la activación locales, y consumo idempotente de `PeriodoDeReporteAbierto`.
- Consulta de estado de la beca para el Área 4.

**Non-Goals:**
- Pantallas de Next.js.
- Los comandos directos de HU-45 a HU-48 se coordinan en el change de refactorización y usan la misma máquina de estados de `Beca`.
- La evaluación de permanencia (HU-54): aquí el reporte `Recibido` solo publica el evento.
- El reporte desde la universidad (HU-52) y la alerta de no entrega (HU-53).

## Decisions

La refactorización de otorgamiento provee la solución y los flujos locales de oferta y compromiso. HU-51 incorpora el seguimiento académico y preserva el contrato de lectura de la beca.

### 1. Servicio base

Reutilizar `src/GestionDeBecas/Ascenso.GestionDeBecas.sln`, persistencia, bitácora, outbox y pruebas de arquitectura del change dedicado a la extracción. HU-51 incorpora sus agregados, casos de uso y lecturas.

### 2. `Beca`: nacimiento y estados
- `Beca.Otorgar(datos de OfertaAceptada, ContextoDeDecision)` → `Result<Beca>`; **usa como `BecaId` el que trae `OfertaAceptada`**; una sola beca por `OfertaId` (INV-BEC-13).
- `Beca.Activar(ContextoDeDecision)`: solo desde `Otorgada`; si ya está `Activa`, no hace nada ni publica (INV-BEC-14). Al activar se cuenta el primer periodo cubierto (requisito de HU-51).
- `EstadoBeca` con los seis estados, `EsActivo` y la tabla de transiciones completa de `06`, aunque aquí solo se usen `Otorgada → Activa`. `VersionDeEstado` crece en cada cambio.

### 3. Otorgamiento a partir de la oferta local

La aceptación en Gestión de la Beca coordina `Beca.Otorgar` usando el `becaId` estable, la universidad y las condiciones de la oferta local. La traducción del identificador del periodo usa el contrato de calendario (D1). Repetir la aceptación conserva una sola beca por oferta. Si el compromiso es opcional, la activación es inmediata. La vinculación de la reserva y la coordinación de la escritura local quedan en D12.

### 4. Activación por aprobación del compromiso local

La aprobación coordina `Beca.Activar` por `becaId`. Una repetición sobre la beca activa no publica otro evento. Si se recupera una operación de aprobación cuya beca todavía no está disponible, se conserva pendiente para reintentar activación cuando exista.

### 5. Apertura del seguimiento por `PeriodoDeReporteAbierto`
El manejador abre un `SeguimientoAcademico` por cada beca `Activa`, `Renovada` o `Suspendida` que cubre el periodo (`IBecasQueries`); es idempotente (clave `BecaId` + `PeriodoAcademico`). El evento trae la fecha límite de entrega. El emisor (Área 3 o Área 7) queda por confirmar: el manejador no depende de quién lo emita.

### 6. Reporte del becario
`SeguimientoAcademico.RecibirReporteDelBecario(datos, constancias, condiciones, hoy)` valida el reporte completo (INV-SEG-01), marca `EntregaTardia` si `hoy` supera la fecha límite sin rechazarlo (INV-SEG-02) y publica `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`). Si la universidad ya certificó los datos académicos (FA-3), el agregado acepta solo las condiciones propias del programa faltantes sin sobrescribir el reporte certificado. `CorregirReporte` reemplaza el reporte solo mientras no esté `Evaluado` y conserva la versión anterior (INV-SEG-04). `Promedio` valida el rango según la escala de la universidad.
Las condiciones del programa salen de `IConfiguracionDelPrograma` (adaptador HTTP hacia el Área 3). Las constancias se guardan con `IAlmacenDeArchivos` (Firebase) y el agregado solo guarda la `ReferenciaDeArchivo`.

### 7. Consulta de estado para pagos

La tabla muestra las rutas relativas al prefijo actual `/api/seguimiento` que usan los adaptadores de Desembolsos. D13 define la ruta objetivo y el alias o la actualización coordinada de esos adaptadores.

| Método y ruta relativa al prefijo actual | Contenido | Autorización |
|---|---|---|
| `GET /becas/{becaId}/estado-para-pagos` | `{ becarioId, estado }` con el nombre exacto del estado en texto | `Integracion` |
| `GET /becas/{becaId}` | `becarioId`, `programaId`, `universidadId`, `estado`, `periodo`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `compromisoAprobado`, `versionDeEstado` (respaldo provisional de HU-42) | `Integracion` |

El Área 4 rechaza valores numéricos y falla cerrado, así que el estado se serializa siempre como texto. Lectura sin bloqueo.

### 8. API del becario y autorización
JWT de Keycloak (`AddJwtBearer`); política `Becario` con el claim `becarioId`, que sale del token, nunca de la URL.

| Método y ruta (prefijo objetivo `/api/becas`, sujeto a D13) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/reportes/{periodo}` | consulta del formulario (fecha límite, condiciones, reporte certificado si existe) | `Becario` |
| `POST /mi-beca/reportes` | comando `EntregarReporteAcademico` | `Becario` |
| `PUT /mi-beca/reportes/{reporteId}` | comando `CorregirReporte` | `Becario` |

`ResultadoHttp`: `*.AccesoDenegado` → 403; `*.NoEncontrado` → 404; `Concurrencia.Conflicto` → 409; `Validacion.*` → 400; resto de errores de negocio → 422 con `ProblemDetails`.

### 9. Eventos hacia otros servicios
Todos usan el sobre común e incluyen ids y datos mínimos. Los campos exactos:
- `BecaOtorgada`: `becaId`, `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo` (código), `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante`.
- `BecaActivada`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante`.
- `ReporteAcademicoRecibido` / `ReporteAcademicoTardio`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `origen`, `instante`.
Gestión de la Beca proyecta el historial académico local. Desembolsos consume el periodo en los eventos de beca.

### 10. Persistencia, bitácora y outbox
- Migraciones de EF Core, nunca `EnsureCreated`. Tablas: `becas`, `seguimientos_academicos`, `reportes_academicos`, `ventanas_de_renovacion` y `periodos_de_reporte` (cuando se usen), `bitacora`, `outbox_mensajes`, `eventos_procesados`.
- Concurrencia optimista con `xmin`; `Beca` se lee con `SELECT … FOR UPDATE` cuando un comando la modifica.
- `IUnidadDeTrabajo.ConfirmarAsync()` escribe por cada evento una fila en `bitacora` (con `ContextoDeDecision`) y un mensaje en `outbox_mensajes`, en la misma transacción. Si falla la bitácora, falla la operación. Un disparador y los permisos del usuario de la aplicación impiden `UPDATE` y `DELETE` sobre `bitacora`.
- Despachador Hangfire con entrega "al menos una vez"; los consumidores deduplican por `eventoId`.

## Risks / Trade-offs

- [Periodo sin traducir o datos de origen incompletos] → reconciliar antes de publicar un otorgamiento incompleto (D1).
- [Este change es grande] → solo contiene lo que HU-52 a HU-61 reutilizan.
- [Conmutación de consumidores] → verificar rutas, eventos y lecturas de Desembolsos antes del retiro en Programas (D13).

## Migration Plan

Aplicar las migraciones de HU-51 sobre el servicio base. La migración de datos de otorgamiento y la conmutación corresponden al change de extracción. Antes de activar consumidores, verificar la compatibilidad de las lecturas de Desembolsos, incluidos los caminos `/api/seguimiento/becas/{becaId}` y `/estado-para-pagos` usados actualmente.

## Open Questions

- Contrato de traducción del identificador de periodo y tratamiento de datos históricos incompletos (D1).
- Emisor de `PeriodoDeReporteAbierto` (Área 3 o Área 7) y contrato exacto con la fecha límite.
- Nombres de los claims `becarioId` y `personaId` en Keycloak (Área 7).
- Contrato final de `estado-para-pagos` y de `GET /becas/{becaId}` con el Área 4 (provisional en HU-42).
- Coordinar la confirmación del otorgamiento con la vinculación de reserva (D12).
