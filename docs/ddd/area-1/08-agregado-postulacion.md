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
1. Una postulación vigente (no Retirada) por postulante y ciclo (RD-02).
2. Crear solo con ciclo Abierto; enviar solo mientras el ciclo siga Abierto, con la hora del servidor.
3. Enviar exige todos los obligatorios cargados; los opcionales no bloquean.
4. Al enviar: asigna número, guarda `CopiaPerfil` y conserva la marca de acumulación.
5. Formato PDF/JPG/PNG y tamaño máximo; solo tipos requeridos por el ciclo (RD-01).
6. Con ciclo Cerrado no se carga ni reemplaza por la vía normal; solo se reemplazan Rechazados durante la subsanación.
7. Aprobar/rechazar: solo En verificación, hasta la fecha límite vigente (ciclo o propia), por coordinador responsable sin conflicto de interés; rechazo con motivo no vacío.
8. Cuando todos los obligatorios están Aprobados: documentación verificada.
9. Retiro solo desde Recibida o En verificación; irreversible.
10. Anular No elegible: justificación obligatoria, antes del ranking, destino Admitir o Reabrir (fecha futura).
11. Una postulación No elegible nunca aparece al comité.

## Comportamiento y eventos
| Método | Evento |
|---|---|
| `iniciar(...)` (fábrica) | – (o `PostulacionBloqueadaPorDobleBeneficio` si se impide) |
| `cargarDocumento(tipo, archivo)` | `DocumentoCargado` |
| `reemplazarDocumento(tipo, archivo, ahora)` | `DocumentoReemplazado` |
| `enviar(ahora, perfil)` | `PostulacionRecibida` |
| `pasarAVerificacion()` | `PostulacionEnVerificacion` |
| `aprobarDocumento(tipo, coordinador)` | `DocumentoAprobado` |
| `rechazarDocumento(tipo, motivo, coordinador)` | `DocumentoRechazado` |
| `resolverCompletitud(ahora)` | `PostulacionEnEvaluacion` / `PostulacionNoElegible` |
| `anularNoElegible(justif, destino, fecha?)` | `ResultadoNoElegibleAnulado` |
| `retirar(motivo?)` | `PostulacionRetirada` |
