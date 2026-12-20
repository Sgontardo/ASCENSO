# Tasks: HU-57 Evaluar la solicitud de renovación

Referencias: `design.md` y `docs/ddd/area-5/06`, `09`, `10`, `11`, `12`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `PoliticaDeRenovacion` y `DictamenDeRenovacion` (cumple, promedio, reserva, consecuencia pendiente, motivo); implementar y verificar
- [x] 1.2 Escribir las pruebas de `Beca.AprobarRenovacion` (CA-57.1, CA-57.3, CA-57.4, CA-57.5; periodo cubierto +1; nuevo monto) y `RechazarRenovacion` (CA-57.2, motivo obligatorio, la beca conserva su estado); implementar y verificar

## 2. Aplicación

- [x] 2.1 Escribir las pruebas e implementar `AprobarRenovacion` (dictamen, reintento de reserva y respuesta "reserva en curso", conflicto de interés, bloqueo de la beca) y `RechazarRenovacion`; verificar con NSubstitute
- [x] 2.2 Implementar la consulta de la bandeja (en espera del reporte, alcance por programa) y la verificación de que `PeriodoActualCambiado` no altera la beca (CA-57.6)
- [x] 2.3 Implementar las notificaciones al Becario y al Administrador financiero

## 3. Infraestructura y API

- [x] 3.1 Crear la migración (campos de dictamen y decisión) y verificar con pruebas de integración la bitácora en la misma transacción y la serialización entre aprobar y revocar o suspender
- [x] 3.2 Implementar los endpoints de la decisión 6 con la política `Coordinador` (2FA); verificar de punta a punta CA-57.1 a CA-57.6

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu57-evaluacion-de-renovacion --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar la reutilización, el reintento sin duplicar reservas, la concurrencia con una transición legal y la recuperación de la liberación al rechazar.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu57-evaluacion-de-renovacion`.
- `openspec archive hu57-evaluacion-de-renovacion`.
## Avance de la aprobación

- [x] Implementar la transición del agregado con reserva confirmada, permanencia, promedio mínimo y ausencia de consecuencias pendientes. Persistir la decisión y guardar `RenovacionAprobada` y `BecaRenovada` en el outbox con bitácora.
- [x] Calcular el dictamen de renovación a partir de la evaluación de permanencia del periodo actual. Verificar el rechazo de evaluaciones ausentes, de otra beca o de otro periodo.
- [x] Verificar la API de aprobación con segundo factor, contexto de ensayo, reserva efectiva y bloqueo cuando aún falta el reporte.
- [x] Conectar el productor definitivo del contexto con los reportes vigentes, el calendario, la configuración del programa y el alcance autorizado del coordinador.
