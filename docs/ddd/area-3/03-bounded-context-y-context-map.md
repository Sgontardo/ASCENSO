# 03 · Bounded context y context map

El Área 3 es el contexto `ProgramContext` (nombre usado por las Áreas 4 y 5; el Área 2 lo llama **Otorgamiento** y el Área 6 **Programas y Otorgamiento**). Se despliega como el microservicio `Ascenso.Programas` (ver [18](18-arquitectura-hexagonal-y-antipatrones.md)).

## La misma palabra en cada contexto

| Contexto | Qué significa `Programa` | Qué significa `Oferta` | Qué significa `Beca` |
|---|---|---|---|
| `ProgramContext` (este, Área 3) | Agregado con presupuesto, cupo, cobertura, configuración y estado. **Dueño del programa.** | Agregado con monto, plazo y carta. **Dueño de la oferta.** | Un `BecaId` que ocupa presupuesto y cupo, y que necesita compromiso para habilitar pagos. |
| Postulación (Área 1) | Programa Vigente con cupo, cobertura, acumulación, universidades y carreras que hereda el ciclo. | Hecho que pasa la postulación a Otorgada. | Beca vigente por identificación (no doble beneficio). |
| Evaluación (Área 2) | Condiciones de otorgamiento: cupo, presupuesto disponible y monto estimado por postulación. | Hecho que saca a la postulación de la lista de espera o libera un cupo. | — |
| `DisbursementContext` (Área 4) | Presupuesto que se mueve de comprometido a desembolsado. | — | Autorización de pago con monto aprobado y condición "compromiso aprobado o no exigido". |
| `AcademicContext` (Área 5) | Configuración de permanencia, renovación, pausa y plazos. | — | **Agregado `Beca` (dueño).** |
| Comunicaciones y Reportería (Área 6) | Responsable del programa, donantes y aportes por periodo. | Motivo de una notificación. | — |
| Identidad y Acceso (Área 7) | `ProgramaId` del alcance del Coordinador. | — | — |

## Mapa de contextos

```mermaid
flowchart LR
    A7[Identidad y Acceso · Área 7] -->|"Conformista: claims JWT, periodos"| A3
    A2[Evaluación · Área 2] -->|"RankingEmitido, PostulanteDeListaDeEsperaPropuesto"| A3
    A3[ProgramContext · Área 3 · CORE] -->|"OfertaEmitida / OfertaRechazada / OfertaExpirada"| A2
    A3 -->|"OHS: ICondicionesDelPrograma"| A2
    A3 -->|"Programa Vigente, cobertura, universidades · OfertaEmitida"| A1[Postulación · Área 1]
    A3 -->|"OHS: IBecasVigentesPort"| A1
    A3 -->|"Lenguaje publicado: IConfiguracionDelPrograma · OfertaAceptada, CompromisoAprobado"| A5[Seguimiento · Área 5 · dueño de Beca]
    A5 -->|"IPresupuestoProgramaPort (renovación) · Beca*"| A3
    A4[Desembolsos · Área 4] -->|"IPresupuestoProgramaPort"| A3
    A3 -->|"OHS: IEstadoDelCompromiso"| A4
    A3 -->|"outbox: notificaciones, bitácora, consultas de reportería"| A6[Comunicaciones y Reportería · Área 6]
    A3 -->|"ACL: IAlmacenDeDocumentos"| FB[(Firebase)]
```

## Relaciones

