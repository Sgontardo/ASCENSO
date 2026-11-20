# 03 · Bounded context y context map

## La "Beca" en cada contexto

| Contexto | Qué significa `Beca` |
|---|---|
| `DisbursementContext` (este) | Una autorización de pago: un `BecaId`, un monto aprobado por periodo y un estado que permite o impide pagar. Solo existe como `BecaId` y `EstadoBecaParaPagos` (`Activa` y `Renovada` habilitan; el resto no). |
| `AcademicContext` (Área 5) | Un compromiso con condiciones de permanencia y un estado legal con transiciones restringidas. Es el dueño del agregado `Beca`. |
| `ProgramContext` (Área 3) | Una oferta con monto, duración y cupo dentro de un programa con presupuesto. |

## Mapa de contextos

```text
        +-------------------------------+
        | ProgramContext (Área 3)       |
        | Presupuesto · Convenios       |
        +---------------+---------------+
                        ^  ACL: IPresupuestoProgramaPort
                        |
+----------------+  eventos síncronos  +----------------------------------+
| AcademicContext| ------------------> | DisbursementContext [SOPORTE]    |
| Beca [CORE]    |  Customer/Supplier  | CalendarioDeDesembolsos          |
|                | <- IConsultaEstado- | DatosDePagoDelBecario            |
+----------------+    Beca (lectura)   +----------------+-----------------+
                                                        |
                                    OTP/2FA · Notificador · Bitácora (puertos genéricos)
```

## Relaciones

| Relación | Patrón | Detalle |
|---|---|---|
| `AcademicContext` → este | **Customer/Supplier** | Sus eventos `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida` y `BecaRenovada` detienen, reanudan, cancelan o habilitan pagos. Este contexto lee el estado por `IConsultaEstadoBeca`. |
| Este → `ProgramContext` | **ACL** | `IPresupuestoProgramaPort` traduce los movimientos (comprometido → desembolsado, devolución, liberación) al modelo del Área 3. |
| Este → genéricos | **Conformist** | `IServicioOtp`, `INotificador`, `IBitacoraDeAuditoria`, `IReloj`. |
| Shared Kernel con Áreas 3 y 5 | **Shared Kernel** | `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp` (ver [08](08-value-objects.md)). |

## Contratos con otros contextos

| Contrato | Dirección | Contenido |
|---|---|---|
| `IConsultaEstadoBeca.EstadoParaPagos(becaId)` | Este ← Área 5 | `Habilitada` / `NoHabilitada`, leído con la beca bloqueada. |
| Eventos de la beca | Este ← Área 5 | Ver [10](10-eventos-de-dominio.md). |
| `IPresupuestoProgramaPort` | Este → Área 3 | `ConfirmarDesembolso`, `RevertirDesembolso`, `LiberarComprometido`. |
| Monto aprobado del periodo | Este ← Área 3/5 | Llega con la beca (`MontoAprobado`) al programar. |