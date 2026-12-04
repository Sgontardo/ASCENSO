# 10 · Agregado CompromisoDelBecario (core)

**HU:** HU-37, HU-38 · **RF:** RF-17 · **Directriz del profesor (22-oct):** el compromiso **no** es firma electrónica ni lectura automática del PDF; basta un "check" marcado tras verificar. Aquí ese check es la aprobación explícita del Coordinador, y el booleano que consumen los demás contextos es `HabilitaDesembolsos`.

## Estado

`CompromisoId`, `BecaId`, `BecarioId`, `OfertaId`, `ProgramaId`, `CoordinadorId` (responsable al momento de crearlo), `TextoDeObligaciones` (copia del texto configurado en HU-27), `FechaLimiteDeEntrega`, `Versiones[]`, `EstadoCompromiso`, `AlertaDeVencimientoEmitida`, `Version`.

| Entidad hija | Atributos |
|---|---|
| `VersionDelCompromiso` | `Numero`, `Archivo` (`ReferenciaDeArchivo` en Firebase), `CargadaEn`, `Resultado?` (`Aprobada` / `Rechazada`), `MotivoDeRechazo?`, `RevisadaPor?`, `RevisadaEn?` |

Solo existe si el programa exige compromiso (CA-37.5). Nace al aceptar la oferta, en la misma transacción (HU-35 FA-1).

## Transiciones

```mermaid
stateDiagram-v2
    [*] --> Pendiente : Requerir (HU-35 FA-1)
    Pendiente --> EnRevision : Cargar (HU-37)
    EnRevision --> Aprobado : Aprobar (HU-38)
    EnRevision --> Rechazado : Rechazar con motivo (HU-38 FA-1)
    Rechazado --> EnRevision : Cargar nueva versión (HU-37 FA-2)
    Aprobado --> [*]
```

| Desde \ Acción | Cargar | Aprobar | Rechazar | Alertar vencimiento |
|---|:-:|:-:|:-:|:-:|
| **Pendiente** | ✔ | ✘ (CA-38.5) | ✘ | ✔ (una vez) |
| **En revisión** | ✘ (FA-4) | ✔ | ✔ con motivo | ✘ |
| **Rechazado** | ✔ (nueva versión) | ✘ | ✘ | ✔ (una vez) |
| **Aprobado** | ✘ | ✘ | ✘ | ✘ |

Pasada la fecha límite **el becario todavía puede cargar** mientras el Coordinador no decida dar de baja la beca (HU-37 FA-3). La baja es una revocación con causa "compromiso no entregado" que ejecuta el Área 5 (HU-48, RD-15).

## Comportamiento

| Método | Parámetros clave | Evento | HU |
|---|---|---|---|
| `Requerir` (fábrica) *(HU-35, implementado)* | `becaId`, `becarioId`, `ofertaId`, `programaId`, `coordinadorId`, texto, `diasParaEntregar`, `ahora` | `CompromisoRequerido` | HU-35 FA-1 |
| `Cargar` *(HU-37, implementado)* | `becarioId` (dueño), `ReferenciaDeArchivo` (ya validado: formato y tamaño, RD-01), `ahora` | `CompromisoCargado` | HU-37 |
| `Aprobar` *(HU-38, implementado)* | `coordinadorId` (responsable, sin conflicto), `ahora` | `CompromisoAprobado` | HU-38 |
| `Rechazar` *(HU-38, implementado)* | `coordinadorId`, `MotivoDeRechazo` (no vacío), `ahora` | `CompromisoRechazado` | HU-38 FA-1 |
| `AlertarVencimiento` *(HU-37, implementado)* | `ahora` | `CompromisoNoEntregadoATiempo` | HU-37 FA-3, CA-37.4 |
| `HabilitaDesembolsos` *(HU-37, implementado)* | — | — | RN-17, CA-37.3, CA-38.2 |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-COM-01 | Solo el becario dueño carga; solo con el compromiso Pendiente o Rechazado. | HU-37 precondición, FA-4 | `Compromiso.NoEsDelBecario`, `Compromiso.EnRevision` |
| INV-COM-02 | Solo se aprueba o rechaza un compromiso En revisión. | CA-38.5 | `Compromiso.NoEstaEnRevision` |
| INV-COM-03 | Rechazar exige motivo. | CA-38.4 | `Compromiso.MotivoObligatorio` |
| INV-COM-04 | Las versiones anteriores se conservan; no se borran ni se reemplazan. | CA-37.2 | — (solo se agregan) |
| INV-COM-05 | `HabilitaDesembolsos` es verdadero **solo** si el estado es Aprobado. | RN-17, CA-37.3 | — |
| INV-COM-06 | Aprobado es definitivo. | HU-38 | `Compromiso.YaAprobado` |
| INV-COM-07 | La alerta de vencimiento se emite una sola vez. | HU-37 FA-3, idempotencia | — |

## Qué pasa al aprobar

La beca no es de esta área. Al aprobar, en la misma transacción se registra `CompromisoAprobado` y se deja en el outbox para el Área 5, que ejecuta `Beca.Activar` (Otorgada → Activa) y registra `BecaActivada` (HU-38 paso 5). Si la beca ya no está Otorgada (fue revocada mientras tanto), el Área 5 no la activa y responde con su estado (HU-38 FA-3); el Área 3 lo sabe **antes** de aprobar porque consulta `IConsultaEstadoBeca` en la aplicación, y si la beca no está Otorgada no aprueba. Notificaciones: al Becario (beca activa) y al Administrador financiero (puede programar desembolsos).

Para el Área 4, la consulta `IEstadoDelCompromiso.HabilitaDesembolsos(becaId)` devuelve:

| Situación | Resultado |
|---|---|
| La oferta aceptada de la beca indica que el compromiso es opcional | `true` |
| Compromiso Aprobado | `true` |
| Compromiso obligatorio ausente, Pendiente, En revisión o Rechazado | `false` |
| Identificador de beca sin oferta aceptada en Programas | HTTP 404 |

La oferta aceptada conserva la obligación aplicable a la beca. La consulta evalúa ese requisito de desembolso. El Área 4 verifica las demás condiciones de pago.
