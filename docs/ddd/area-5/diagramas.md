# Área 5 · Gestión de Becas

[Índice del área](README.md) · [Integración financiera](../area-4/diagramas.md)

## 1. Mapa de contextos

Gestión mantiene el estado legal de la beca. Tras el corte del otorgamiento, Programas conserva presupuesto, cupos y convenios. Las flechas discontinuas representan eventos.

```mermaid
flowchart LR
    E["2 · Evaluación"] -.->|Resultados| G["5 · Gestión de Becas"]
    G -->|Configuración, reservas y liberaciones| P["3 · Programas"]
    G -->|Autorización y periodos| A["7 · Administración"]
    G -->|Consulta de matrícula y rendimiento| U["Universidades"]
    G -.->|Cambios del estado legal| D["4 · Desembolsos"]
    G -->|Cuotas programadas antes de concluir| D
    D -->|Estado para pagos| G
    G -.->|Hitos y avisos| C["6 · Comunicaciones y Reportería"]
```

## 2. Agregados

El seguimiento se identifica por beca y periodo. Las dependencias discontinuas indican referencias o decisiones que cruzan límites de agregados.

```mermaid
classDiagram
    class Beca {
        <<aggregateRoot>>
        BecaId Id
        EstadoBeca Estado
        PeriodoAcademico PeriodoActual
        long VersionDeEstado
        Activar()
        Suspender()
        Reactivar()
        AprobarRenovacion()
        Revocar()
    }
    class SeguimientoAcademico {
        <<aggregateRoot>>
        Guid BecaId
        string Periodo
    }
    Beca "1" *-- "0..1" Suspension : vigente
    Beca ..> Renovacion : decide
    SolicitudDePausa ..> Beca : BecaId
    SeguimientoAcademico ..> Beca : BecaId
    SeguimientoAcademico "1" *-- "0..*" ReporteAcademico
    SeguimientoAcademico ..> EvaluacionPermanencia : evaluación
    EvaluacionPermanencia ..> ConsecuenciaPropuesta : posible decisión
    ConsecuenciaPropuesta ..> Beca : efectos confirmados
```

## 3. Estados legales

[Reglas de EstadoBeca](../../../src/GestionDeBecas/Ascenso.GestionDeBecas.Domain/CicloDeVida/Becas/EstadoBeca.cs). La renovación puede repetirse. La reactivación de una suspensión vuelve a Activa.

```mermaid
stateDiagram-v2
    [*] --> Otorgada
    Otorgada --> Activa : Activar
    Otorgada --> Revocada
    Activa --> Renovada : Aprobar renovación
    Activa --> Suspendida
    Activa --> Concluida
    Activa --> Revocada
    Renovada --> Renovada : Nuevo periodo
    Renovada --> Suspendida
    Renovada --> Concluida
    Renovada --> Revocada
    Suspendida --> Activa : Reactivar
    Suspendida --> Revocada
    Revocada --> [*]
    Concluida --> [*]
```

## 4. Conclusión automática con Hangfire

Los trabajos recurrentes `gestion-becas-cierre-ventanas` y `gestion-becas-fin-periodo` comparten el [proceso por lotes](../../../src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Mensajeria/ProcesoDeConclusion.cs). Cada candidata tiene su propio ámbito de procesamiento.

```mermaid
sequenceDiagram
    participant H as Hangfire
    participant P as ProcesoDeConclusion
    participant Q as IBecasQueries
    participant C as ProcesarConclusion
    participant X as Calendario, Programas y Desembolsos
    participant R as Repositorios y unidad de trabajo
    H->>P: Ejecutar según cierre de ventana o fin de periodo
    loop Lotes con cursor
        P->>Q: CandidatasAsync
        Q-->>P: Identificadores
        loop Por cada beca
            P->>C: Ejecutar en ámbito propio
            C->>R: Leer estado inicial
            alt Fin de periodo
                C->>X: Verificar fechas y cuotas programadas si aplica
            else Cierre de ventana
                C->>X: Consultar contexto y configuración
            end
            opt Evidencia suficiente
                C->>R: Abrir transacción y releer con bloqueo
                alt Corresponde esperar
                    C->>R: Registrar avance según suspensión o gracia
                else Corresponde concluir
                    C->>R: Guardar beca concluida y eventos para outbox
                end
                C->>R: Confirmar cambios o revertir ante fallo
            end
        end
    end
```

Una consulta financiera no disponible deja el resultado indeterminado. El proceso debe distinguir ese caso de una respuesta que confirma cero cuotas pendientes.

## 5. Adaptadores universitarios y fábrica · HU-52

La [fábrica de infraestructura](../../../src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Universidades/Proveedores.cs) resuelve el proveedor configurado para cada universidad. El caso de uso consume un contrato común y cada adaptador traduce el intercambio HTTP.

```mermaid
classDiagram
    class IFabricaDeProveedores {
        <<interface>>
    }
    class IProveedorEstatusAcademico {
        <<interface>>
    }
    class ProveedorAcademico {
        <<abstract>>
    }
    ConsultarReportesDeUniversidades ..> IFabricaDeProveedores
    ConsultarReportesDeUniversidades ..> IProveedorEstatusAcademico
    IFabricaDeProveedores <|.. FabricaDeProveedoresAcademicos
    FabricaDeProveedoresAcademicos ..> ProveedorUniversidadA : crea
    FabricaDeProveedoresAcademicos ..> ProveedorUniversidadB : crea
    IProveedorEstatusAcademico <|.. ProveedorAcademico
    ProveedorAcademico <|-- ProveedorUniversidadA
    ProveedorAcademico <|-- ProveedorUniversidadB
    ProveedorAcademico ..> HttpClient
```
