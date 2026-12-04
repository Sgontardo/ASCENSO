# 14 · Eventos de dominio

*Nombre en pasado · inmutables · llevan los datos de lo ocurrido · quien publica no sabe quién escucha.* Implementados como `record ... : DomainEvent` (HU-26). El agregado los **registra** con `Raise`; la unidad de trabajo, en la misma transacción del cambio, escribe por cada uno una fila de **bitácora** (actor, rol, fecha y hora UTC, agregado, justificación, datos) y un mensaje de **outbox**, que el despachador de Hangfire entrega después (D-A3-01). En la columna "Quién reacciona", "Auditoría" significa que el Área 6 consolida la bitácora del servicio.

Los nombres son los del documento de Avance. Donde otra área usaba un nombre distinto se indica en la última sección.

## Eventos que publica este contexto

| Evento | Agregado | Datos | Quién reacciona |
|---|---|---|---|
| `ProgramaDeBecaRegistrado` | ProgramaDeBeca | ProgramaId, CoordinadorId | Comunicaciones (aviso al Coordinador: completar configuración), Auditoría |
| `ProgramaDeBecaModificado` | ProgramaDeBeca | ProgramaId, nombres y cupos anterior y nuevo | Modelo de lectura (HU-32), auditoría |
| `CoordinadorDeProgramaAsignado` | ProgramaDeBeca | ProgramaId, anterior, nuevo | Área 7 (alcance del Coordinador), Comunicaciones, Auditoría |
| `ConfiguracionDeProgramaGuardada` | ProgramaDeBeca | ProgramaId, ActorId, apartados modificados | Auditoría |
| `ConfiguracionDeProgramaEnviada` | ProgramaDeBeca | ProgramaId, ActorId (Coordinador) | Comunicaciones (aviso a la Dirección), Auditoría |
| `ProgramaDeBecaAprobado` | ProgramaDeBeca | ProgramaId, DecisorId, CoordinadorId, VersionRevisada, Comentario? | **Área 1** (habilita publicar ciclos), Comunicaciones (aviso al Coordinador), Auditoría |
| `ProgramaDeBecaDevuelto` | ProgramaDeBeca | ProgramaId, DecisorId, CoordinadorId, VersionRevisada, Observaciones | Comunicaciones (observaciones al Coordinador), Auditoría |
| `AporteRegistrado` *(HU-29)* | ProgramaDeBeca | ProgramaId, AporteId, DonanteId, PeriodoAcademicoId, Monto, PresupuestoTotal (nuevo) | Modelo de lectura (HU-32), Reportería (Área 6), Auditoría |
| `AporteAjustado` *(HU-29)* | ProgramaDeBeca | ProgramaId, AjusteId, AporteOriginalId, Monto (±), Justificacion, PresupuestoTotal (nuevo) | Modelo de lectura, Reportería, Auditoría (la justificación de la bitácora es la del ajuste) |
| `PresupuestoDelProgramaActualizado` *(HU-32)* | Proyector del modelo de lectura (aplicación) | ProgramaId, CoordinadorId, total, comprometido, desembolsado, disponible, cupo, cupo disponible | Servicio de notificaciones (SignalR al grupo del programa, CA-32.4) |
| `PresupuestoReservado` *(HU-33)* | ProgramaDeBeca | ProgramaId, ReservaId, origen, OrigenId, PeriodoAcademicoId, monto, disponible y cupo disponible resultantes | Modelo de lectura (HU-32, en vivo por SignalR), Auditoría |
| `ReservaDePresupuestoRechazada` *(HU-33)* | ProgramaDeBeca | ProgramaId, origen, OrigenId, monto pedido, disponible, cupo disponible, motivo (`PresupuestoInsuficiente`, `SinCupoDisponible`) | Auditoría |
| `PresupuestoLiberado` *(HU-33)* | ProgramaDeBeca | ProgramaId, ReservaId, origen, OrigenId, monto liberado, disponible resultante | Modelo de lectura, Auditoría (actor Sistema si viene de un proceso). Solo lo publica el Área 3, también cuando libera por `DesembolsoCancelado` del Área 4. |
| `DesembolsoImputado` / `DesembolsoRevertido` | ProgramaDeBeca | ProgramaId, BecaId, monto, OperacionId | Modelo de lectura, Auditoría |
| `DonanteRegistrado` / `DonanteActualizado` / `DonanteDesactivado` *(HU-29)* | Donante | `DonanteRegistrado`: DonanteId, Tipo. `DonanteActualizado`: DonanteId, contacto anterior y nuevo (la bitácora solo guarda los nombres de los campos que cambiaron). `DonanteDesactivado`: DonanteId | Reportería (contacto del donante), Auditoría (sin identificación, correo ni teléfono) |
| `UniversidadAliadaRegistrada` *(HU-30)* | UniversidadAliada | UniversidadId, nombre, ConvenioId, inicio, fin, carreras `[{carreraId, nombre}]`. Sin contacto ni cuenta. | Área 1 (perfil del postulante), Auditoría |
| `ConvenioRenovado` / `ConvenioVencido` *(HU-30)* | UniversidadAliada | Renovado: UniversidadId, ConvenioId, ConvenioAnteriorId, inicio, fin. Vencido: UniversidadId, ConvenioId, fin, **ProgramaIds** (actor `Sistema`). | Área 1 (oculta la universidad para nuevos perfiles), Comunicaciones (Dirección y Coordinadores de esos programas), Auditoría |
| `CarreraDelConvenioAgregada` / `CarreraDelConvenioRetirada` *(HU-30)* | UniversidadAliada | UniversidadId, CarreraId, nombre | Área 1, Auditoría |
| `DatosBancariosDeLaUniversidadCambiados` *(HU-30)* | UniversidadAliada | UniversidadId, banco, cuenta enmascarada (`****1234`) | Área 4 (pago directo, HU-42), Auditoría |
| `CostoDeMatriculaRegistrado` / `CostoDeMatriculaCorregido` *(HU-31)* | UniversidadAliada | Registrado: UniversidadId, PeriodoAcademicoId, costos `[{carreraId, monto}]`. Corregido: UniversidadId, CarreraId, PeriodoAcademicoId, MontoAnterior, MontoNuevo, Justificacion. | Auditoría (bitácora con la justificación), integración por outbox |
| `PostulacionRechazadaPorDobleBeneficio` *(HU-34)* | (aplicación, HU-34 FA-1) | PostulacionId, PostulanteId, ProgramaId, CicloId, regla (A o B), programa de la beca vigente | Área 1 (postulación → Rechazada, motivo "no doble beneficio"), Auditoría |
| `CostoDeMatriculaFaltante` *(HU-34)* | (aplicación, HU-31 FA-3) | UniversidadId, CarreraId, periodo, operación bloqueada | Comunicaciones (alerta a la Dirección), Auditoría |
| `OfertaEmitida` | OfertaDeBeca | OfertaId, ProgramaId, CicloId, PostulacionId, PostulanteId, monto por periodo, duración, **FechaLimite** (para aceptar o rechazar; el Área 6 programa el recordatorio), origen, carta | **Área 1** (postulación → Otorgada) · **Área 2** (sale de la lista de espera) · Comunicaciones ("Oferta de beca para aceptar" con la carta, RF-29) · Auditoría |
| `PostulacionRechazadaPorDobleBeneficio` | (aplicación, HU-34 FA-1) | PostulacionId, beca causante, regla | **Área 1** (postulación → Rechazada), Auditoría |
| `OfertaAceptada` *(HU-35, implementado)* | OfertaDeBeca | OfertaId, ProgramaId, PostulacionId, BecarioId, periodo, monto por periodo, duración, condiciones (copia), exige compromiso | **Área 5** (crea la Beca Otorgada; la activa si no exige compromiso) · **este contexto** (reserva pasa a la beca) · Comunicaciones (Postulante, Coordinador, Finanzas) · Auditoría |
| `OfertaRechazada` *(HU-35, implementado)* | OfertaDeBeca | OfertaId, PostulacionId, motivo? | **este contexto** (libera la reserva) · **Área 2** (propone al siguiente) · Comunicaciones (Coordinador) · Auditoría |
| `OfertaExpirada` *(HU-36)* | OfertaDeBeca | OfertaId, PostulacionId, fecha límite | **este contexto** (libera la reserva) · **Área 2** · Comunicaciones (Postulante y Coordinador) · Auditoría (actor Sistema) |
| `BecarioHabilitado` *(HU-35, implementado)* | Becario | BecarioId, UsuarioId, PostulanteId | **Área 7** (rol Becario/a), Comunicaciones (pedir datos de pago, HU-40), Auditoría |
| `CompromisoRequerido` *(HU-35, implementado)* | CompromisoDelBecario | CompromisoId, BecaId, BecarioId, **FechaLimite** (para cargar el compromiso; el Área 6 programa el recordatorio) | Comunicaciones (Becario: debe cargarlo), Auditoría |
| `CompromisoCargado` *(HU-37)* | CompromisoDelBecario | CompromisoId, versión, archivo | Comunicaciones (Coordinador: por revisar), Auditoría |
| `CompromisoNoEntregadoATiempo` *(HU-37)* | CompromisoDelBecario | CompromisoId, BecaId, fecha límite | Comunicaciones (alerta al Coordinador), Auditoría (actor Sistema) |
| `CompromisoAprobado` *(HU-38)* | CompromisoDelBecario | CompromisoId, BecaId, Coordinador | **Área 5** (Beca Otorgada → Activa) · **Área 4** (puede programar) · Comunicaciones (Becario y Finanzas) · Auditoría |
| `CompromisoRechazado` *(HU-38)* | CompromisoDelBecario | CompromisoId, BecaId, motivo | Comunicaciones (Becario: motivo y fecha para volver a cargar), Auditoría |

