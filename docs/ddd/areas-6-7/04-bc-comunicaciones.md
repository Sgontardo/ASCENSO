# 04 · BC-6.1 Comunicaciones (modelo táctico)

**RF:** RF-29, RF-30, RF-31, RF-32 · **HU:** HU-62, HU-63, HU-64, HU-65, HU-66
**Propósito:** que nadie dependa de revisar la plataforma para enterarse de lo que le pasó y de lo que debe hacer, y que toda duda quede ligada a su expediente y atendida.

El contexto tiene tres módulos con agregados independientes:

| Módulo | Agregados | HU |
|---|---|---|
| Notificaciones | `Notificacion`, `PlantillaDeNotificacion` | HU-62, HU-64 (aviso de asignación) |
| Recordatorios | `Plazo`, `PoliticaDeComunicacion` | HU-63, HU-64 (recordatorios al comité) |
| Consultas | `Consulta` | HU-65, HU-66 |

---

## 1. Agregado `Notificacion`

**Raíz:** `Notificacion` · **Identidad:** `NotificacionId` (Guid)
**Clave de idempotencia:** `(EventoOrigenId, DestinatarioId, TipoDeNotificacion)` — única.

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `NotificacionId` | |
| `Tipo` | `TipoDeNotificacion` (enum del catálogo) | Ej. `DocumentoRechazado`, `OfertaDeBecaEmitida` |
| `EventoOrigen` | `ReferenciaDeEvento` (VO: id, nombre, ocurridoEn) | Para idempotencia y trazabilidad |
| `Destinatario` | `Destinatario` (VO) | PersonaId o UsuarioId, nombre, correo (puede faltar), tipo (Postulante, Becario, Interno, Donante) |
| `Contenido` | `ContenidoDeNotificacion` (VO) | `QueOcurrio` (texto), `AccionEsperada` (VO), `Enlace` (ruta relativa) |
| `ProgramaId` | `ProgramaId?` | Para canales adicionales del programa |
| `Entregas` | lista de `Entrega` (entidad) | Una por canal externo (Correo, SMS…) |
| `CreadaEn` | `DateTimeOffset` | Hora del servidor |
| `LeidaEn` | `DateTimeOffset?` | |
| `Estado` | `EstadoDeNotificacion` | Calculado: ver máquina de estados |

**Entidad `Entrega`:** `Canal`, `EstadoDeEntrega` (Pendiente, Enviada, Fallida), `Intentos` (int), `UltimoError` (texto técnico), `EnviadaEn`.

**Value objects:**

- `AccionEsperada { Descripcion, FechaLimite? }` — `AccionEsperada.Ninguna` es un valor explícito. Si hay `FechaLimite`, la descripción no puede ser "Ninguna".
- `Destinatario { Id, Tipo, Nombre, Correo? }` — `Correo` se valida al crearse (formato); puede ser nulo (FA-4 de HU-62).
- `Canal` — `Plataforma` (siempre, implícito), `Correo` (mínimo, RF-29), `Sms` (si el programa lo activa).

**Comportamiento:**

| Método | Qué hace | Invariantes que protege |
|---|---|---|
| `Crear(evento, destinatario, contenido, canales)` (fábrica) | Crea la notificación Pendiente con una `Entrega` Pendiente por cada canal externo | Contenido con "qué ocurrió" y acción esperada (I-N1); si el destinatario no tiene correo, no se crea entrega de Correo (I-N4) |
| `RegistrarEnvio(canal)` | Marca la entrega Enviada | Solo desde Pendiente o Fallida con reintento |
| `RegistrarFalla(canal, error, maxIntentos)` | Suma un intento; si llega a `maxIntentos` (3 por defecto) la entrega queda Fallida definitiva | No afecta al evento de origen (I-N3) |
| `MarcarLeida(ahora)` | Registra `LeidaEn` | Solo el destinatario; idempotente |

**Máquina de estados (estado agregado de la notificación):**

