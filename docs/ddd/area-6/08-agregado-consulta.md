# 08 · Agregado `Consulta`

**BC:** Comunicaciones · **RF:** RF-32 · **HU:** HU-65, HU-66
**Propósito:** que toda duda de un postulante o becario quede ligada a su expediente y sea atendida por quien corresponde.

## 1. Estructura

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

## 2. Comportamiento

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

## 3. Invariantes

- **I-C1** Toda consulta está ligada a **una** postulación o beca **del propio** solicitante. (RF-32, CA-65.5) — la propiedad se verifica con el servicio de autorización del Área 7 antes de llamar a la fábrica.
- **I-C2** Una consulta Cerrada no admite mensajes; para seguir, se abre una nueva sobre el mismo expediente. (CA-65.4)
- **I-C3** No hay mensajes vacíos. (HU-65 FA-5, HU-66 FA-4)
- **I-C4** Solo responden el Coordinador responsable del programa del expediente, su responsable alterno (conflicto) o el rol al que se derivó. (CA-66.4)
- **I-C5** Un mensaje con el mismo `IdCliente` no se agrega dos veces.
- **I-C6** Un Coordinador con conflicto de interés declarado con el solicitante no puede ver ni responder la consulta (la atiende el responsable alterno, Área 7).

## 4. Servicios de dominio que la usan

| Servicio | Responsabilidad |
|---|---|
| `ResolutorDeDestinatarios` | Para "Coordinador del programa" consulta al Área 3 (responsable) y al Área 7 (responsable alterno si hay conflicto) |
| `DetectorDeConsultasSinRespuesta` | Cada hora hábil: consultas Abiertas por más del tiempo máximo (días hábiles, de `PoliticaDeComunicacion`) → `ConsultaSinRespuestaDetectada` |

## 5. Políticas

| Cuando | Entonces |
|---|---|
| `ConsultaAbierta` | Notificar al Coordinador responsable (o alterno) |
| `ConsultaRespondida` | Notificar al solicitante y empujar el mensaje en tiempo real |
| `ConsultaDerivada` | Avisar al Administrador financiero |
| `ConsultaSinRespuestaDetectada` | Resaltarla en la bandeja y notificar al Coordinador |

## 6. Consultas (lado de lectura)

- Bandeja de consultas del Coordinador: filtros por estado, programa; orden: Abiertas primero, luego por tiempo sin respuesta.
- Conversación de una consulta (mensajes en orden).
