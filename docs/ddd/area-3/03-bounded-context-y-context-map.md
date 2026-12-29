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

La rama de integración del Área 3 incorpora los avances de la [bandeja desde Evaluación](../../../openspec/changes/archive/2026-12-28-area3-bandeja-desde-evaluacion/verificacion-compose.md) y la [contabilidad de desembolsos](../../../openspec/changes/area3-contabilidad-de-desembolsos/tasks.md). La bandeja se alimentó por outbox con JWT y llegó hasta la oferta de reemplazo y el estado `Llamada`. Programas contabilizó pagos y devoluciones por periodo, deduplicó movimientos y registró la liberación de saldos pendientes por revocación o conclusión. La reserva de renovación se vincula con un identificador de renovación y con la beca. Gestión usa `ReservaDeRenovacionHttp` para comunicar la beca y el periodo. Queda conciliar el histórico del entorno de destino.

| Flujo | Comportamiento comprobable en Programas | Pendiente para integrar |
|---|---|---|
| Pago y devolución (Áreas 3 y 4) | `POST /internos/eventos` recibe `DesembolsoPagado` con `becaId`, `desembolsoId` y `monto`, y `DesembolsoDevuelto` con `desembolsoId` y `montoDevuelto`. El historial calcula el neto y deduplica por `eventoId`. | HU-43 propone entrega por evento y este mapa propone confirmación por puerto. Acordar el mecanismo que contabiliza una sola vez el movimiento de comprometido a desembolsado y su reversión. Hoy los eventos actualizan el historial. |
| Renovación y liberación (Áreas 3 y 5) | `POST /api/programas/{id}/reservas` admite `origen: Renovacion` con `origenId`, `periodoAcademicoId`, `monto` y `operacionId`. `POST /api/programas/{id}/reservas/{origenId}/liberacion` libera la reserva identificada con un cuerpo que contiene `operacionId`. | Acordar un identificador propio de la renovación. Usar el `becaId` como `origenId` puede colisionar con la reserva vigente heredada de la oferta. `BecaRevocada` y `BecaConcluida` actualizan el estado del historial. Queda pendiente el vínculo entre esos eventos y la liberación de los saldos pendientes y del cupo. |
| Oferta aceptada y activación (Áreas 3, 4 y 5) | `OfertaAceptada` y `CompromisoAprobado` comparten `becaId`, `becarioId` y `programaId`. Para una beca con compromiso, aprobarlo habilita la consulta de desembolsos. `BecaActivada` actualiza el historial a Activa. | Acordar el payload con Seguimiento. El Área 5 propone `ofertaId` en `CompromisoAprobado`, mientras el emisor usa `becaId`. Su propuesta de `OfertaAceptada` también pide `universidadId` y usa otros nombres para periodo, monto y exigencia de compromiso. Ensayar la creación y activación cuando exista el consumidor de Seguimiento. |
| JWT y OTP (Áreas 3 y 7) | La API de Programas valida JWT y roles de servicio. Para RF-14 y HU-30, `ServicioOtpIdentidad` usa el JWT de `PROGRAMAS_ADMINISTRACION` y envía actor, operación y huella a `/api/identidad/otp/emitir` y `/api/identidad/otp/validar`. Solo añade el código en el segundo paso. | Configurar `AREA7_ADMINISTRACION_URL`, Keycloak y las credenciales del cliente. Si Administración restringe los clientes de OTP, incluir su identificador en `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS`. Probar la recepción por correo y el uso único. El simulador solo se registra en desarrollo o pruebas sin URL. Un fallo del proveedor no activa el simulador. |

La prueba de aprobación del compromiso verifica los dos mensajes persistidos en el outbox, consulta la habilitación de desembolsos y envía a Programas una respuesta `BecaActivada` simulada por HTTP. El ensayo conjunto requiere consumidores desplegados, JWT de Keycloak y el proveedor real de OTP.

## Integridad entre contextos

Los demás contextos referencian por Id (`ProgramaId`, `OfertaId`, `BecarioId`, `DonanteId`, `UniversidadId`). Este contexto **no** modifica postulaciones, becas, desembolsos ni listas de espera: publica hechos y expone consultas. Ningún contexto escribe en las tablas del esquema `programas`.
