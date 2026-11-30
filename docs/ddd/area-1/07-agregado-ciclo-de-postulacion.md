# 07 – Agregado Ciclo de Postulación

**Raíz:** `CicloPostulacion` (HU-03, HU-04)

```mermaid
classDiagram
  class CicloPostulacion{
    CicloId id
    ProgramaBecaId programaId
    PeriodoAcademicoId periodoId
    VentanaCiclo ventana
    Cupo cupo
    CriteriosAdicionales criterios
    EstadoCiclo estado
    boolean cierreProcesado
    boolean subsanacionProcesada
  }
  class VentanaCiclo{ Instant apertura; Instant cierre; Instant limiteSubsanacion }
  class DocumentoRequerido{ TipoDocumento tipo; boolean obligatorio }
  CicloPostulacion *-- VentanaCiclo
  CicloPostulacion *-- "1..*" DocumentoRequerido
```

## Estados
```mermaid
stateDiagram-v2
  [*] --> Programado
  [*] --> Abierto : apertura inmediata
  Programado --> Abierto : llega la apertura
  Abierto --> Cerrado : llega el cierre
```

## Invariantes
1. Programa en estado Vigente (aprobado por Dirección); el coordinador es el responsable del programa.
2. Apertura no en el pasado (salvo apertura inmediata, **RD-109**); apertura < cierre < fecha límite de subsanación. La admisión de envíos se evalúa como `apertura ≤ ahora < cierre` (**RD-113**).
3. Cupo > 0 y ≤ cupo disponible del programa consultado al publicar/modificar (**RD-112**: cupo − ofertas vigentes − becas vigentes).
4. La constancia de inscripción o admisión es obligatoria. Cada tipo de documento aparece una vez (**RD-111**).
5. Sin otro ciclo del mismo programa con ventana `[apertura, cierre)` superpuesta (**RD-110**).
6. Al publicar se copia la configuración aprobada de universidades, carreras, cobertura, duración y condiciones de permanencia.
7. El promedio mínimo opcional se admite entre 0 y 20. El umbral de ingreso opcional debe ser mayor que cero (**RD-114**). Ambos se publican como criterios informativos.
8. Solo se edita en Programado y antes de la hora de apertura (RD-04, RN-14). `Abrir` y `Cerrar` son idempotentes.

## Comportamiento
| Método | Evento |
|---|---|
| `publicar(...)` | `CicloDePostulacionPublicado` |
| `modificar(...)` | `CicloDePostulacionModificado` |
| `abrir(ahora)` | `CicloDePostulacionAbierto` |
| `cerrar(ahora)` | `CicloDePostulacionCerrado` |
| `admiteEnvio(ahora)` | – |

## Lectura (HU-04)
Modelo `ConvocatoriaAbiertaView`: solo ciclos Abiertos, ordenados por cierre más próximo; programa, cobertura, período, universidades y carreras, cierre, cupo, criterios, documentos y fecha de subsanación. Si no hay ninguno, muestra los Programados con su apertura. Si el postulante tiene perfil, indica si su universidad y carrera son elegibles y, si no, oculta la acción Postular.
