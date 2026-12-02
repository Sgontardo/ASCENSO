# Tasks: HU-08 Verificar los documentos de una postulación

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariantes 7 y 8).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` con RD-126 a RD-128 y la fecha límite vigente.
- [ ] 1.2 Documentar la proyección de conflictos en `12-servicios-fabricas-y-repositorios.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `MotivoRechazo` (CA-08.3, RD-128) y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `AprobarDocumento` y `RechazarDocumento` y verificar que fallan:
  - CA-08.1 aprobar; CA-08.2 rechazar; documentación verificada;
  - CA-08.4 plazo vencido; fecha límite propia; CA-08.5 estado distinto;
  - RD-126 versión desactualizada; RD-127 decisión definitiva.
- [ ] 2.3 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de los comandos y de la bandeja con un doble de `IConflictosDeInteres` (FA-4). Verificar que fallan.
- [ ] 3.2 Implementar comandos, consultas y el consumidor de `ConflictoDeInteresDeclarado`. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de la proyección de conflictos y de las columnas de revisión.
- [ ] 4.2 Prueba de integración: aprobación y reemplazo simultáneos (409).
- [ ] 4.3 `DocumentoRechazado` por outbox con la fecha límite.

## 5. API y autorización

- [ ] 5.1 Endpoints de la decisión 5; pruebas de comité (403, CA-08.6), coordinador ajeno (403) y sin verificación en dos pasos (403).
- [ ] 5.2 Frontend de la bandeja y del detalle con historial.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-08.1 a CA-08.6, FA-1 a FA-5, RD-126 a RD-128) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu08-verificar-documentos-postulacion --strict`.

- [ ] Probar el rechazo motivado de una constancia que no acredita la condición declarada y acordar con HU-79 quién puede asumir la revisión cuando existe conflicto.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu08-verificar-documentos-postulacion` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu08-verificar-documentos-postulacion --yes`.