```mermaid
stateDiagram-v2
    [*] --> Pendiente: Crear
    Pendiente --> Enviada: correo enviado
    Pendiente --> Pendiente: falla con reintentos disponibles
    Pendiente --> Fallida: falla al agotar reintentos
    Pendiente --> Leida: abierta en la plataforma
    Enviada --> Leida: abierta
    Fallida --> Leida: abierta en la plataforma
    Leida --> [*]
```

**Invariantes:**

- **I-N1** Toda notificación dice qué ocurrió y qué acción se espera (o "Ninguna"); si la acción tiene fecha límite, la incluye. (RF-29)
- **I-N2** A lo sumo una notificación por `(evento de origen, destinatario, tipo)`. Un evento repetido no genera otra. (HU-62 FA-5)
- **I-N3** Una falla de envío nunca revierte ni modifica el hecho que originó la notificación; se reintenta en segundo plano. (RD-20)
- **I-N4** Sin correo válido, la notificación existe solo en la plataforma y se avisa al Coordinador del caso. (HU-62 FA-4)
- **I-N5** La notificación al Becario o Postulante nunca incluye datos socioeconómicos; la del comité tampoco (HU-64 paso 1).

## 2. Agregado `PlantillaDeNotificacion`

Texto por `TipoDeNotificacion` y `Canal` con marcadores (`{programa}`, `{fechaLimite}`…). Lo mantiene la Dirección (opcional en la primera versión: pueden venir sembradas). Invariante: cada tipo del catálogo tiene plantilla de Correo y de Plataforma; una plantilla no puede usar marcadores que el tipo no provee.

## 3. Agregado `PoliticaDeComunicacion` (por programa)

| Atributo | Tipo | Defecto | Fuente |
|---|---|---|---|
| `ProgramaId` | identidad | | |
| `AntelacionesDeRecordatorio` | lista de `Antelacion` en días | 7, 2 | RF-30, HU-63 |
| `AntelacionesDelComite` | lista de `Antelacion` en horas | 72, 24 | HU-64 |
| `CanalesAdicionales` | conjunto de `Canal` | vacío | RF-29 |
| `TiempoMaximoSinRespuesta` | días hábiles | 2 | HU-66 FA-1 |

**Comportamiento:** `CambiarAntelaciones(lista)`, `ActivarCanal(canal)`, `DesactivarCanal(canal)`, `CambiarTiempoMaximoSinRespuesta(dias)`.
**Invariantes:** antelaciones positivas, sin repetidos, ordenadas de mayor a menor, máximo 5; un cambio aplica desde el día siguiente (HU-63 FA-2); el canal Correo no se puede desactivar.
Solo el Coordinador responsable del programa o la Dirección pueden cambiarla.

## 4. Agregado `Plazo`

Representa una tarea pendiente de **una** persona con fecha límite. Se abre y se cumple **por eventos** de otras áreas, sin consultar sus bases de datos.

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `PlazoId` | |
| `Tipo` | `TipoDePlazo` | `CierreDeCiclo`, `Subsanacion`, `RespuestaAOferta`, `Compromiso`, `ReporteAcademico`, `VentanaDeRenovacion`, `RevisionDelComite` |
| `Responsable` | `Destinatario` | Quien debe cumplir |
| `Referencia` | `ReferenciaDeExpediente` (tipo + id) | Postulación, oferta, beca, ciclo de evaluación |
| `ProgramaId` | `ProgramaId` | Para leer la política |
| `FechaLimite` | `DateTimeOffset` | Zona horaria de la Fundación |
| `Pendientes` | int | Solo `RevisionDelComite`: evaluaciones Asignadas o En borrador del evaluador |
| `Estado` | `EstadoDePlazo` | Pendiente, Cumplido, Anulado |
| `RecordatoriosEnviados` | conjunto de `Antelacion` | Evita duplicados (HU-63 FA-4) |

**Comportamiento:**

