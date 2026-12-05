# 13 · Trazabilidad de reglas

## Reglas de negocio → dónde se protegen

| Regla | Dónde se protege |
|---|---|
| RN-02 Conflicto de interés | `IConflictoDeInteresPort` verificado en `Application` antes de invocar al agregado |
| RN-03 Toda decisión en la bitácora | `ContextoDeDecision` en todo comando; INV-BEC-12; INV-SEG-09 |
| RN-05 Renovaciones pendientes cuentan como comprometido | `SolicitarRenovacion` publica `RenovacionSolicitada`; el Área 3 reserva; INV-BEC-08 exige reserva `Reservado` |
| RN-11 OTP para revocar | INV-BEC-06 mediante `ComprobanteOtp` |
| RN-12 Verificación en dos pasos | Autorización en `Application`/API (no es regla del dominio) |
| RN-14 Reporte y renovación tienen fecha límite | INV-SEG-02, INV-BEC-07 |
| RN-19 Suspensión temporal, revocación definitiva | INV-BEC-02, INV-BEC-03, INV-BEC-06 |
| RN-20 La renovación no es automática | INV-BEC-08 |
| RN-21 La pausa no es una suspensión por incumplimiento | INV-BEC-11, `TipoDeSuspension` |
| RN-24 Cambiar de periodo no interrumpe renovaciones | INV-BEC-10 (no concluir con solicitud pendiente) |
| RN-26 Transiciones permitidas | INV-BEC-01 |
| RD-15 / RD-16 Estado activo y `Renovada` | INV-BEC-01, INV-BEC-05 |
| RD-17 El reporte de la universidad prevalece | INV-SEG-03 |
| RD-18 Renovar mientras haya periodos disponibles | INV-BEC-07 |
| RD-19 La consecuencia la propone el sistema | INV-SEG-06 |
| RD-23 Control de acceso en el servidor (rol, alcance y 2FA en cada operación) | Regla transversal en `Application`/API (definida en `area-7/17-trazabilidad-reglas.md`) |

## Invariante → criterios de aceptación que la prueban

Cada CA tiene una prueba nombrada con su número (por ejemplo `CA_58_5_Suspendida_no_pasa_a_Concluida`).

| Invariante | CA |
|---|---|
| INV-BEC-01 | CA-58.5, CA-58.6 *(y CA-45.5, CA-47.3, CA-48.4 en Área 4)* |
| INV-BEC-02 | CA-58.6 *(y CA-47.3, CA-48.4 en Área 4)* |
| INV-BEC-03 | Pruebas de HU-55 y HU-60 *(CA-45.1, CA-45.3, CA-45.4, CA-45.5 quedan como tarea del Área 4)* |
| INV-BEC-04 | Cierre de suspensión al revocar probado con HU-55 *(cierre al reactivar y CA-47.1, CA-48.2 quedan como tarea del Área 4)* |
| INV-BEC-05 | **Pendiente del Área 4 (HU-47):** CA-47.1, CA-47.2, CA-47.5 |
| INV-BEC-06 | Probado con HU-55 para revocación por consecuencia *(CA-48.1 a CA-48.7 quedan como tarea del Área 4)* |
| INV-BEC-07 | CA-56.1, CA-56.2, CA-56.3, CA-56.4 |
| INV-BEC-08 | CA-57.1, CA-57.3, CA-57.4, CA-57.5 |
| INV-BEC-09 | CA-57.2 |
| INV-BEC-10 | CA-58.1, CA-58.2, CA-58.3, CA-58.4, CA-58.5 |
| INV-BEC-11 | CA-59.1, CA-59.2, CA-59.3, CA-59.4, CA-60.1, CA-60.2, CA-60.3, CA-60.4 *(CA-60.5 se prueba cuando exista la reactivación)* |
| INV-BEC-12 | CA-55.3 *(y CA-47.5 en Área 4)* |
| INV-BEC-13 | Sin CA: pruebas propias (CP) |
| INV-BEC-14 | Sin CA: pruebas propias (CP) |
| INV-BEC-15 | Sin CA: pruebas propias (CP) |
| INV-SEG-01 | CA-51.1, CA-51.3, CA-51.4 |
| INV-SEG-02 | CA-51.2 |
| INV-SEG-03 | CA-52.3 |
| INV-SEG-04 | Sin CA (HU-51 FA-4): prueba propia |
| INV-SEG-05 | CA-54.1, CA-54.2 |
| INV-SEG-06 | CA-54.3, CA-54.4, CA-54.5 |
| INV-SEG-07 | Sin CA (HU-54 FA-5): prueba propia |
| INV-SEG-08 | CA-55.1, CA-55.2, CA-55.3, CA-55.4, CA-55.5 |
| INV-SEG-09 | CA-55.3 |
| INV-SEG-10 | CA-52.6 |

## CA que no son de una invariante del dominio

| CA | Se prueba en |
|---|---|
| CA-45.2, CA-45.6, CA-48.5 (presupuesto intacto y concurrencia con un pago) | Área 4 y pruebas de contrato entre servicios. CA-45.6 y CA-48.5 se cubren con la consulta previa y la conciliación del Área 4. |
| CA-46.1 a CA-46.5 (alerta de revisión) | Área 4 (`RevisionDeSuspension` y proceso diario de HU-46) |
| CA-47.4 (periodo cerrado) | Efecto financiero en `area-4` (INV-CAL-11) |
| CA-60.5 (reactivar tras fin de pausa) | Se prueba cuando exista la reactivación (`Beca.Reactivar`, HU-47 / Área 4) |
| CA-51.5 (constancias en Firebase) | `IAlmacenDeArchivos` (infraestructura) |
| CA-52.1, CA-52.2 (certificación y normalización) | Proceso de HU-52 y VO `Promedio` |
| CA-52.4 (API caída), CA-52.5 (credenciales en variables de entorno) | Infraestructura; el segundo con el test de arquitectura/configuración |
| CA-53.1 a CA-53.4 (reporte no entregado) | Proceso diario de HU-53 |
| CA-56.1 (el comprometido sube 675) | Prueba de contrato con el Área 3; aquí solo se verifica la publicación de `RenovacionSolicitada` y el registro de `PresupuestoReservado` |
| CA-56.5 (sin presupuesto: solicitud registrada sin reserva) | Se registra `SinReserva` al llegar `ReservaDePresupuestoRechazada` |
| CA-57.6 (sin interrupción por cambio de periodo) | Prueba del handler y de `Beca.Concluir` |
| CA-61.1 a CA-61.4 (línea de tiempo) | Pruebas de la consulta y del control de acceso |