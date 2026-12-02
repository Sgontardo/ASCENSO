# Tasks: HU-13 Retirar voluntariamente una postulación

Referencias:
- `design.md` (decisiones 1 a 3).
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 9).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` con RD-136 y RD-137.
- [ ] 1.2 Actualizar `16-trazabilidad-reglas.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `Retirar` y verificar que fallan:
  - CA-13.1 desde En verificación y desde Recibida; CA-13.2 En evaluación;
  - RD-137 en preparación; CA-13.3 ninguna transición desde Retirada;
  - aviso al Coordinador solo desde En verificación.
- [ ] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación e infraestructura

- [ ] 3.1 Escribir las pruebas del comando con postulación ajena (FA-5). Verificar que fallan.
- [ ] 3.2 Implementar. Verificar que pasan.
- [ ] 3.3 Prueba de integración: retiro y completitud simultáneos (CA-13.4).
- [ ] 3.4 Prueba de integración: nueva postulación al mismo ciclo después del retiro (FA-4, RD-136).

## 4. API y frontend

- [ ] 4.1 Endpoint de la decisión 3.
- [ ] 4.2 Frontend: botón solo en estados permitidos, diálogo con advertencia y motivo opcional.

## 5. Verificación de la HU

- [ ] 5.1 Verificar que cada escenario del spec (CA-13.1 a CA-13.5, FA-1 a FA-5, RD-136, RD-137) tiene al menos una prueba.
- [ ] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 5.3 Ejecutar `openspec validate hu13-retirar-postulacion --strict`.

- [ ] Probar que el cambio Recibida a En verificación invalida la confirmación original y permite iniciar una nueva.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu13-retirar-postulacion` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu13-retirar-postulacion --yes`.
