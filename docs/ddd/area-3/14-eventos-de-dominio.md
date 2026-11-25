# 14 · Eventos de dominio

*Nombre en pasado · inmutables · llevan los datos de lo ocurrido · quien publica no sabe quién escucha.* Implementados como `record ... : DomainEvent` (HU-26). El agregado los **registra** con `Raise`; la unidad de trabajo, en la misma transacción del cambio, escribe por cada uno una fila de **bitácora** (actor, rol, fecha y hora UTC, agregado, justificación, datos) y un mensaje de **outbox**, que el despachador de Hangfire entrega después (D-A3-01). En la columna "Quién reacciona", "Auditoría" significa que el Área 6 consolida la bitácora del servicio.

Los nombres son los del documento de Avance. Donde otra área usaba un nombre distinto se indica en la última sección.

## Eventos que publica este contexto

| Evento | Agregado | Datos | Quién reacciona |
|---|---|---|---|
| `ProgramaDeBecaRegistrado` | ProgramaDeBeca | ProgramaId, nombre, periodo, cobertura, cupo, presupuesto total, CoordinadorId | Comunicaciones (aviso al Coordinador: completar configuración), Auditoría |
| `ProgramaDeBecaModificado` | ProgramaDeBeca | ProgramaId, valores anteriores y nuevos | Auditoría |
| `CoordinadorDeProgramaAsignado` | ProgramaDeBeca | ProgramaId, anterior, nuevo | Área 7 (alcance del Coordinador), Comunicaciones, Auditoría |
| `CupoDelProgramaAumentado` | ProgramaDeBeca | ProgramaId, cupo anterior y nuevo | Modelo de lectura (HU-32), Área 2 (lista de espera), Auditoría |
| `ConfiguracionDeProgramaGuardada` | ProgramaDeBeca | ProgramaId, ActorId, apartados modificados | Auditoría |
| `ConfiguracionDeProgramaEnviada` | ProgramaDeBeca | ProgramaId, ActorId (Coordinador) | Comunicaciones (aviso a la Dirección), Auditoría |
| `ProgramaDeBecaAprobado` | ProgramaDeBeca | ProgramaId, DecisorId, CoordinadorId, VersionRevisada, Comentario? | **Área 1** (habilita publicar ciclos), Comunicaciones (aviso al Coordinador), Auditoría |
| `ProgramaDeBecaDevuelto` | ProgramaDeBeca | ProgramaId, DecisorId, CoordinadorId, VersionRevisada, Observaciones | Comunicaciones (observaciones al Coordinador), Auditoría |
| `AporteRegistrado` *(HU-29)* | ProgramaDeBeca | ProgramaId, AporteId, DonanteId, PeriodoAcademicoId, Monto, PresupuestoTotal (nuevo) | Modelo de lectura (HU-32), Reportería (Área 6), Auditoría |
| `AporteAjustado` *(HU-29)* | ProgramaDeBeca | ProgramaId, AjusteId, AporteOriginalId, Monto (±), Justificacion, PresupuestoTotal (nuevo) | Modelo de lectura, Reportería, Auditoría (la justificación de la bitácora es la del ajuste) |
| `PresupuestoReservado` | ProgramaDeBeca | ProgramaId, ReservaId, origen, OrigenId, monto, cupo ocupado, disponible resultante | Modelo de lectura (HU-32, en vivo por SignalR), Auditoría |
| `ReservaDePresupuestoRechazada` | ProgramaDeBeca | ProgramaId, origen, OrigenId, monto pedido, disponible, motivo | Auditoría |
| `PresupuestoLiberado` | ProgramaDeBeca | ProgramaId, ReservaId, origen, OrigenId, monto liberado, cupo liberado | Modelo de lectura, **Área 2** (cupo liberado → propone al siguiente), Auditoría (actor Sistema si viene de un proceso) |
| `DesembolsoImputado` / `DesembolsoRevertido` | ProgramaDeBeca | ProgramaId, BecaId, monto, OperacionId | Modelo de lectura, Auditoría |
| `DonanteRegistrado` / `DonanteActualizado` / `DonanteDesactivado` *(HU-29)* | Donante | `DonanteRegistrado`: DonanteId, Tipo. `DonanteActualizado`: DonanteId, contacto anterior y nuevo (la bitácora solo guarda los nombres de los campos que cambiaron). `DonanteDesactivado`: DonanteId | Reportería (contacto del donante), Auditoría (sin identificación, correo ni teléfono) |
| `UniversidadAliadaRegistrada` | UniversidadAliada | UniversidadId, nombre, vigencia, carreras | Área 1 (perfil del postulante), Auditoría |
| `ConvenioRenovado` / `ConvenioVencido` | UniversidadAliada | UniversidadId, ConvenioId, fechas | Área 1 (oculta la universidad para nuevos perfiles), Comunicaciones (Dirección y Coordinadores), Auditoría |
| `CarreraDelConvenioAgregada` / `CarreraDelConvenioRetirada` | UniversidadAliada | UniversidadId, CarreraId | Área 1, Auditoría |
| `CostoDeMatriculaRegistrado` / `CostoDeMatriculaCorregido` | UniversidadAliada | UniversidadId, CarreraId, periodo, monto (anterior y nuevo), Justificacion | Auditoría |
| `CostoDeMatriculaFaltante` | (aplicación, HU-31 FA-3) | UniversidadId, CarreraId, periodo, operación bloqueada | Comunicaciones (alerta a la Dirección), Auditoría |
| `OfertaDeBecaEmitida` | OfertaDeBeca | OfertaId, ProgramaId, CicloId, PostulacionId, PostulanteId, monto por periodo, duración, fecha límite, origen, carta | **Área 1** (postulación → Otorgada) · **Área 2** (sale de la lista de espera) · Comunicaciones ("Oferta de beca para aceptar" con la carta, RF-29) · Auditoría |
| `PostulacionRechazadaPorDobleBeneficio` | (aplicación, HU-34 FA-1) | PostulacionId, beca causante, regla | **Área 1** (postulación → Rechazada), **Área 2** (propone al siguiente), Auditoría |
| `OfertaDeBecaAceptada` | OfertaDeBeca | OfertaId, ProgramaId, PostulacionId, BecarioId, periodo, monto por periodo, duración, condiciones (copia), exige compromiso | **Área 5** (crea la Beca Otorgada; la activa si no exige compromiso) · **este contexto** (reserva pasa a la beca) · Comunicaciones (Postulante, Coordinador, Finanzas) · Auditoría |
| `OfertaDeBecaRechazada` | OfertaDeBeca | OfertaId, PostulacionId, motivo? | **este contexto** (libera la reserva) · **Área 2** (propone al siguiente) · Comunicaciones (Coordinador) · Auditoría |
| `OfertaDeBecaExpirada` | OfertaDeBeca | OfertaId, PostulacionId, fecha límite | **este contexto** (libera la reserva) · **Área 2** · Comunicaciones (Postulante y Coordinador) · Auditoría (actor Sistema) |
| `BecarioHabilitado` | Becario | BecarioId, UsuarioId, PostulanteId | **Área 7** (rol Becario/a), Comunicaciones (pedir datos de pago, HU-40), Auditoría |
| `CompromisoRequerido` | CompromisoDelBecario | CompromisoId, BecaId, BecarioId, fecha límite | Comunicaciones (Becario: debe cargarlo), Auditoría |
| `CompromisoCargado` | CompromisoDelBecario | CompromisoId, versión, archivo | Comunicaciones (Coordinador: por revisar), Auditoría |
| `CompromisoNoEntregadoATiempo` | CompromisoDelBecario | CompromisoId, BecaId, fecha límite | Comunicaciones (alerta al Coordinador), Auditoría (actor Sistema) |
| `CompromisoAprobado` | CompromisoDelBecario | CompromisoId, BecaId, Coordinador | **Área 5** (Beca Otorgada → Activa) · **Área 4** (puede programar) · Comunicaciones (Becario y Finanzas) · Auditoría |
| `CompromisoRechazado` | CompromisoDelBecario | CompromisoId, BecaId, motivo | Comunicaciones (Becario: motivo y fecha para volver a cargar), Auditoría |

