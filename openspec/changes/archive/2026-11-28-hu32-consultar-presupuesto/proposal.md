# Proposal: HU-32 Consultar el presupuesto y el cupo disponibles del programa

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-12 · **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero · **Secundarios:** Coordinador de programa (sus programas) y Dirección (todos)
- **Reglas:** RN-04, RN-05, RN-12
- **Depende de:** HU-33 (reservas: comprometido y cupo ocupado), HU-29 (aportes y ajustes)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

El Administrador financiero necesita ver en cualquier momento cuánto tiene cada programa, cuánto está comprometido, cuánto se desembolsó, cuánto queda y cuántas plazas quedan, para evitar compromisos sin respaldo. Hoy esas cifras solo existen dentro del agregado.

## What Changes

- **Modelo de lectura del presupuesto** (CQRS, nota de diseño de la HU): una vista por programa con presupuesto total, comprometido (y su desglose: ofertas emitidas, becas sin desembolsar, renovaciones pendientes), desembolsado, disponible, cupo, cupo disponible y la fecha y hora del último cálculo. Se actualiza en la misma transacción que cada evento que cambia las cifras (registro, modificación, cambio de coordinador, aprobación, aportes, ajustes, reservas y liberaciones). Ninguna decisión se toma con ella: reservar sigue siendo la HU-33 sobre los datos transaccionales.
- **Lista de programas visibles** (pasos 1–2, FA-1, FA-2, CA-32.5): Dirección y Administrador financiero ven todos; el Coordinador, solo los suyos. Un programa con disponible en cero se marca "sin presupuesto disponible".
- **Detalle de un programa** (pasos 3–4, FA-3): desglose del comprometido, aportes por donante (neto con ajustes) y desembolsado, con la fecha y hora del último cálculo. Un Coordinador de otro programa recibe acceso denegado.
- **Actualización en vivo** (paso 5, CA-32.4): cada cambio de cifras deja en el outbox el evento de integración `PresupuestoDelProgramaActualizado` con las cifras nuevas; el servicio de notificaciones (SignalR, separado según el stack) lo empuja a las pantallas abiertas.
- **Cálculos** CA-32.1 a CA-32.3 en el agregado: `ComprometidoPor(origen)`.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: consulta del presupuesto y el cupo de los programas.

## Impact

- Dominio: `ProgramaDeBeca.ComprometidoPor`, evento `PresupuestoDelProgramaActualizado`.
- Aplicación: `PresupuestoDeProgramasQuery`, `DetalleDelPresupuestoQuery`, puerto `IVistaDePresupuesto`, proyector del modelo de lectura.
- Infraestructura: tabla `vista_presupuesto_de_programas` (con carga inicial), migración `Hu32VistaDePresupuesto`, traducción de integración.
- API: `GET /api/programas/presupuesto`, `GET /api/programas/{id}/presupuesto`.
