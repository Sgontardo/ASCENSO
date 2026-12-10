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
- [x] Verificar el permiso del Coordinador con un proveedor OIDC simulado y la reserva de ranking con JWT de servicio de prueba. Comprobar el aviso por cada destino y que Admitir genere un solo aviso, mediante Comunicaciones con correo simulado.
- Validación de despliegue diferida para Postulaciones y Evaluación. Repetir la reserva de ranking y la anulación con las cuentas de Keycloak del entorno compartido.

## Workflow follow-up

- [x] Integrar `feature/hu11-anular-resultado-no-elegible` en `develop` (PR #133).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu11-anular-resultado-no-elegible`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
