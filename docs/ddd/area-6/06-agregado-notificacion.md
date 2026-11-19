# 06 · Agregado `Notificacion` (y `PlantillaDeNotificacion`)

**BC:** Comunicaciones · **RF:** RF-29, RF-31 · **HU:** HU-62, HU-64 (aviso de asignación)
**Propósito:** que nadie dependa de revisar la plataforma para enterarse de lo que le pasó y de lo que debe hacer.

El contexto Comunicaciones tiene tres módulos con agregados independientes:

| Módulo | Agregados | HU | Documento |
|---|---|---|---|
| Notificaciones | `Notificacion`, `PlantillaDeNotificacion` | HU-62, HU-64 (aviso de asignación) | este |
| Recordatorios | `Plazo`, `PoliticaDeComunicacion` | HU-63, HU-64 (recordatorios al comité) | [07](07-agregado-plazo-y-politica-de-comunicacion.md) |
| Consultas | `Consulta` | HU-65, HU-66 | [08](08-agregado-consulta.md) |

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

**Value objects** (detalle en [13](13-value-objects.md)):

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

## 3. Aviso de asignaciones al comité (HU-64)

`AvisarAsignacionesAlComite(ciclo, asignaciones)` reacciona al lote de `EvaluadorAsignado` (Área 2): agrupa por evaluador y crea **una sola** `Notificacion` por evaluador con la cantidad de postulaciones asignadas y la fecha límite. Los recordatorios posteriores al comité los maneja `Plazo` de tipo `RevisionDelComite` ([07](07-agregado-plazo-y-politica-de-comunicacion.md)).

## 4. Políticas

| Cuando | Entonces |
|---|---|
| Llega un evento del catálogo | Crear las notificaciones (una por destinatario) y encolar su envío |
| Se crea una notificación y el destinatario está conectado | Empujarla a su centro de notificaciones en tiempo real |
| `NotificacionFallida` sin correo válido | Avisar al Coordinador del caso |
| `EvaluadorAsignado` (lote del ciclo) | Agrupar por evaluador y enviar un solo aviso con cantidad y fecha límite |

## 5. Consultas (lado de lectura)

- Centro de notificaciones del usuario (no leídas primero).
