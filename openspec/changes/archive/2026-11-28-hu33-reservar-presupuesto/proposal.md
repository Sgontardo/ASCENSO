# Proposal: HU-33 Validar y reservar presupuesto y cupo antes de comprometer

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-12 (y RF-11: el total otorgado no supera el presupuesto) · **Prioridad:** Debe tener
- **Actor principal:** Sistema · **Secundario:** Coordinador de programa (recibe el resultado a través de la operación que llama)
- **Disparador:** emisión de una oferta (HU-34) o aprobación de una renovación (Área 5)
- **Reglas:** RN-04, RN-05, RD-12, RN-03; consistencia bajo concurrencia (RNF)
- **Depende de:** HU-26 a HU-29 (programa Vigente con presupuesto derivado de aportes y ajustes)
- **Habilita:** HU-32 (comprometido y cupo disponible), HU-34 (oferta), HU-35 y HU-36 (liberar al rechazar o expirar), renovaciones del Área 5, desembolsos del Área 4
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Hoy el disponible de un programa es igual a su presupuesto total: nada lo compromete. Sin esta HU:

1. **Un programa podría otorgar más de lo que tiene** (RN-04), sobre todo si dos personas emiten ofertas al mismo tiempo.
2. **El cupo no se controla**: se podrían emitir más ofertas que plazas.
3. **La HU-32 no tiene con qué calcular** el comprometido ni el cupo disponible.

## What Changes

- **Reservar** (pasos 1–6, CA-33.1): la operación que llama pide reservar un monto para un origen (`Oferta` o `Renovacion`) y un periodo. El programa se bloquea (`SELECT … FOR UPDATE`), se calcula el disponible con los datos transaccionales y, si alcanza (y queda cupo cuando es una oferta), se suma al comprometido, se ocupa el cupo y se registra `PresupuestoReservado`.
- **Rechazar** (FA-1, FA-2, CA-33.2, CA-33.3): si el monto supera el disponible o no hay cupo, no se reserva nada, se registra `ReservaDePresupuestoRechazada` con el monto pedido y el disponible, y se devuelve el rechazo con ambos valores. El rechazo es un resultado del negocio: queda en la bitácora.
- **Concurrencia** (FA-3, CA-33.4): dos reservas que compiten por el último saldo se serializan con el bloqueo; la segunda recalcula y, si ya no alcanza, se rechaza.
- **Liberar** (FA-4, CA-33.5): al rechazarse o expirar una oferta, rechazarse una renovación o revocarse una beca, se resta lo no desembolsado del comprometido, se libera el cupo y se registra `PresupuestoLiberado`. Liberar dos veces no repite el efecto.
- **Cálculos del programa:** `Comprometido`, `Desembolsado`, `Disponible` (= total − comprometido − desembolsado) y `CupoDisponible`, nunca negativos (CA-33.6).
- **Idempotencia:** cada reserva lleva el `OperacionId` de quien la pide; repetir la misma operación devuelve la reserva ya hecha.
- **API servicio a servicio** (rol `Integracion`) para el Área 5; la HU-34 usará el mismo agregado dentro del servicio.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: reserva y liberación de presupuesto y cupo del programa.

## Impact

- Dominio: `ProgramaDeBeca` (`Reservar`, `Liberar`, cálculos), entidad `ReservaDePresupuesto`, `SolicitudDeReserva`, `ResultadoDeReserva`, eventos y errores.
- Aplicación: `ReservarPresupuestoCommand`, `LiberarReservaCommand`, `ReservasDelProgramaQuery`, `IProgramaRepository.ObtenerParaReservarAsync`, bitácora.
- Infraestructura: tabla `reservas_de_presupuesto`, migración `Hu33ReservasDePresupuesto`, bloqueo `FOR UPDATE`, traducción de integración.
- API: `POST /api/programas/{id}/reservas`, `POST /api/programas/{id}/reservas/{origenId}/liberacion`, `GET /api/programas/{id}/reservas`.