| Método | Qué hace |
|---|---|
| `Abrir(tipo, responsable, referencia, fechaLimite)` (fábrica) | Crea el plazo Pendiente; si ya existe uno abierto para la misma referencia y tipo, actualiza la fecha (por ejemplo, nueva fecha límite tras anular un No elegible) |
| `Cumplir(motivo)` | Pasa a Cumplido (tarea hecha) |
| `Anular(motivo)` | Pasa a Anulado (la tarea dejó de existir: postulación retirada, beca revocada, usuario desactivado) |
| `AjustarPendientes(delta)` | Solo comité: suma asignaciones, resta envíos o anulaciones; si llega a 0 → Cumplido |
| `DebeRecordarse(hoy, antelaciones)` → `Antelacion?` | Devuelve la antelación que corresponde hoy si el plazo sigue Pendiente, aún no se envió y cae en el futuro |
| `RegistrarRecordatorio(antelacion)` | Agrega la antelación a `RecordatoriosEnviados` |

**Invariantes:**

- **I-P1** No se envía recordatorio de un plazo Cumplido o Anulado. (RD-21)
- **I-P2** A lo sumo un recordatorio por `(plazo, antelación)`. (HU-63 FA-4)
- **I-P3** Solo se envían recordatorios cuyo momento cae en el futuro respecto de la creación del plazo. (HU-63 FA-3)
- **I-P4** El recordatorio del comité solo se envía si `Pendientes > 0`; el de 24 horas lleva copia al Coordinador. (HU-64)
- **I-P5** El reporte académico se cumple con el del becario **o** con el de la universidad. (CA-63.5)

**Qué evento abre y qué evento cumple cada plazo** (contrato con otras áreas):

| Tipo de plazo | Destinatario | Se abre con | Se cumple con | Se anula con |
|---|---|---|---|---|
| CierreDeCiclo | Postulante | `PostulacionIniciada` (borrador) ⚠️ | `PostulacionRecibida` | `CicloDePostulacionCerrado` (sin enviar) |
| Subsanacion | Postulante | `DocumentoRechazado` (fecha límite de subsanación) | `DocumentoReemplazado` | `PostulacionRetirada`, `PostulacionNoElegible` |
| RespuestaAOferta | Postulante | `OfertaDeBecaEmitida` | `OfertaDeBecaAceptada`, `OfertaDeBecaRechazada` | `OfertaDeBecaExpirada` |
| Compromiso | Becario | `CompromisoRequerido`, `CompromisoRechazado` | `CompromisoCargado` | `BecaRevocada` |
| ReporteAcademico | Becario | `PeriodoDeReporteAbierto` ⚠️ (fecha límite por periodo) | `ReporteAcademicoRecibido`, `ReporteAcademicoCertificadoPorUniversidad` | `BecaSuspendida` (tipo pausa), `BecaConcluida`, `BecaRevocada` |
| VentanaDeRenovacion | Becario | `VentanaDeRenovacionAbierta` ⚠️ | `RenovacionSolicitada` | Duración cumplida (RD-18), `BecaConcluida`, `BecaRevocada` |
| RevisionDelComite | Miembro del comité | `EvaluadorAsignado` (+1) | `EvaluacionEnviada` (−1) hasta 0 | `EvaluacionAnulada` (−1), `UsuarioDesactivado` |

⚠️ = evento que las HU de las Áreas 1 y 5 no declaran todavía. Ver `09-eventos-de-dominio-e-integracion.md` §4 y `13-decisiones-y-pendientes.md`.

## 5. Agregado `Consulta`

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `ConsultaId` | |
| `Solicitante` | `Participante` (VO: PersonaId, UsuarioId, rol Postulante o Becario) | |
| `Expediente` | `ReferenciaDeExpediente` (VO: tipo Postulación o Beca, id, ProgramaId) | Obligatorio (RF-32) |
| `Asunto` | `Asunto` (VO: 3 a 120 caracteres) | |
| `Mensajes` | lista ordenada de `Mensaje` (entidad) | Al menos uno |
| `Estado` | `EstadoDeConsulta` | Abierta, Respondida, Cerrada |
| `DerivadaA` | `RolInterno?` | Administrador financiero (HU-66 FA-3) |
| `UltimoMensajeDelSolicitanteEn` | `DateTimeOffset` | Para "consulta sin respuesta" |

