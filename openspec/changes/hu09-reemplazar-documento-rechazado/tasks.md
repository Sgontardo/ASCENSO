# Tasks: HU-09 Reemplazar un documento rechazado

Referencias:
- `design.md` (decisiones 1 a 3).
- `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` con `SubsanarDocumento` y RD-129.
- [ ] 1.2 Actualizar `16-trazabilidad-reglas.md` con HU-09 y RD-129.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `SubsanarDocumento` y verificar que fallan:
  - CA-09.2 en plazo; CA-09.3 fuera de plazo; fecha límite propia (HU-11);
  - CA-09.5 Aprobado y Cargado no se reemplazan; RD-129 opcional;
  - FA-3 varios intentos con historial (CA-09.4).
- [ ] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación e infraestructura

- [ ] 3.1 Escribir las pruebas del caso de uso con archivo inválido (FA-2) y almacenamiento caído. Verificar que fallan.
- [ ] 3.2 Implementar reutilizando el flujo de HU-06. Verificar que pasan.
- [ ] 3.3 `DocumentoReemplazado` por outbox con `coordinadorId`.

## 4. API y frontend

- [ ] 4.1 Endpoint de la decisión 3; postulación ajena responde 404.
- [ ] 4.2 Frontend: aviso con motivo y fecha límite (CA-09.1); botón solo en plazo (FA-1).

## 5. Verificación de la HU

- [ ] 5.1 Verificar que cada escenario del spec (CA-09.1 a CA-09.5, FA-1 a FA-4, RD-129) tiene al menos una prueba.
- [ ] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 5.3 Ejecutar `openspec validate hu09-reemplazar-documento-rechazado --strict`.

- [ ] Probar primera carga durante la reapertura, rechazo fuera de ella y aviso al Coordinador.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu09-reemplazar-documento-rechazado` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu09-reemplazar-documento-rechazado --yes`.
