# 16 · Consistencia bajo concurrencia

RNF del PRD: *"Dos personas actuando al mismo tiempo sobre el mismo caso no deben producir datos contradictorios."* Y la regla del área: **validar y reservar presupuesto y cupo es una sola operación atómica sobre los datos transaccionales** (RD-12, HU-33).

## Mecanismos

| Mecanismo | Dónde | Por qué |
|---|---|---|
| **Concurrencia optimista** (`xmin` de PostgreSQL como token de EF Core; en `ProgramaDeBeca` hoy es `VersionDeRevision`, HU-28, que funciona igual en SQLite) | Todas las raíces: `ProgramaDeBeca`, `Donante`, `UniversidadAliada`, `OfertaDeBeca`, `CompromisoDelBecario`, `Becario` | Base del equipo (D-A2-05). Si la versión cambió, `DbUpdateConcurrencyException` → la aplicación recarga y reintenta una vez; el agregado decide con el estado nuevo. |
| **Bloqueo pesimista** (`SELECT … FROM programa_de_beca WHERE id = @id FOR UPDATE`) | `IProgramaRepository.ObtenerParaReservarAsync`, usado por reservar, liberar, imputar y revertir desembolsos, y ajustes negativos | HU-33 paso 2 lo pide explícitamente ("el sistema bloquea el presupuesto del programa"). Con optimista, en una convocatoria con muchas ofertas simultáneas casi todas fallarían por versión; con el bloqueo, la segunda **espera**, recalcula y decide (FA-3). |
| **Índices únicos** | `programa_de_beca(periodo_inicio_id, nombre_normalizado)`, `donante(identificacion_fiscal)`, `universidad_aliada(identificacion_legal)`, `costo_de_matricula(universidad_id, carrera_id, periodo_id)`, `oferta_de_beca(postulacion_id) WHERE estado IN ('Emitida','Aceptada')`, `becario(postulante_id)`, `compromiso_del_becario(beca_id)` | Última defensa ante dos inserciones simultáneas; la aplicación verifica antes para dar un mensaje claro. |
| **Operaciones idempotentes** (`OperacionId`) | `Reservar`, `Liberar`, `ImputarDesembolso`, `RevertirDesembolso` | Reintentos del Área 4, procesos interrumpidos (HU-36 FA-3) y entregas repetidas del outbox. |
| **Tabla `eventos_procesados`** | Manejadores de eventos consumidos | El bus entrega "al menos una vez". |
| **Hora del servidor** (`IReloj`, UTC) | Fechas límite de oferta y compromiso | CA-35.4 y CA-36.3: nunca la hora del cliente. |

## Situaciones

| Situación | Qué la resuelve |
|---|---|
| Dos ofertas de 1.000 con disponible 1.500 al mismo tiempo (CA-33.4) | Ambas piden `FOR UPDATE` sobre el mismo programa: la segunda espera, recalcula con la primera ya reservada (disponible 500) y se rechaza. |
| La última plaza de cupo pedida por dos Coordinadores… o por la oferta y una renovación | Mismo programa bloqueado: la renovación no ocupa cupo, la oferta sí; cada una ve el estado de la otra. |
| Un ajuste negativo mientras se emite una oferta (CA-29.5) | Ambos bloquean el programa: el que llega segundo valida "disponible ≥ 0" con el otro aplicado. |
| El postulante acepta a las 23:58 y el proceso de expiración corre a las 00:00 (CA-36.3) | Misma `OfertaDeBeca`: si la aceptación confirmó primero, el proceso la encuentra Aceptada y la omite. Si el proceso tomó la versión antes, falla por concurrencia al guardar, recarga y ve Aceptada. La aceptación compara con la hora del servidor al ejecutarse. |
| El proceso de expiración corre dos veces o se interrumpe (CA-36.4, FA-3) | `Expirar` sobre una Expirada no hace nada; `Liberar` con `OperacionId = OfertaId` no libera dos veces; las notificaciones salen del outbox una sola vez. |
| Doble clic en "Aceptar oferta" (HU-35 FA-5) | Segundo guardado falla por versión o encuentra Aceptada: "la oferta ya fue aceptada". El `Becario` no se duplica (índice único). |
| El Coordinador aprueba el compromiso mientras el Área 5 revoca la beca (HU-38 FA-3) | El handler consulta el estado de la beca antes de aprobar; si la revocación llega entre la consulta y la activación, el Área 5 rechaza `Activar` sobre una beca Revocada y publica su estado; el compromiso queda Aprobado sin efecto (la beca ya no existe para pagos). |
| El becario carga mientras el Coordinador revisa la versión anterior (HU-37 FA-4) | Mismo `CompromisoDelBecario`: En revisión no admite carga; el segundo guardado ve el estado nuevo. |
| Dos Dirección registran el mismo nombre de programa en el mismo periodo (CA-26.3) | Índice único: la segunda inserción falla con `Programa.NombreRepetido`. |
| Se emite una oferta justo cuando el convenio de la universidad vence | La oferta no depende del estado del convenio (FA-5 de HU-30: lo vigente no cambia); el costo de referencia ya está copiado. |

## Transacción que toca dos agregados (excepción justificada)

**HU-34 (emitir oferta)** crea `OfertaDeBeca` y modifica `ProgramaDeBeca` (reserva) en la **misma transacción**. Rompe la regla 3 de la Clase 08 a propósito, porque el Avance exige todo o nada (FA-4, CA-34.7: "no existe oferta, la postulación sigue En evaluación y no hay reserva"). Se acota así:

1. Se genera y guarda la carta en Firebase **antes** de la transacción (I/O lento fuera del bloqueo).
2. Se abre la transacción, se toma el programa `FOR UPDATE`, se reserva, se crea la oferta, se escriben bitácora y outbox, se confirma.
3. Si la transacción falla, se borra la carta (compensación) y se devuelve el error para reintentar.

La aceptación (HU-35) **no** necesita esta excepción para la reserva: la oferta se acepta en su transacción y el manejador de `OfertaDeBecaAceptada` cambia el origen de la reserva (no cambia cifras, así que un retraso no afecta al disponible). Sí crea `Becario` y `CompromisoDelBecario` en la misma transacción que la aceptación, porque son agregados **nuevos** que nacen del mismo hecho (sin competencia por versión).

## Consistencia con otros microservicios

No hay transacciones distribuidas. Lo que cruza servicios va por **outbox** con reintento y manejadores idempotentes:

| Hecho | Consistencia | Riesgo y mitigación |
|---|---|---|
| Postulación → Otorgada (Área 1) tras `OfertaDeBecaEmitida` | Eventual (segundos) | La bandeja del Área 3 marca la postulación como "con oferta" al confirmar; el Área 1 nunca ve una oferta sin reflejar por más de un ciclo del despachador. |
| Beca Otorgada/Activa (Área 5) tras `OfertaDeBecaAceptada` | Eventual | CA-35.1 ("eventos BecaOtorgada y BecaActivada en ese orden") lo cumple el Área 5 en su propia transacción. Mientras tanto, `IEstadoDelCompromiso` y el presupuesto ya reflejan la aceptación. |
| Desembolso (Área 4) | Síncrono por `IPresupuestoProgramaPort.ConfirmarDesembolso` con `OperacionId` | Si el Área 3 no responde, el Área 4 no confirma el pago (RN-04: ningún desembolso supera lo reservado). |
| Lista de espera (Área 2) tras rechazo o expiración | Eventual | La propuesta del siguiente llega con el evento; el cupo ya está libre en el Área 3. |