## Avisos de Programas y persistencia en el outbox

Los cinco avisos que invocan `INotificador` ya cuentan con un evento en el outbox de Programas. `NotificadorAdapter` conserva en memoria el texto de esos avisos y escribe en el log. El mensaje persistido lleva el hecho de negocio y sus identificadores. La prueba `AvisosDeRegistroYRevision_QuedanEnElOutboxDelPrograma` realiza las operaciones por HTTP y comprueba los cinco tipos en PostgreSQL.

| Aviso | Destinatario de la llamada local | Evento en el outbox | Datos útiles para preparar el aviso |
|---|---|---|---|
| Registro del programa (HU-26) | Coordinador asignado | `ProgramaDeBecaRegistrado` | `programaId` y `coordinadorId`. El nombre del programa y la acción están en la llamada local. |
| Cambio de Coordinador (HU-26 y HU-27) | Nuevo Coordinador | `CoordinadorDeProgramaAsignado` | `programaId`, `coordinadorAnteriorId` y `coordinadorNuevoId`. |
| Envío o reenvío de configuración (HU-27) | Dirección | `ConfiguracionDeProgramaEnviada` | `programaId` y `actorId` del Coordinador que envió. El destinatario se resuelve por rol. |
| Aprobación de la configuración (HU-28) | Coordinador responsable | `ProgramaDeBecaAprobado` | `programaId`, `coordinadorId` y comentario opcional. La acción de publicar convocatorias se deriva del tipo de evento. |
| Devolución de la configuración (HU-28) | Coordinador responsable | `ProgramaDeBecaDevuelto` | `programaId`, `coordinadorId` y `observaciones`. |

