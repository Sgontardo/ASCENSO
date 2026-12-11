# Design: HU-46 Alertar la fecha de revisión de una suspensión

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende `Ascenso.Desembolsos` y reutiliza lo ya construido: el patrón de consumo idempotente de eventos de estado de la beca (HU-45, lado financiero), la réplica `becas_para_pagos`, la bitácora, el outbox, los behaviors y Hangfire.

Restricciones:
- **Cada área es un microservicio.** `Ascenso.GestionDeBecas` es el dueño de la suspensión (este change agrega allí `Beca.PosponerRevisionDeSuspension` y su endpoint por acuerdo A2); `Ascenso.Desembolsos` solo reacciona a sus eventos sin transacciones compartidas.
- El Coordinador responsable del programa y los nombres del becario y del programa se consultan por `IContextoDeBecaPort` (el adaptador consulta por programaId al Área 3 para obtener el programa y su coordinador, y por personaId al servicio dueño del perfil para el nombre del becario; acordar las operaciones internas y sus permisos antes de conectar el adaptador).
- Los correos los envía Comunicaciones (Área 6); los roles y la verificación en dos pasos, Keycloak (Área 7).
- Es un proceso en segundo plano: no hay un usuario actor, el actor de la bitácora es el sistema.

## Goals / Non-Goals

**Goals:**
- Agregado `RevisionDeSuspension` con la política de avisos (primer aviso, repetición, escalamiento) probada sin base de datos (TDD).
- Proceso diario robusto: independiente por suspensión, idempotente por día y que se recupera de una caída.
- Panel de alertas del Coordinador con alcance por programa.
- Operación `Beca.PosponerRevisionDeSuspension` y endpoint del Coordinador en `Ascenso.GestionDeBecas` (acuerdo A2) publicando `FechaDeRevisionModificada`.

**Non-Goals:**
- Reactivar o revocar la beca (HU-47, HU-48).
- El envío real de correos (Área 6) y la resolución de los destinatarios de la Dirección (Comunicaciones los obtiene por rol).
- Recordatorios antes del vencimiento (RF-30, Área 6).

## Decisions

### 1. El proceso vive en `Ascenso.Desembolsos`
El documento del Área 4 incluye la HU-46 y este servicio ya mantiene los datos de la suspensión (motivo, acción esperada, fecha de revisión, tipo) para la HU-49. Lo que cambia la decisión es que la **operación de posponer la fecha** modifica la suspensión y pertenece a Seguimiento: aquí llega como evento.
**Alternativa:** implementar todo en Seguimiento, que es el dueño de la suspensión. Es arquitectónicamente más limpia y evita duplicar el estado de la suspensión; se descarta de momento por ser la HU asignada al Área 4. Pasarla a Seguimiento solo cambia el servicio: el agregado y las pruebas se trasladan tal cual.

### 2. Agregado `RevisionDeSuspension`
Identidad `SuspensionId` (viene del evento). Estado: `BecaId`, `ProgramaId`, `TipoDeSuspension`, `Motivo`, `FechaDeRevision?` (`null` = indefinida), `SuspendidaDesde`, `Estado` (Vigente, Resuelta), `AvisosEnviados`, `UltimoAvisoEn` (DateOnly?), `VersionDeEstado`. Métodos (devuelven `Result`):
- `static Result<RevisionDeSuspension> Registrar(SuspensionId, BecaId, ProgramaId, TipoDeSuspension, motivo, FechaDeRevision?, DateTimeOffset suspendidaDesde, versionDeEstado)`.
- `Result<DecisionDeAviso> RegistrarAvisoSiCorresponde(DateOnly hoy, PoliticaDeAvisos politica, DateTimeOffset ahora)`:
  - No avisa si está Resuelta, si es indefinida o si `hoy < FechaDeRevision`.
  - Primer aviso: cuando `AvisosEnviados == 0` y `hoy ≥ FechaDeRevision` (también con atraso).
  - Siguientes: cuando `hoy ≥ UltimoAvisoEn + IntervaloEnDias`.
  - Nunca dos avisos el mismo día.
  - Al avisar: incrementa el contador, fija `UltimoAvisoEn = hoy` y registra `RevisionDeSuspensionVencida(suspensionId, becaId, programaId, tipo, numeroDeAviso, informarADireccion, diasSuspendida, fechaDeRevision)`, con `informarADireccion = numeroDeAviso ≥ politica.AvisoDesdeElCualEscala`.
