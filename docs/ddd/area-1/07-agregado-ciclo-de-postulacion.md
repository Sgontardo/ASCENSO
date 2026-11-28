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
2. Apertura no en el pasado; apertura < cierre < fecha límite de subsanación.
3. Cupo > 0 y ≤ cupo disponible del programa (cupo − ofertas vigentes − becas vigentes).
4. Al menos un documento obligatorio.
5. Sin otro ciclo del mismo programa con ventana superpuesta.
6. Universidades, carreras, cobertura y duración se heredan del programa aprobado y no se editan.
7. Criterios adicionales: promedio mínimo y umbral de ingreso; se publican pero el sistema no los verifica.
8. Solo se edita en Programado; en Abierto o Cerrado no se cambian fechas, cupo ni documentos (RD-04, RN-14).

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