## Eventos que consume este contexto

| Evento | Publica | Qué hace aquí |
|---|---|---|
| `RankingEmitido` | Área 2 | Llena la bandeja "Postulaciones seleccionadas" del ciclo (modelo de lectura). |
| `PostulanteDeListaDeEsperaPropuesto` | Área 2 | Agrega la propuesta a la bandeja; habilita emitir la oferta (CA-34.4). |
| `BecaOtorgada`, `BecaActivada` | Área 5 | Cambian el origen de la reserva a la beca y alimentan el historial (HU-39). |
| `BecaSuspendida`, `BecaReactivada`, `BecaRenovada` | Área 5 | Historial y becas vigentes (no doble beneficio). |
| `BecaRevocada`, `BecaConcluida` | Área 5 | `ProgramaDeBeca.Liberar` (lo no desembolsado y el cupo, HU-33 FA-4) + historial. |
| `RenovacionRechazada` | Área 5 | Libera la reserva de la renovación (si el Área 5 no llamó al puerto). |
| `CicloDePostulacionPublicado` / `CicloCerrado` | Área 1 | Saber si el programa tiene un ciclo Abierto (HU-27 FA-6). |

Todos los manejadores de eventos consumidos son **idempotentes**: tabla `eventos_procesados` con el Id del evento.

## Nombres alineados con otras áreas

| Nombre en este contexto (Avance) | Nombre usado antes por otra área | Acción |
|---|---|---|
| `OfertaDeBecaEmitida` | `OfertaEmitida` (Área 2, `03-bounded-context-y-context-map.md`) | El Área 2 adopta el nombre del Avance (D-A3-06). |
| `OfertaDeBecaRechazada` | `OfertaRechazada` (Área 2) | Igual. |
| `OfertaDeBecaExpirada` | `OfertaExpirada` (Área 2) | Igual. |
