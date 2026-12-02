# 08 – Agregado Postulación

**Raíz:** `Postulacion` (HU-05 a HU-13)

```mermaid
classDiagram
  class Postulacion{
    PostulacionId id
    NumeroPostulacion numero
    PostulanteId postulanteId
    CicloId cicloId
    EstadoPostulacion estado
    boolean conAcumulacion
    CopiaPerfil copiaPerfil
    MotivoNoElegible motivoNoElegible
    FechaLimite subsanacionPropia
    long version
  }
  class DocumentoPostulacion{ TipoDocumento tipo; boolean obligatorio; EstadoDocumento estado }
  class VersionDocumento{ int numero; ReferenciaArchivo archivo; Instant cargadaEn; MotivoRechazo motivo }
  class CambioDeEstado{ Estado anterior; Estado nuevo; Instant fecha; Actor actor }
  Postulacion *-- "0..*" DocumentoPostulacion
  DocumentoPostulacion *-- "1..*" VersionDocumento
  Postulacion *-- "0..*" CambioDeEstado
```

## Etapas
Antes de enviarse, la postulación está **en preparación** (no es un estado del PRD, se muestra como «No enviada»). Si el ciclo cierra sin envío, queda **sin efecto**.

## Máquina de estados
```mermaid
stateDiagram-v2
  [*] --> EnPreparacion
  EnPreparacion --> Recibida : enviar (ciclo Abierto, obligatorios cargados)
  EnPreparacion --> SinEfecto : cierre del ciclo
  Recibida --> EnVerificacion : cierre del ciclo
  Recibida --> Retirada : retiro
  EnVerificacion --> EnEvaluacion : completitud OK
  EnVerificacion --> NoElegible : documentación incompleta
  EnVerificacion --> Retirada : retiro
  NoElegible --> EnEvaluacion : anular - admitir
  NoElegible --> EnVerificacion : anular - reabrir subsanación
  EnEvaluacion --> Otorgada : Área 2/3
  EnEvaluacion --> Rechazada : Área 2
```
Retirada es terminal. No se salta etapas (RN-26).

## Documentos
`Cargado → Aprobado | Rechazado`. Un reemplazo crea una nueva versión (Cargado) y conserva las anteriores, incluidas las rechazadas con su motivo.

## Invariantes
1. Una postulación vigente por postulante y ciclo. Retirada y SinEfecto quedan fuera del índice único parcial (RD-02, RD-116).
2. Crear y enviar dentro de [apertura, cierre) con hora del servidor. Ambas operaciones comparan el perfil actual con la elegibilidad heredada del ciclo (RD-118).
3. Enviar exige una versión vigente para todos los documentos obligatorios. Los opcionales no bloquean.
4. El envío conserva la acumulación y guarda la copia cifrada del perfil y el número anual (RD-117). El bloqueo de fila serializa las operaciones sobre una postulación (RD-119).
5. Solo se cargan tipos requeridos por el ciclo. PDF, JPG y PNG exigen firma, extensión y MIME compatibles. El límite por defecto es 5 MB (RD-01, RD-120).
6. La carga ordinaria exige que la hora del servidor esté dentro de la ventana. Después del envío solo se permite reemplazar un tipo que ya tenga una versión vigente. Cada reemplazo conserva las versiones anteriores (RD-121). Tras el cierre, solo la subsanación permite reemplazar documentos rechazados.
7. El coordinador responsable sin conflicto de interés puede decidir sobre una versión vigente Cargada mientras la postulación está En verificación y antes del límite propio o, si falta, el del ciclo. La decisión es definitiva para esa versión. El rechazo requiere de 1 a 500 caracteres tras recortar espacios (RD-126 a RD-128).
8. Cuando todos los obligatorios están Aprobados: documentación verificada.
9. Retiro solo desde Recibida o En verificación; irreversible.
10. El coordinador responsable puede anular No elegible antes de la emisión del ranking (RD-132). Registra una justificación de hasta 1 000 caracteres y elige Admitir a evaluación o Reabrir subsanación. Reabrir exige una fecha propia futura (RD-133) y conserva todas las versiones de documentos. Si la reevaluación vuelve a dejar la postulación No elegible, se permite otra anulación con nueva justificación (RD-134).
11. Una postulación No elegible nunca aparece al comité.

## Comportamiento y eventos
| Método | Evento |
|---|---|
| `iniciar(...)` (fábrica) | `PostulacionIniciada` por outbox. Si se impide por doble beneficio, se registra `PostulacionBloqueadaPorDobleBeneficio` en bitácora. |
| `cargarDocumento(tipo, archivo)` | `DocumentoCargado` |
| `reemplazarDocumento(tipo, archivo, ahora)` | `DocumentoReemplazado` |
| `SubsanarDocumento` | `DocumentoReemplazado` para la versión rechazada o `DocumentoCargado` para el obligatorio faltante durante una reapertura (RD-129) |
| `enviar(ahora, perfil)` | `PostulacionRecibida` |
| `pasarAVerificacion()` | `PostulacionEnVerificacion` |
| `aprobarDocumento(tipo, coordinador)` | `DocumentoAprobado` |
| `rechazarDocumento(tipo, motivo, coordinador)` | `DocumentoRechazado` |
| `resolverCompletitud(ahora)` | `PostulacionEnEvaluacion` / `PostulacionNoElegible` |
| `anularNoElegible(justif, destino, fecha?)` | `ResultadoNoElegibleAnulado` |
| `retirar(motivo?)` | `PostulacionRetirada` con estado previo, actor, fecha y aviso al coordinador si estaba En verificación. |

### Retiro voluntario

Una postulación Retirada conserva su expediente y su historial. El índice de postulaciones vigentes excluye Retirada, así que el titular puede iniciar otra mientras el ciclo admita envíos (RD-136). Un borrador En preparación queda Sin efecto al cierre si el titular lo abandona (RD-137).
