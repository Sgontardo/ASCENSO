# Design: HU-42 Programar el calendario de desembolsos

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende `Ascenso.Desembolsos` (HU-40). Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-01 a 03), `08-value-objects.md` y `09-servicios-fabricas-y-repositorios.md` (`PlanificadorDeCalendario`).

Restricciones:
- El monto aprobado del periodo, el programa, la universidad aliada y el compromiso vienen del Área 3; el estado de la beca, del Área 5. Este servicio no los posee.
- Los usuarios y roles los gestiona Keycloak (Área 7); las notificaciones, Comunicaciones (Área 6).

## Goals / Non-Goals

**Goals:**
- Agregado `CalendarioDeDesembolsos` (raíz) con la entidad `Desembolso` y sus invariantes (tope, fechas, solo becas activas).
- Réplica local `becas_para_pagos` alimentada por eventos, para la bandeja y las validaciones.
- Estrategias por modalidad (OCP) para proponer el calendario.

**Non-Goals:**
- Confirmar pagos (HU-43), fallidos y devueltos (HU-44), efecto de suspender, reactivar y revocar (HU-45, 47, 48).
- Pantallas de Next.js.
- Calcular el monto aprobado del periodo: lo entrega el Área 3.

## Decisions

### 1. `CalendarioDeDesembolsos` como raíz del agregado
Un calendario por beca y periodo (`becaId` + `periodo`). La raíz protege la suma de todos los desembolsos, algo que un `Desembolso` aislado no puede garantizar. Métodos (devuelven `Result`):
- `static Result<CalendarioDeDesembolsos> Programar(CondicionesParaProgramar, MontoAprobado, PeriodoAcademico, ModalidadDePago, IReadOnlyList<DesembolsoPropuesto>, ahora)`.
- `Result AgregarDesembolso(CondicionesParaProgramar, Dinero, DateTimeOffset fecha, Destinatario, ahora)`.

`CondicionesParaProgramar` (VO) lo arma el handler: estado de la beca, compromiso exigido/aprobado, datos de pago disponibles y universidad aliada. Errores en `CalendarioErrors`: `Calendario.BecaNoActiva`, `Calendario.CompromisoNoAprobado`, `Calendario.SinDatosDePago`, `Calendario.TopeExcedido` (con el máximo disponible), `Calendario.FechaFueraDelPeriodo`, `Calendario.MontoNoPositivo`.
**Invariantes:** INV-CAL-01 `Σ(Programado + Detenido + Pagado) ≤ monto aprobado`, INV-CAL-02, INV-CAL-03. Eventos: `CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado` (por cada uno).
**Patrones:** Aggregate, Factory Method, Value Object (`Dinero`, `PeriodoAcademico`, `Destinatario`, `ModalidadDePago`), Domain Events, Result.

### 2. Estrategias por modalidad (Strategy, OCP)
`IEstrategiaDeCalendario { ModalidadDePago Modalidad; Proponer(MontoAprobado, PeriodoDelCalendario, Destinatario) }` con tres implementaciones (`Mensual`, `PorSemestre`, `PagoDirectoALaUniversidad`). `PlanificadorDeCalendario` recibe todas por constructor y elige por modalidad. Las cuotas se calculan con `decimal` y la última absorbe el redondeo.
**Alternativa:** un `switch` sobre la modalidad. Se descarta porque agregar una modalidad obligaría a modificar el planificador.

### 3. Réplica local de las becas
Tabla `becas_para_pagos` (`beca_id` PK, `becario_id`, `programa_id`, `universidad_id`, `estado`, `monto_aprobado_del_periodo`, `periodo`, `compromiso_exigido`, `compromiso_aprobado`, `version_de_estado`, `actualizada_en`), alimentada por manejadores de eventos del Área 5 (`BecaOtorgada`, `BecaActivada`, `BecaRenovada`; los cambios de estado los agregan las HU-45, 47 y 48). `compromiso_exigido` viene en `BecaOtorgada` y `compromiso_aprobado` se deduce de `BecaActivada`. Los manejadores son idempotentes (`eventos_procesados`) y descartan eventos con `version_de_estado` más vieja.
Sirve para la bandeja y para validar al programar (que no mueve dinero). `IBecaOtorgadaPort.Obtener(becaId)` queda como respaldo HTTP por acordar (correspondería al Área 5 como dueña de `Beca`, ya que el Área 3 no posee la entidad `Beca`, D-A3-03).
**Alternativa:** consultar siempre al Área 3 y al Área 5 por HTTP. Se descarta porque la bandeja necesita listar y filtrar muchas becas.

