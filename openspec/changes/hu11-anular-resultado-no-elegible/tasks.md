# Tasks: HU-11 Anular el resultado No elegible en un caso límite

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 10).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` y `12-servicios-fabricas-y-repositorios.md` con RD-132 a RD-134 y la proyección del ranking.
- [ ] 1.2 Actualizar `16-trazabilidad-reglas.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `AnularNoElegible` y verificar que fallan:
  - CA-11.1 admitir; CA-11.2 reabrir con documentos conservados;
  - CA-11.3 sin justificación; FA-4 fecha pasada; estado distinto de No elegible;
  - CA-11.4 ranking emitido; RD-134 segunda anulación.
- [ ] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas del comando con conflicto de interés (FA-5) y coordinador ajeno. Verificar que fallan.
- [ ] 3.2 Implementar el comando y el consumidor de `RankingEmitido`. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de `rankings_emitidos`.
- [ ] 4.2 Prueba de integración de CA-11.5: `UPDATE` y `DELETE` sobre la bitácora fallan.
- [ ] 4.3 Prueba de integración: la postulación reabierta se resuelve al vencer su fecha propia (con HU-10).

## 5. API y autorización

- [ ] 5.1 Endpoint de la decisión 3 y pruebas de 403, 409 y 422.
- [ ] 5.2 Frontend: diálogo con justificación, destino y fecha.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-11.1 a CA-11.5, FA-1 a FA-5, RD-132 a RD-134) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu11-anular-resultado-no-elegible --strict`.

- [ ] Acordar y probar con Evaluación el orden entre emisión y anulación, incluida la entrega demorada del evento.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu11-anular-resultado-no-elegible` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu11-anular-resultado-no-elegible --yes`.
