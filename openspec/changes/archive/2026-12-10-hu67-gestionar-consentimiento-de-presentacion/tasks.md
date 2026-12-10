# Tasks: HU-67 Dar o retirar el consentimiento de presentación al donante

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/09-agregado-consentimiento-de-presentacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto de `Ascenso.Reporteria`

- [x] 1.1 Crear la solución con Dominio, Aplicación, Infraestructura, Api y sus pruebas, siguiendo `src/Evaluacion` (hecho en el esqueleto común de las Áreas 6 y 7).
- [x] 1.2 Pruebas de arquitectura, base `ascenso_reporteria`, bitácora local y outbox.

## 2. Dominio

- [x] 2.1 Escribir las pruebas y verificar que fallan:
  - CA-67.1: sin decisión → `AplicaA` falso;
  - CA-67.2: otorgar → Otorgado con fecha, hora y datos, y `ConsentimientoOtorgado`;
  - CA-67.3: retirado el 2027-03-01 → no aplica a un reporte del 2027-03-05;
  - FA-3: beca Concluida en 2026-2 → no aplica a 2027-1 y sí a 2026-2;
  - historial de otorgar, retirar y volver a otorgar.
- [x] 2.2 Implementar el agregado y `DatosAutorizados`. Verificar que pasan.

## 3. Aplicación, infraestructura y API

- [x] 3.1 Casos de uso `OtorgarConsentimiento` y `RetirarConsentimiento`, manejadores de fin de beca y consulta `ConsentimientosVigentes`.
- [x] 3.2 Repositorio EF Core y migración `Hu67ConsentimientoDePresentacion`.
- [x] 3.3 Endpoints con autorización del becario dueño; pruebas con un Coordinador (403) y con un dato prohibido (400).

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu67-gestionar-consentimiento-de-presentacion --strict`.