### 4. Casos de uso, autorización y endpoints
Comando `ProgramarCalendario`, `AgregarDesembolsoAlCalendario` y consultas `ObtenerBecasPorProgramar` y `ProponerCalendario`. Behaviors de la HU-40 (`RegistroTecnico`, `Validacion`, `Transaccion`). La política `AdministradorFinanciero` exige el rol y `amr` con `otp`.

| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `GET /becas-por-programar?periodo=` | `ObtenerBecasPorProgramar` | `AdministradorFinanciero` |
| `POST /becas/{becaId}/calendario/propuesta` `{ modalidad }` | `ProponerCalendario` | `AdministradorFinanciero` |
| `POST /becas/{becaId}/calendario` `{ modalidad, desembolsos: [] }` | `ProgramarCalendario` | `AdministradorFinanciero` |
| `POST /becas/{becaId}/calendario/desembolsos` | `AgregarDesembolsoAlCalendario` | `AdministradorFinanciero` |

`ResultadoHttp` traduce `Calendario.*` a `422` (con `ProblemDetails` que incluye el máximo disponible en `TopeExcedido`), `409` por concurrencia y `403` por rol.

### 5. Aviso al Becario de la HU-40 FA-4 y de la FA-3
- `RegistrarDatosDePago` (HU-40) consulta `ICalendarioDeDesembolsosQueries.TodosVanALaUniversidad(becaId)` y, si es verdadero, responde con el aviso en lugar de registrar.
- Si faltan datos de pago al programar (FA-3), el handler publica `BecarioDebeRegistrarDatosDePago` para que Comunicaciones lo notifique.

### 6. Persistencia, bitácora y notificación
Migración: `calendarios_de_desembolsos` (`calendario_id`, `beca_id`, `periodo`, `modalidad`, `monto_aprobado`, `moneda`), `desembolsos` (`desembolso_id`, `calendario_id`, `monto`, `fecha_programada`, `destinatario_tipo`, `destinatario_id`, `estado`, `desembolso_origen_id`), `becas_para_pagos`; clave única (`beca_id`, `periodo`) y `xmin` en el calendario. La bitácora y el outbox son los de la HU-40; el aviso al Becario se publica por outbox solo si el calendario se confirmó.

## Risks / Trade-offs

- [Los nombres y el contenido de los eventos del Área 5 no están acordados] → los manejadores traducen en un solo lugar (`BecaEventosAdapter`) y la réplica aísla al resto del servicio.
- [La réplica puede estar desactualizada] → programar no mueve dinero, así que es aceptable; los pagos (HU-43) hacen además una consulta síncrona.
- [Dos Administradores programan la misma beca a la vez] → clave única (`beca_id`, `periodo`) y `xmin`: uno gana, el otro recibe `409`.
- [Cuotas con decimales] → se usa `decimal` y la última cuota absorbe la diferencia.

## Migration Plan

Migración que agrega las tablas de calendario, desembolsos y réplica. Rollback: revertir la migración.

## Open Questions

- Contrato de eventos del Área 5 (`BecaOtorgada`, `BecaActivada`, `BecaRenovada`) con monto aprobado, programa, universidad y `compromisoExigido`, aislado en `BecaEventosAdapter`; y confirmación de respaldo HTTP `IBecaOtorgadaPort` en el Área 5 (`SEGUIMIENTO_URL`).
- Incorporación de `BecarioDebeRegistrarDatosDePago` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`, donde hoy se usa `BecaActivada` para pedir datos de pago).
- Contrato HTTP de `IConsultaDePeriodo` con Calendario Académico (Área 7, `AREA7_CALENDARIO_URL`, `area-7/10` §4): hoy el Área 1 solo consume `{ codigo }`, pero Desembolsos necesita también `fechaInicio` y `fechaFin` para `PlanificadorDeCalendario` e `INV-CAL-02` (mientras tanto, adaptador simulado en `Development` y pruebas).
- Contratos provisionales: `GET api/seguimiento/becas/{becaId}` (detalle de la beca; respaldo de la réplica) y `GET api/calendario/periodos/por-codigo/{codigo}` + `periodo-actual` con `fechaInicio`/`fechaFin` (el Área 1 ya usa `periodos/{id}` por Guid, de ahí el prefijo `por-codigo/`). Pendiente confirmar con las Áreas 5 y 7.
- Moneda del monto aprobado (decisión 1 del DDD del Área 4): se asume moneda configurable por defecto para `Dinero` hasta confirmar con el profesor; asimismo queda pendiente confirmar la decisión 3 (`Detenido` dentro del tope `INV-CAL-01`, que hoy ya aplica el spec).
- Nomenclatura de puertos: se mantienen separados `ICalendarioDesembolsosRepository` (agregado) e `ICalendarioDeDesembolsosQueries` (lecturas CQRS), coherente con `IDatosDePagoRepository` / `IDatosDePagoQueries`.