| Avisos que usan el outbox | Eventos de origen |
|---|---|
| Convenio vencido y costo de matrícula faltante | `ConvenioVencido`, `CostoDeMatriculaFaltante`. |
| Oferta emitida, aceptada, rechazada o expirada | `OfertaEmitida`, `OfertaAceptada`, `OfertaRechazada`, `OfertaExpirada`. La oferta emitida incluye la fecha límite para programar un recordatorio. |
| Entrega, revisión y vencimiento del compromiso | `CompromisoRequerido`, `CompromisoCargado`, `CompromisoAprobado`, `CompromisoRechazado`, `CompromisoNoEntregadoATiempo`. El compromiso requerido incluye la fecha límite. |
| Actualización de cifras en pantallas abiertas (HU-32) | `PresupuestoDelProgramaActualizado`, destinado al flujo de SignalR. |

La persistencia del mensaje y su entrega se comprueban por separado. Con `EVENTOS_DESTINOS` configurado, Hangfire despacha por HTTP y reintenta los fallos. El publicador actual no adjunta JWT. Cada evento sin destino queda pendiente, sin consumir intentos. Al configurar destinos y reiniciar el servicio, el próximo despacho puede entregar los mensajes pendientes. El canal específico de Postulaciones puede entregar sus propios eventos aunque la lista general esté vacía. La recepción y entrega final del aviso quedan fuera de esta verificación de Programas.