| Relación | Patrón | Detalle |
|---|---|---|
| Este → Área 1 (Postulación) | **Cliente / Proveedor** (A3 upstream) | Consulta `IProgramasParaPostulacion`: si el programa está Vigente, cupo, cobertura, acumulación, universidades y carreras elegibles (CA-28.4: no se publica un ciclo de un programa no Vigente). |
| Este → Área 1 | **Servicio abierto (OHS)** | `IBecasVigentesPort.ObtenerPorIdentificacion` para el no doble beneficio (HU-02), servido desde el modelo de lectura del historial (HU-39). |
| Este → Área 1 | **Eventos** | `OfertaEmitida` → la postulación pasa a Otorgada (HU-34 paso 8). `PostulacionRechazadaPorDobleBeneficio` (HU-34 FA-1) → la postulación pasa a Rechazada. |
| Área 2 → este | **Cliente / Proveedor** (A2 upstream) | `RankingEmitido` llena la bandeja "Postulaciones seleccionadas"; `PostulanteDeListaDeEsperaPropuesto` agrega una propuesta. El Área 3 **vuelve a validar** el presupuesto: la línea de corte solo consulta, no reserva. |
| Este → Área 2 | **Cliente / Proveedor** (A3 upstream) | `OfertaEmitida` (sale de la lista de espera); `OfertaRechazada` y `OfertaExpirada` hacen que la lista de espera proponga al siguiente (HU-24). El Área 2 también propone al siguiente con `BecaRevocada`, que publica el Área 5. El aumento de cupo de HU-26 actualiza las cifras consultables del programa. |
| Este → Área 2 | **Servicio abierto** | `ICondicionesDelPrograma`: cupo disponible, disponible y `CalcularMontoEstimado(programa, universidad, carrera, periodo)` para la línea de corte (decisión 11 del Área 2). |
| Área 4 → este | **Servicio abierto** sobre el que el Área 4 pone su ACL | `IPresupuestoProgramaPort`: `ConfirmarDesembolso`, `RevertirDesembolso`, `LiberarComprometido`. Llamadas idempotentes por `OperacionId`. |
| Este → Área 4 | **Servicio abierto** | `IEstadoDelCompromiso.HabilitaDesembolsos(becaId)`: verdadero si el compromiso está Aprobado o el programa no lo exige (RN-17, CA-37.3, CA-38.2). Alimenta `CondicionesParaProgramar` del Área 4. |
| Este → Área 5 | **Lenguaje publicado** | `IConfiguracionDelPrograma`: condiciones de permanencia y consecuencias, mínimo de renovación, ventana, duración, pausa máxima, compromiso exigido y excepción de conclusión (decisión 3 del Área 5). |
| Área 5 → este | **Servicio abierto** | `IPresupuestoProgramaPort.ReservarMontoDeRenovacion` y `LiberarComprometido` (decisión 4 del Área 5). Mismo puerto que usa el Área 4. |
| Este → Área 5 | **Cliente / Proveedor** (A3 upstream) | `OfertaAceptada` (con `BecarioId`, montos, duración, copia de condiciones y si exige compromiso) → el Área 5 crea la `Beca` Otorgada y, si no exige compromiso, la activa en la misma transacción. `CompromisoAprobado` → el Área 5 activa la beca (Otorgada → Activa). Ver D-A3-03. |
| Área 5 → este | **Eventos** | `BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRenovada`, `BecaConcluida`, `BecaRevocada` alimentan el historial (HU-39) y la reserva: `BecaRevocada` y `BecaConcluida` liberan lo no desembolsado y el cupo. |
| Este → Área 6 | **Cliente / Proveedor** (A3 upstream) | Notificaciones por outbox (Coordinador, Dirección, Postulante, Becario, Administrador financiero). Consultas para reportería: responsable del programa, donantes, aportes por periodo y contacto del donante (relación R6 del Área 6). Bitácora del servicio consolidada por el Área 6. |
| Área 7 → este | **Conformista** | Claims del JWT: tipo de usuario, `amr` con `otp` (2FA), `programas` a cargo, `sub`. Periodos académicos por `IPeriodoAcademicoReader` (servicio abierto del calendario académico). Habilitar al becario como usuario con rol Becario/a (`IDirectorioDeUsuarios`). |
| Este → Firebase | **ACL (Adapter)** | `IAlmacenDeDocumentos`: cartas de otorgamiento, documentos de convenio, compromisos firmados (RN-13). Credenciales en variables de entorno. |
| Shared Kernel con Áreas 4 y 5 | **Shared Kernel** | `Dinero`, `PeriodoAcademicoId`, `ReferenciaDeArchivo`. El `Dinero` del Área 3 (decimal, 2 decimales, sin negativos salvo en ajustes) es la referencia. |

## Contratos que publica este contexto