**Entidad `Mensaje`:** `MensajeId`, `Autor` (`Participante`: solicitante o personal con rol), `Texto` (1 a 4.000 caracteres, no vacío tras recortar espacios), `Adjunto` (`ReferenciaDeArchivo?` en Firebase, PDF/JPG/PNG — RD-01), `EnviadoEn`, `IdCliente` (Guid generado por el navegador para no duplicar al reconectar, HU-65 FA-4).

**Comportamiento:**

| Método | Actor | Efecto | Evento |
|---|---|---|---|
| `Abrir(solicitante, expediente, asunto, texto, adjunto?)` (fábrica) | Postulante/Becario | Estado Abierta con el primer mensaje | `ConsultaAbierta` |
| `EscribirComoSolicitante(texto, idCliente)` | Solicitante | Agrega mensaje; si estaba Respondida → Abierta | `MensajeDeConsultaEnviado`, `ConsultaReabierta` |
| `Responder(personal, texto)` | Coordinador responsable o rol derivado | Agrega mensaje; → Respondida | `ConsultaRespondida` |
| `Derivar(rol)` | Coordinador | Marca `DerivadaA`; sigue ligada al mismo expediente | `ConsultaDerivada` |
| `Cerrar(quien)` | Solicitante o Coordinador | → Cerrada | `ConsultaCerrada` |

```mermaid
stateDiagram-v2
    [*] --> Abierta: Abrir
    Abierta --> Respondida: Responder (Fundación)
    Respondida --> Abierta: Escribir (solicitante)
    Abierta --> Cerrada: Cerrar
    Respondida --> Cerrada: Cerrar
    Cerrada --> [*]
```

**Invariantes:**

- **I-C1** Toda consulta está ligada a **una** postulación o beca **del propio** solicitante. (RF-32, CA-65.5) — la propiedad se verifica con el servicio de autorización antes de llamar a la fábrica.
- **I-C2** Una consulta Cerrada no admite mensajes; para seguir, se abre una nueva sobre el mismo expediente. (CA-65.4)
- **I-C3** No hay mensajes vacíos. (HU-65 FA-5, HU-66 FA-4)
- **I-C4** Solo responden el Coordinador responsable del programa del expediente, su responsable alterno (conflicto) o el rol al que se derivó. (CA-66.4)
- **I-C5** Un mensaje con el mismo `IdCliente` no se agrega dos veces.
- **I-C6** Un Coordinador con conflicto de interés declarado con el solicitante no puede ver ni responder la consulta (la atiende el responsable alterno).

## 6. Servicios de dominio

| Servicio | Responsabilidad |
|---|---|
| `TraductorDeEventosANotificaciones` (ACL) | Con el `CatalogoDeNotificaciones`, convierte un evento de integración en una o más solicitudes de notificación (destinatarios, qué ocurrió, acción esperada, fecha límite, enlace) |
| `ResolutorDeDestinatarios` | Obtiene correo y nombre del destinatario; para "Coordinador del programa" consulta al Área 3 (responsable) y a Identidad y Acceso (responsable alterno si hay conflicto) |
| `ProgramadorDeRecordatorios` | Cada día: por cada `Plazo` Pendiente, con la `PoliticaDeComunicacion` de su programa, decide qué recordatorio corresponde (I-P1 a I-P4) |
| `DetectorDeConsultasSinRespuesta` | Cada hora hábil: consultas Abiertas por más del tiempo máximo (días hábiles) → `ConsultaSinRespuestaDetectada` |
| `CalendarioDeDiasHabiles` | Cuenta días hábiles (lunes a viernes, feriados configurables) |

## 7. Comandos (capa de aplicación)

