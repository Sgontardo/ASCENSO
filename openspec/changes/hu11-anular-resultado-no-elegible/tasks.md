# Tasks: HU-11 Anular el resultado No elegible en un caso límite

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 10).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `08-agregado-postulacion.md` y `12-servicios-fabricas-y-repositorios.md` con RD-132 a RD-134 y la proyección del ranking.
- [x] 1.2 Actualizar `16-trazabilidad-reglas.md`.

## 2. Dominio

- [x] 2.1 Cubrir las decisiones de `AnularNoElegible`:
  - CA-11.1 admitir; CA-11.2 reabrir con documentos conservados;
  - CA-11.3 sin justificación; FA-4 fecha pasada; estado distinto de No elegible;
  - CA-11.4 ranking emitido; RD-134 segunda anulación.
- [x] 2.2 Implementar y verificar las pruebas de dominio.

## 3. Aplicación

- [x] 3.1 Cubrir el conflicto de interés (FA-5) y el coordinador ajeno.
- [x] 3.2 Implementar el comando y el consumidor idempotente de `RankingEmitido`.

## 4. Infraestructura

- [x] 4.1 Migración de `rankings_emitidos`.
- [x] 4.2 Prueba de integración de CA-11.5. PostgreSQL rechaza `UPDATE` y `DELETE` sobre la bitácora.
- [x] 4.3 Prueba de integración. HU-10 resuelve la postulación reabierta al vencer su fecha propia.

## 5. API y autorización

- [x] 5.1 Endpoint de la decisión 3 y pruebas de 403, 409 y 422.
- [x] 5.2 Diálogo con justificación, destino y fecha.

## 6. Verificación de la HU

- [x] 6.1 Verificar las transiciones, los bloqueos por ciclo, el evento demorado y el registro de auditoría.
- [x] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 6.3 Ejecutar `openspec validate hu11-anular-resultado-no-elegible --strict`.

- [x] Implementar la reserva por ciclo y cubrir ambos órdenes de ejecución, incluida la proyección demorada.
- [ ] Verificar el contrato entre los dos servicios desplegados con cuentas de Keycloak y la entrega de notificaciones en Comunicaciones.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu11-anular-resultado-no-elegible` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu11-anular-resultado-no-elegible --yes`.
