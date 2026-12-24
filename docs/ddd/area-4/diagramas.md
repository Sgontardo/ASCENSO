# Área 4 · Desembolsos y pagos

[Índice del área](README.md) · [Casos de uso](11-casos-de-uso.md)

## 1. Mapa de contextos

Las líneas continuas representan consultas o solicitudes. Las discontinuas indican hechos publicados de forma asíncrona. Cada contexto persiste su propia información.

```mermaid
flowchart LR
    P["3 · Programas y fondos"]
    D["4 · Desembolsos"]
    G["5 · Gestión de Becas"]
    A["7 · Administración"]
    C["6 · Comunicaciones y Reportería"]
    D -->|Convenio y datos de pago institucionales| P
    D -->|Consulta de estado antes de pagar| G
    G -->|Consulta de cuotas programadas| D
    G -.->|Activación, suspensión, reactivación y cierre| D
    D -->|Autorización y calendario académico| A
    D -.->|Avisos de revisión y operaciones financieras| C
```

## 2. Límites de los agregados

Las tres raíces se relacionan por identificadores. La cuenta vigente puede cambiar sin alterar la evidencia enmascarada del pago ya confirmado.

```mermaid
classDiagram
    class CalendarioDeDesembolsos {
        <<aggregateRoot>>
        BecaId BecaId
        PeriodoAcademico Periodo
        Dinero MontoAprobadoDelPeriodo
        ConfirmarPago()
        RegistrarFalla()
        RegistrarDevolucion()
        DetenerProgramados()
        ReanudarDetenidos()
    }
    class Desembolso {
        DesembolsoId Id
        Dinero Monto
        DateOnly FechaProgramada
        EstadoDesembolso Estado
    }
    class DatosDePagoDelBecario {
        <<aggregateRoot>>
        BecarioId BecarioId
        Registrar()
        Modificar()
    }
    class RevisionDeSuspension {
        <<aggregateRoot>>
        Guid SuspensionId
        Guid BecaId
        RegistrarAvisoSiCorresponde()
        PosponerRevision()
        Resolver()
    }
    CalendarioDeDesembolsos "1" *-- "0..*" Desembolso
    DatosDePagoDelBecario "1" *-- "1" DatosBancarios
    DatosBancarios *-- TitularDeLaCuenta
    CalendarioDeDesembolsos ..> DatosDePagoDelBecario : BecarioId
    RevisionDeSuspension ..> CalendarioDeDesembolsos : BecaId
```

## 3. Estados del desembolso

[Transiciones autorizadas en el dominio](../../../src/Desembolsos/Ascenso.Desembolsos.Domain/Calendario/EstadoDesembolso.cs). Programado, Detenido y Pagado cuentan contra el tope del periodo (INV-CAL-01). Una devolución requiere evidencia de pago.

```mermaid
stateDiagram-v2
    [*] --> Programado
    Programado --> Pagado : Confirmar
    Programado --> Fallido : Registrar falla
    Programado --> Detenido : Suspender
    Programado --> Cancelado : Cancelar
    Pagado --> Devuelto : Registrar devolución
    Detenido --> Programado : Reanudar
    Detenido --> Cancelado : Cerrar
    Fallido --> Cancelado : Sustituir o cancelar
    Devuelto --> Cancelado : Sustituir o cancelar
    Cancelado --> [*]
```

La reprogramación conserva el origen de la cuota sustituta. El desembolso fallido o devuelto nunca regresa directamente a Programado (INV-CAL-07 y 08).

## 4. OTP de doble paso · HU-41 y HU-43

El titular modifica su cuenta en HU-41. Finanzas confirma una cuota en HU-43. La huella vincula el desafío a los datos de la operación.

```mermaid
sequenceDiagram
    actor U as Titular o Finanzas
    participant D as Desembolsos
    participant O as IServicioOtp
    participant G as Gestión de Becas
    participant R as Agregado y persistencia
    U->>D: 1. Solicitar operación con sus datos
    D->>D: Validar entrada y calcular huella
    D->>O: Solicitar desafío vinculado a la operación
    O-->>D: Identificador de desafío
    D-->>U: Solicitar código
    U->>D: 2. Confirmar con datos, desafío y código
    D->>D: Reconstruir huella y validar condiciones
    D->>O: Validar comprobante
    alt Código inválido, agotado o vencido
        O-->>D: Error OTP
        D-->>U: Rechazar sin registrar el cambio
    else Comprobante válido
        O-->>D: Aceptado
        opt HU-43
            D->>G: Consultar estado legal de la beca
            G-->>D: Estado actual
        end
        alt Operación permitida
            D->>R: Modificar cuenta o confirmar desembolso
            R-->>D: Persistir resultado y trazabilidad
            D-->>U: Operación confirmada
        else Condiciones incumplidas
            D-->>U: Informar el impedimento
        end
    end
```
