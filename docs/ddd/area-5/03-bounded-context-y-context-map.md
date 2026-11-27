# 03 · Bounded context y context map

## La "Beca" en cada contexto

| Contexto | Qué significa `Beca` |
|---|---|
| `AcademicContext` (este) | Un compromiso con condiciones de permanencia y un estado legal con transiciones restringidas. **Es el dueño del agregado `Beca`.** |
| `DisbursementContext` (Área 4) | Una autorización de pago: `BecaId`, monto aprobado por periodo y un estado que habilita o no los pagos. |
| `ProgramContext` (Área 3) | Una oferta con monto, duración y cupo dentro de un programa con presupuesto. |

## Mapa de contextos

```text
ProgramContext (Área 3)
  │   ▲
  │   └── RenovacionSolicitada · RenovacionRechazada · BecaRevocada · BecaConcluida (asíncrono)
  └────── OfertaAceptada · CompromisoAprobado · PresupuestoReservado ·
          ReservaDePresupuestoRechazada · PeriodoDeReporteAbierto [#20] ·
          VentanaDeRenovacionAbierta [#20] (asíncrono)
  ▼
AcademicContext [CORE] ── BecaOtorgada · BecaActivada · BecaSuspendida · BecaReactivada ·
Beca · SeguimientoAcademico BecaRevocada · BecaConcluida · BecaRenovada ·
  │                         FechaDeRevisionModificada (asíncrono) ──► DisbursementContext (Área 4)
  │                         ◄── consulta de lectura EstadoParaPagos ───────────┘
  ▼
API de Universidad Aliada (ACL: Adapter + Fábrica)
```

## Relaciones

| Relación | Patrón | Detalle |
|---|---|---|
| Este → `DisbursementContext` | **Customer/Supplier** (este es upstream) | Eventos de la beca asíncronos por outbox; este servicio **expone** la consulta de lectura `EstadoParaPagos` (`GET /api/seguimiento/becas/{becaId}/estado-para-pagos`). |
| `ProgramContext` → este | **Published Language** | Eventos `OfertaAceptada`, `CompromisoAprobado`, `PresupuestoReservado`, `ReservaDePresupuestoRechazada`, `PeriodoDeReporteAbierto` [#20], `VentanaDeRenovacionAbierta` [#20]; consulta de configuración por `IConfiguracionDelPrograma`. |
| Este → `ProgramContext` | **Eventos** | Publica `BecaOtorgada`, `BecaActivada`, `RenovacionSolicitada`, `RenovacionRechazada`, `BecaRevocada`, `BecaConcluida`. El Área 3 reserva y libera presupuesto y cupo al recibirlos. Ya no hay `IPresupuestoProgramaPort`. |
| Este → API de universidad | **ACL (Adapter + Factory)** | Un adaptador por universidad traduce su formato a `EstatusAcademicoNormalizado`; credenciales en variables de entorno. |
| Este → Área 2 | **Customer/Supplier** | `BecaRevocada` hace que la lista de espera proponga al siguiente (HU-24). |
| Shared Kernel con Áreas 3 y 4 | **Shared Kernel** | `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp` (definidos en `area-4/08`). |

## ACL de universidades

El dominio define el puerto `IProveedorEstatusAcademico` y el VO `EstatusAcademicoNormalizado`. Cada universidad tiene un adaptador en `Infrastructure` que traduce su formato; una fábrica elige el adaptador según la universidad. Es el "patrón para manejar las diferentes API de las universidades" de las notas de clase. La conversión de escala vive en el VO `Promedio`, no en el adaptador.