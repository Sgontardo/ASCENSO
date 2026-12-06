# 08 · Value Objects

Inmutables, con igualdad por atributos y validación en el constructor. En EF Core se mapean con `OwnsOne` / conversores de valor; no son entidades.

## Shared Kernel (compartidos con las Áreas 3 y 5)

| VO | Atributos y reglas |
|---|---|
| `Dinero` | `Monto: decimal`, `Moneda`. No negativo; suma, resta y comparación solo entre la misma moneda. Nunca `double`/`float`. |
| `PeriodoAcademico` | Código (`"2026-1"`); comparable y ordenable. |
| `ContextoDeDecision` | `ActorId`, `Rol`, `Instante`, `Justificacion`. Acompaña a todo comando que cambia el estado (RN-03). *(Nota: en la implementación actual de `Ascenso.Desembolsos` estos datos se registran vía `IUsuarioActual`/bitácora y no existe este VO como clase en `Domain/Comun`.)* |
| `ComprobanteOtp` | `Operacion`, `ActorId`, `Huella`, `ValidadoEn`. Solo lo construye `IServicioOtp` tras validar; `Exigir(operacionEsperada, actorEsperado, huellaEsperada)` falla si no corresponde. |

## Propios del Área 4

| VO | Atributos y reglas |
|---|---|
| `BecaId`, `BecarioId`, `DesembolsoId`, `CalendarioId`, `UniversidadId` | Ids tipados (envuelven `Guid`); evitan mezclar identificadores. |
| `MontoAprobado` | `Dinero` + `PeriodoAcademico`. |
| `EstadoDesembolso` | `Programado`, `Pagado`, `Fallido`, `Devuelto`, `Detenido`, `Cancelado`; `PuedePasarA(otro)` implementa la tabla de [06](06-agregado-calendario-de-desembolsos.md). |
| `ModalidadDePago` | `Mensual` \| `PorSemestre` \| `PagoDirectoALaUniversidad`. |
| `Destinatario` | `Becario(BecarioId)` \| `UniversidadAliada(UniversidadId)`. |
| `DatosBancarios` | Banco, tipo de cuenta, número, titular, identificación. Valida formato por banco; `Enmascarado()` → `•••• 1234`; `UltimosCuatro()`. |
| `DatosDelPago` | Fecha de pago, monto pagado, método (transferencia u otro canal), referencia, destinatario. |
| `MotivoDeFalla`, `MotivoDeDevolucion` | Texto obligatorio; la devolución añade referencia bancaria. |
| `CondicionesParaProgramar` | Estado de la beca, compromiso aprobado / no exigido, datos de pago disponibles. Lo arma el caso de uso con datos de otros contextos. |
| `EstadoBecaParaPagos` | `Habilitada` / `NoHabilitada`; `EstaHabilitada`. Se obtiene de la consulta de estado a Seguimiento justo antes de confirmar (sin bloqueo); si no puede obtenerse, el pago se rechaza. |