| Comando | Actor | Agregado | Eventos |
|---|---|---|---|
| `NotificarHito(evento)` | Sistema (manejador de eventos) | Notificacion | `NotificacionCreada` (interno) |
| `EnviarNotificacion(id, canal)` | Sistema (trabajo en segundo plano) | Notificacion | `NotificacionEnviada` / `NotificacionFallida` |
| `MarcarNotificacionLeida(id)` | Destinatario | Notificacion | `NotificacionLeida` |
| `AbrirPlazo` / `CumplirPlazo` / `AnularPlazo` | Sistema (manejadores) | Plazo | `PlazoAbierto`, `PlazoCumplido`, `PlazoAnulado` (internos) |
| `EnviarRecordatoriosDelDia(fecha)` | Sistema (proceso diario) | Plazo | `RecordatorioEnviado`, `RecordatorioAlComiteEnviado` |
| `AvisarAsignacionesAlComite(ciclo, asignaciones)` | Sistema | Notificacion (agrupada por evaluador) | `NotificacionCreada` |
| `ConfigurarPoliticaDeComunicacion(programa, …)` | Coordinador responsable / Dirección | PoliticaDeComunicacion | `PoliticaDeComunicacionCambiada` |
| `AbrirConsulta` | Postulante / Becario | Consulta | `ConsultaAbierta` |
| `EscribirEnConsulta` | Solicitante | Consulta | `MensajeDeConsultaEnviado`, `ConsultaReabierta` |
| `ResponderConsulta` | Coordinador / Adm. financiero (derivada) | Consulta | `ConsultaRespondida` |
| `DerivarConsulta` | Coordinador | Consulta | `ConsultaDerivada` |
| `CerrarConsulta` | Solicitante / Coordinador | Consulta | `ConsultaCerrada` |

## 8. Políticas (reacciones "cuando… entonces…")

| Cuando | Entonces |
|---|---|
| Llega un evento del catálogo | Crear las notificaciones (una por destinatario) y encolar su envío |
| Se crea una notificación y el destinatario está conectado | Empujarla a su centro de notificaciones en tiempo real |
| `NotificacionFallida` sin correo válido | Avisar al Coordinador del caso |
| `ConsultaAbierta` | Notificar al Coordinador responsable (o alterno) |
| `ConsultaRespondida` | Notificar al solicitante y empujar el mensaje en tiempo real |
| `ConsultaSinRespuestaDetectada` | Resaltarla en la bandeja y notificar al Coordinador |
| `EvaluadorAsignado` (lote del ciclo) | Agrupar por evaluador y enviar un solo aviso con cantidad y fecha límite |
| `UsuarioDesactivado` | Anular sus plazos de comité |

## 9. Repositorios y puertos de salida

| Puerto | Tipo | Implementación prevista |
|---|---|---|
| `INotificacionRepository`, `IPlazoRepository`, `IConsultaRepository`, `IPoliticaDeComunicacionRepository`, `IPlantillaRepository` | Repositorio | PostgreSQL, esquema `comunicaciones` |
| `ICanalDeCorreo` | Salida (ACL) | Proveedor SMTP/API de correo |
| `ICanalSms` | Salida (ACL) | Opcional por programa |
| `IEmisorEnTiempoReal` | Salida | WebSocket (centro de notificaciones y consultas) |
| `IColaDeTrabajos` | Salida | Trabajos en segundo plano (envíos, lotes) |
| `IAlmacenDeArchivos` | Salida (ACL) | Firebase Storage (adjuntos de consultas) |
| `IConsultaDeProgramas` | Salida (Cliente/Proveedor) | Área 3: responsable del programa |
| `IServicioDeAutorizacion` | Salida (OHS) | Identidad y Acceso: propiedad del expediente, alcance, conflicto, responsable alterno |
| `IReloj` | Salida | Hora del servidor (para pruebas: reloj fijo) |
| `IBitacora` | Shared Kernel | Auditoría |

## 10. Consultas (lado de lectura)

- Centro de notificaciones del usuario (no leídas primero).
- Bandeja de consultas del Coordinador: filtros por estado, programa; orden: Abiertas primero, luego por tiempo sin respuesta.
- Conversación de una consulta (mensajes en orden).