Firmas propuestas para cerrar las decisiones de las Áreas 2, 4 y 5. El diseño prevé un paquete `Ascenso.Programas.Contracts` sin dependencias del dominio. La tabla de verificación indica qué partes ya están disponibles en la API y qué acuerdos faltan.

```csharp
// Área 4 y Área 5 → Área 3
public interface IPresupuestoProgramaPort
{
    Task<ResultadoDeReservaDto> ReservarMontoDeRenovacion(Guid programaId, Guid becaId, Guid periodoId, decimal monto, Guid operacionId, CancellationToken ct);
    Task<Result> ConfirmarDesembolso(Guid programaId, Guid becaId, decimal monto, Guid operacionId, CancellationToken ct);   // comprometido → desembolsado
    Task<Result> RevertirDesembolso(Guid programaId, Guid becaId, decimal monto, Guid operacionId, CancellationToken ct);    // desembolsado → comprometido (devolución)
    Task<Result> LiberarComprometido(Guid programaId, Guid origenId, Guid operacionId, CancellationToken ct);                 // incluye el cupo si lo ocupaba
}

// Área 5 ← Área 3
public interface IConfiguracionDelPrograma
{
    Task<ConfiguracionDelProgramaDto?> Obtener(Guid programaId, CancellationToken ct);
}

// Área 4 ← Área 3
public interface IEstadoDelCompromiso
{
    Task<bool> HabilitaDesembolsos(Guid becaId, CancellationToken ct);
}

// Área 2 ← Área 3
public interface ICondicionesDelPrograma
{
    Task<CondicionesDeOtorgamientoDto> Obtener(Guid programaId, CancellationToken ct);                      // cupo disponible, disponible
    Task<decimal?> CalcularMontoEstimado(Guid programaId, Guid universidadId, Guid carreraId, Guid periodoId, CancellationToken ct); // null si falta el costo (HU-31 FA-3)
}

// Área 1 ← Área 3
public interface IBecasVigentesPort
{
    Task<IReadOnlyList<BecaVigenteResumenDto>> ObtenerPorIdentificacion(string identificacion, CancellationToken ct);
}
```

## Verificación de los contratos con Desembolsos, Seguimiento e Identidad

| Flujo | Comportamiento comprobable en Programas | Pendiente para integrar |
|---|---|---|
| Pago y devolución (Áreas 3 y 4) | Desembolsos puede enviar `DesembolsoPagado` y `DesembolsoDevuelto` con JWT. Programas contabiliza los pagos en USD en la reserva inicial y actualiza el historial en la misma transacción. | Ensayar el flujo financiero de extremo a extremo y reconciliar pagos históricos ya recibidos. |
| Renovación y liberación (Áreas 3 y 5) | La solicitud usa `origen: Renovacion`, `origenId = renovacionId`, `becaDeRenovacionId` y `periodoAcademicoId`. Al concluir o revocar, Programas libera el pendiente de las reservas vinculadas. | Conectar el productor definitivo de renovaciones de Gestión de la Beca. |
| Oferta aceptada y activación (Áreas 3, 4 y 5) | `OfertaAceptada` incluye `universidadId` y comparte `becaId`, `becarioId` y `programaId` con `CompromisoAprobado`. Los productores de Otorgamiento entregan ambos eventos a Gestión de la Beca con JWT. `BecaActivada` se entrega de vuelta a Programas y actualiza el historial. | Conservar los contratos cuando el productor de Otorgamiento pase a Gestión de la Beca. |
| JWT y OTP (Áreas 3 y 7) | Los receptores validan JWT y rol de integración. Los publicadores para Evaluación y Gestión de la Beca usan clientes de servicio con su audiencia. | Conectar `IServicioOtp` al proveedor real de Identidad en los entornos que lo requieran. |

## Integridad entre contextos

Los demás contextos referencian por Id (`ProgramaId`, `OfertaId`, `BecarioId`, `DonanteId`, `UniversidadId`). Este contexto **no** modifica postulaciones, becas, desembolsos ni listas de espera: publica hechos y expone consultas. Ningún contexto escribe en las tablas del esquema `programas`.