## Eventos que consume este contexto

| Evento | Publica | Qué hace aquí |
|---|---|---|
| `RankingEmitido` | Área 2 | Llena la bandeja "Postulaciones seleccionadas" del ciclo (modelo de lectura). |
| `PostulanteDeListaDeEsperaPropuesto` | Área 2 | Agrega la propuesta a la bandeja; habilita emitir la oferta (CA-34.4). |
| `BecaOtorgada`, `BecaActivada` | Área 5 | Cambian el origen de la reserva a la beca y alimentan el historial (HU-39). |
| `BecaSuspendida`, `BecaReactivada`, `BecaRenovada` | Área 5 | Historial y becas vigentes (no doble beneficio). |
| `BecaRevocada`, `BecaConcluida` | Área 5 | `ProgramaDeBeca.Liberar` (lo no desembolsado y el cupo, HU-33 FA-4) + historial. |
| `RenovacionRechazada` | Área 5 | Libera la reserva de la renovación (si el Área 5 no llamó al puerto). |
| `CicloDePostulacionPublicado` / `CicloDePostulacionCerrado` | Área 1 | Saber si el programa tiene un ciclo Abierto (HU-27 FA-6). |
| `DesembolsoPagado`, `DesembolsoDevuelto` | Área 4 | Imputan o revierten el desembolso en el presupuesto del programa (`Desembolsado`). |
| `DesembolsoCancelado` | Área 4 | Libera lo que quedaba reservado y publica `PresupuestoLiberado`. |

Todos los manejadores de eventos consumidos son **idempotentes**: tabla `eventos_procesados` con el `eventoId` del sobre.

## Sobre de los eventos

Los eventos viajan por HTTP con el sobre del Área 2 (`src/Evaluacion`, `Mensajeria/Publicadores.cs`), acordado por todas las áreas el 25-nov:

```json
{
  "eventoId":    "uuid único (clave para descartar duplicados)",
  "tipo":        "OfertaEmitida",
  "origen":      "Ascenso.Programas",
  "ocurridoEn":  "2026-12-01T14:03:00+00:00",
  "correlacion": "id de la operación que lo originó",
  "contenido":   { "...": "datos del evento en camelCase, enums como texto, ids como uuid" }
}
```

## Nombres alineados con otras áreas

Unificación de nombres de eventos acordada por las 7 áreas (25-nov, ver D-A3-06):

1. **El Área 2 define los nombres.** Si el Área 2 publica o consume un evento, todas las áreas usan su nombre exacto.
2. **Si el Área 2 no usa el evento, manda el área que lo publica.** Quien lo consume adopta ese nombre.
3. **El sobre es el del Área 2** (sección anterior).

| Antes en este contexto | Ahora | Por qué |
|---|---|---|
| `OfertaDeBecaEmitida` | `OfertaEmitida` | Nombre del Área 2, que lo consume (regla 1). |
| `OfertaDeBecaRechazada` | `OfertaRechazada` | Igual. |
| `OfertaDeBecaExpirada` | `OfertaExpirada` | Igual. |
| `OfertaDeBecaAceptada` | `OfertaAceptada` | El Área 2 no lo usa, pero es de la misma familia: las cuatro ofertas siguen el mismo patrón. |
| `CicloCerrado` (consumido) | `CicloDePostulacionCerrado` | Lo publica el Área 1 con ese nombre (regla 2). |
| `DesembolsoConfirmado` (consumido) | `DesembolsoPagado` | Lo publica el Área 4 con ese nombre (regla 2). |
| Área 2 como consumidor de `PresupuestoLiberado`, `ProgramaDeBecaModificado` y `PostulacionRechazadaPorDobleBeneficio` | Sin el Área 2 | El Área 2 solo propone al siguiente con `OfertaRechazada`, `OfertaExpirada` y `BecaRevocada`. |