- `Result PosponerRevision(FechaDeRevision nueva, versionDeEstado)`: solo si está Vigente (`RevisionDeSuspension.YaResuelta` si no); reinicia `AvisosEnviados` y `UltimoAvisoEn`. Acepta una fecha sobre una suspensión indefinida.
- `Result Resolver(versionDeEstado)`: idempotente.

`PoliticaDeAvisos` (VO): `IntervaloEnDias = 7`, `AvisoDesdeElCualEscala = 3`, ambos configurables (`AvisosDeSuspension:*`).
**Invariantes:** un aviso por día como máximo; el contador solo crece al avisar; resuelta no avisa.
**Patrones:** Aggregate, Factory Method, Value Object, Domain Events, Result.

### 3. Eventos que consume (contrato con Seguimiento)
Todos con `becaId`, `versionDeEstado` e `instante`.
| Evento | Datos | Efecto |
|---|---|---|
| `BecaSuspendida` | `suspensionId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision?`, `revisionIndefinida` | `Registrar` (ignora si ya existe) |
| `FechaDeRevisionModificada` | `suspensionId`, `programaId`, `nuevaFecha` | `PosponerRevision` |
| `BecaReactivada` | — | `Resolver` la suspensión Vigente de la beca |
| `BecaRevocada` o `BecaConcluida` | — | `Resolver` la suspensión Vigente de la beca |

Los contratos de `BecaSuspendida` y `FechaDeRevisionModificada` están alineados con `docs/ddd/area-4/10-eventos-de-dominio.md` y `docs/ddd/area-5/10-eventos-de-dominio.md`.
La tabla `eventos_procesados` usa la clave `(manejador, evento_id)` (creada así desde HU-45), porque `BecaSuspendida` lo consumen dos manejadores (réplica de la HU-45 y esta HU).
Defensa contra el desorden: la consulta diaria, el comando de aviso y el panel exigen que la réplica esté Suspendida y que su suspensionId coincida con el de la revisión. El comando vuelve a verificar la identidad al guardar el aviso en su transacción. Ordenar los eventos de cada revisión por versión; conservar una modificación si aún falta el alta de su suspensión, e ignorar una modificación obsoleta o de una suspensión resuelta. Resolver también al concluir la beca.

### 4. Proceso diario
`AlertarRevisionesDeSuspensionService` (Application), disparado por un trabajo recurrente de Hangfire a la hora configurada (`AVISOS_HORA`) en la zona horaria de la Fundación (`FUNDACION_ZONA_HORARIA`). Con `hoy = IReloj.Hoy()`:
1. `IRevisionesDeSuspensionQueries.CandidatasParaAviso(hoy, politica)` devuelve los ids de las suspensiones Vigentes con fecha de revisión ≤ hoy y beca Suspendida en la réplica con el mismo suspensionId, y sin aviso de hoy.
2. Por cada id envía el comando `RegistrarAvisoDeRevisionVencida(suspensionId)` por MediatR, de modo que **cada suspensión corre en su propia transacción** (con `TransaccionBehavior`) y una falla no detiene las demás.
El actor de la bitácora y del contexto es `ActorDelSistema` (implementación de `IUsuarioActual` para trabajos en segundo plano).

### 5. `RegistrarAvisoDeRevisionVencidaHandler`
1. Carga el agregado con `IRevisionDeSuspensionRepository`.
2. Llama a `RegistrarAvisoSiCorresponde`; si es `NoAvisar`, termina sin cambios.
3. Si avisa, obtiene `IContextoDeBecaPort.Obtener(becaId)` → coordinador responsable, nombre del becario y nombre del programa. Si falla, el handler devuelve error y la transacción se revierte (el contador no sube).
4. Guarda la alerta del panel (`alertas_de_revision_de_suspension`: suspensión, coordinador, programa, número de aviso, nombres, motivo, `generada_en`) y el agregado.
`IUnidadDeTrabajo` escribe la bitácora (`RevisionDeSuspensionVencida`) y el mensaje de outbox en la misma transacción.
**Patrones:** Adapter / ACL (`IContextoDeBecaPort`).

