# Tasks: HU-33 Validar y reservar presupuesto y cupo antes de comprometer

Referencias: `design.md` (decisiones 1 a 6) y `docs/ddd/area-3/06-agregado-programa-de-beca.md` (INV-PRG-04, 05, 06, 13). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/06`, `14` y `17` con `Reservar`, `Liberar`, los cálculos, RI-33.1 a RI-33.3 y los eventos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan:
  - CA-33.1 reserva válida (disponible y cupo); renovación sin cupo;
  - CA-33.2 monto excesivo con el disponible; CA-33.3 sin cupo; el rechazo deja su evento;
  - programa no Vigente; monto inválido; origen Beca; periodo vacío; origen ya reservado;
  - idempotencia por operación;
  - CA-33.5 liberar; liberar dos veces; origen sin reserva;
  - CA-33.6 secuencia de reservas y liberaciones sin disponible negativo; el ajuste respeta lo comprometido.
- [x] 2.2 Implementar `ReservaDePresupuesto`, `SolicitudDeReserva`, `ResultadoDeReserva`, `Reservar`, `Liberar`, los cálculos, eventos y errores hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas de los handlers con dobles y verificar que fallan: reserva aceptada y rechazada (éxito con resultado), programa inexistente, liberar, consulta y autorización.
- [x] 3.2 Implementar comandos, consulta, validadores y `ObtenerParaReservarAsync` hasta verde.
- [x] 3.3 Escribir las pruebas de la bitácora y la traducción de integración de los tres eventos, y luego implementarlas.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: reservas persistidas, bloqueo `FOR UPDATE` con dos reservas simultáneas (CA-33.4).
- [x] 4.2 Mapear `ReservaDePresupuesto`, crear la migración `Hu33ReservasDePresupuesto` e implementar el bloqueo.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: reservar → 201; rechazo → 422 con disponible; liberar → 200; consulta → 200; Coordinador → 403 al reservar.
- [x] 5.2 Implementar las rutas y el mapeo de errores hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
