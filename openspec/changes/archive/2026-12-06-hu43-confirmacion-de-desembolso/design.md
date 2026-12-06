# Design: HU-43 Confirmar un desembolso pagado con código de un solo uso

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende `Ascenso.Desembolsos` (HU-40 a HU-42). Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-04 a 06), `12-consistencia-y-concurrencia.md`, `11-casos-de-uso.md`.

Restricciones:
- La beca y su estado son del Área 5; el presupuesto es del Área 3. **Cada área es un microservicio**: no hay transacción compartida (la decisión 5 del DDD queda resuelta por consistencia eventual).
- El OTP usa el puerto `IServicioOtp` introducido en la HU-41 (dueño definitivo y contrato por acordar con el Área 7, ver `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3).

## Goals / Non-Goals

**Goals:**
- `ConfirmarPago` en el agregado, con pago parcial y exigencia de `ComprobanteOtp`.
- Verificación del estado de la beca lo más cerca posible del commit (consulta síncrona a Seguimiento, fail-closed).
- Un solo efecto ante confirmaciones simultáneas.
- Detección de pagos posteriores a un cambio de estado.

**Non-Goals:**
- Mover el presupuesto: lo hace el Área 3 al consumir `DesembolsoPagado`.
- Fallidos, devueltos y reprogramación (HU-44).
- Detener, reanudar y cancelar por cambios de la beca (HU-45, 47, 48).

## Decisions

### 1. `ConfirmarPago` en `CalendarioDeDesembolsos`
`Result<ResultadoDeConfirmacion> ConfirmarPago(DesembolsoId, DatosDelPago, EstadoBecaParaPagos, ComprobanteOtp, bool confirmaPagoParcial, DateTimeOffset ahora)`:
- Falla con `Desembolso.YaProcesado` si no está Programado, `Calendario.BecaNoHabilitada` si el estado no es Activa o Renovada, `Desembolso.FechaDePagoFutura`, `Desembolso.MontoSuperaLoProgramado`, `Desembolso.PagoParcialSinConfirmar`, `DatosDePago.OtpRequerido`.
- Marca el desembolso Pagado con su `DatosDelPago` y, si hay diferencia, crea un `Programado` nuevo por la diferencia con la misma fecha y `DesembolsoOrigenId`.
- Registra `DesembolsoPagado(becaId, desembolsoId, monto, referencia, destinatario, confirmadoEn)`; no toca el presupuesto.

### 2. Orden del caso de uso y verificación de la beca
`ConfirmarDesembolsoHandler`, en dos pasos HTTP (solicitud y confirmación, como la HU-41). En la confirmación:
1. Validar el OTP con `IServicioOtp` (sus intentos se registran aparte).
2. Consultar a Seguimiento `IConsultaEstadoBeca.EstadoParaPagos(becaId)` por HTTP, con tiempo de espera corto. Si falla → `Calendario.EstadoDeBecaNoVerificable` (fail-closed).
3. Abrir la transacción, cargar el calendario con bloqueo de fila (`SELECT … FOR UPDATE`) y llamar a `ConfirmarPago`.
4. Guardar y confirmar.

Entre el paso 2 y el commit queda una ventana de milisegundos que no se puede cerrar sin un bloqueo distribuido. Por eso se agrega la decisión 4.
**Alternativa:** confiar solo en la réplica `becas_para_pagos`. Se descarta porque podría estar atrasada cuando se confirma el pago.

### 3. Doble confirmación
El bloqueo de fila del calendario serializa las confirmaciones del mismo desembolso, y `xmin` detecta cambios concurrentes. La segunda confirmación encuentra el desembolso fuera de `Programado` y devuelve `Desembolso.YaProcesado` (`409`).

### 4. Conciliación de pagos posteriores a un cambio de estado
Cuando se recibe `BecaSuspendida`, `BecaRevocada` o `BecaConcluida` (HU-45, 48), el manejador compara `instante` del evento con `confirmado_en` de los desembolsos Pagados de esa beca; si alguno fue confirmado después, registra `PagoPosteriorAlCambioDeEstado` y lo muestra en la bandeja del Administrador financiero. No revierte el pago: la transferencia bancaria ya ocurrió fuera del sistema, que solo la registra.

### 5. Presupuesto por evento
`DesembolsoPagado` sale por outbox hacia el Área 3, que traslada el monto de comprometido a desembolsado. La confirmación del pago no depende de que el Área 3 responda. Entrega "al menos una vez"; el Área 3 deduplica por id de evento.

### 6. Datos de pago al confirmar
El desembolso guarda el `Destinatario`; al confirmar, el handler resuelve los datos vigentes (becario) o los del convenio (universidad, Área 3) y el evento solo lleva los últimos 4 dígitos (CA-41.6).

### 7. API y autorización
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `GET /programados?fecha=&programa=` | consulta `ObtenerDesembolsosProgramados` | `AdministradorFinanciero` |
| `POST /{desembolsoId}/confirmacion/solicitud` | `SolicitarConfirmacionDeDesembolso` | `AdministradorFinanciero` |
| `POST /{desembolsoId}/confirmacion` | `ConfirmarDesembolso` | `AdministradorFinanciero` |

La respuesta de la confirmación devuelve el desembolso actualizado y, si hubo pago parcial, el nuevo Programado. Los errores se traducen a `422` (negocio), `409` (concurrencia o ya procesado), `503` (`EstadoDeBecaNoVerificable`) y `403`.

## Risks / Trade-offs

- [Ventana entre la consulta a Seguimiento y el commit] → bloqueo del calendario, consulta síncrona lo más tarde posible y conciliación (decisión 4). Confirmar con el equipo que este nivel de garantía es aceptable para CA-43.3.
- [Seguimiento caído impide pagar] → decisión consciente (fail-closed): es preferible rechazar a pagar una beca revocada.
- [El Área 3 tarda en reflejar el pago] → el presupuesto es eventualmente consistente; el reporte (HU-50) muestra la fecha de corte.
- [Pagos parciales múltiples] → cada diferencia es un desembolso nuevo que respeta el tope por periodo.

## Migration Plan

Migración que agrega `confirmado_en`, `pago_registrado` (fecha, monto, método, referencia) y `desembolso_origen_id` a `desembolsos` y la tabla de conciliaciones. Rollback: revertir la migración.

## Open Questions

- Confirmar con el cruce que la consulta síncrona previa `EstadoParaPagos` (lectura, no reacción) es aceptable.
- Contrato HTTP de `EstadoParaPagos` con Seguimiento y su tiempo de espera.
- Contrato de `DesembolsoPagado` con el Área 3 y si necesita una respuesta de confirmación.
- Contrato HTTP de `IConvenioUniversidadPort` con el Área 3 (para resolver los datos bancarios sin máscara de `UniversidadAliada` al confirmar un pago directo).
- Dueño y contrato definitivo del servicio de OTP (pendiente con Área 7 desde la HU-41).
- Si el Área 5 podrá ofrecer una "reserva de pago" que bloquee cambios de estado durante la confirmación (elimina la ventana).