### 6. Notificación y enlace
El mensaje de outbox lleva los datos del aviso y el enlace a la beca (`ENLACE_BECA_PLANTILLA`, por ejemplo `{FRONTEND_URL}/seguimiento/becas/{becaId}`). Comunicaciones envía el correo al Coordinador y, si `informarADireccion`, también a la Dirección (por rol). Si el tipo es pausa solicitada, el mensaje pide verificar el estatus académico.

### 7. Panel y autorización
Consulta de solo lectura: `ObtenerAlertasDeRevisionDeSuspension`, con `IRequiereProgramaACargo` y el `AlcanceDelProgramaBehavior`; solo devuelve alertas de suspensiones Vigentes que coincidan con el suspensionId de la réplica, por lo que las resueltas desaparecen sin escribir nada más.
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `GET /alertas/revision-de-suspension` | consulta `ObtenerAlertasDeRevisionDeSuspension` | `Coordinador` (rol `Coordinador` + `amr` con `otp` y alcance por programa, provisional hasta alinear con Área 7 / `Ascenso.Seguridad`) |
El trabajo diario y los consumidores de eventos no se exponen por HTTP.

### 8. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)
- Endpoint: `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` (`Coordinador` + 2FA + alcance por programa). Payload: `{ nuevaFecha, justificacion }`.
- Handler `PosponerRevisionDeSuspension`: verifica conflicto de interés (`IConflictoDeInteresPort`), bloquea `Beca`, valida `nuevaFecha` futura (acepta pasar de indefinida a fecha futura) y `ContextoDeDecision` (INV-BEC-12), invoca `Beca.PosponerRevisionDeSuspension` y publica `FechaDeRevisionModificada(becaId, suspensionId, programaId, nuevaFecha, versionDeEstado, instante)` por outbox.

## Risks / Trade-offs

- [Duplicamos el estado de la suspensión (Seguimiento lo posee)] → está limitado a lo necesario para avisar y se alimenta solo de eventos; la fuente de verdad sigue siendo Seguimiento.
- [Eventos perdidos o atrasados] → entrega "al menos una vez", versión de estado y la verificación contra la réplica antes de avisar.
- [El Coordinador responsable no se obtiene] → el aviso se reintenta cada corrida y queda log técnico; si persiste, hay que definir un plan (Open Questions).
- [Cambio de día y zona horaria] → todo se calcula con `IReloj.Hoy()` en la zona horaria configurada.
- [La alerta guarda el nombre del becario y del programa] → solo nombres (sin identificación ni datos de pago); política de retención pendiente de acordar con el Área 6.
- [Reiniciar la cuenta al posponer es un supuesto] → decisión nuestra, no del documento; se confirma con el profesor.

## Migration Plan

Migración que agrega `revisiones_de_suspension` (`suspension_id` PK, `beca_id`, `programa_id`, `tipo`, `motivo`, `fecha_de_revision`, `suspendida_desde`, `estado`, `avisos_enviados`, `ultimo_aviso_en`, `version_de_estado`; índice por estado y fecha de revisión; `xmin`), `alertas_de_revision_de_suspension` y el cambio de clave de `eventos_procesados` a `(manejador, evento_id)`. Rollback: revertir la migración.

## Open Questions

- Quién es el "Coordinador responsable" cuando un programa tiene varios coordinadores o ninguno asignado, y cómo se resuelve `IContextoDeBecaPort` por `becaId` (hoy el Área 3 no expone ese contrato; además, en el Área 7 el alcance del Coordinador no viaja en claims del JWT sino en `GET /autorizacion/contexto/{usuarioId}`, D-A7-06).
- Incorporación de `RevisionDeSuspensionVencida` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`) y política de retención de las alertas con el Área 6.
- Ruta del enlace a la beca (la define el frontend).
- Hora del día y zona horaria del proceso.
- Si al posponer la revisión debe reiniciarse la cuenta de avisos y si una suspensión indefinida puede recibir una fecha.
- Qué hacer cuando el Coordinador nunca decide: el documento solo pide escalar a la Dirección desde el tercer aviso.
