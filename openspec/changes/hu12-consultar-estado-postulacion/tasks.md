# Tasks: HU-12 Consultar el estado de mi postulación

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/08-agregado-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Documentar `PoliticaDeProximaAccion` (RD-135) en `12-servicios-fabricas-y-repositorios.md`.
- [ ] 1.2 Documentar los eventos que llegan de las Áreas 2 y 3 en `03-bounded-context-y-context-map.md` y `13-eventos-de-dominio.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `PoliticaDeProximaAccion` (CA-12.3, RD-135) y de `EstadoVisible` (CA-12.2). Verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `Rechazar` y `Otorgar` (solo desde En evaluación). Verificar que fallan.
- [ ] 2.3 Implementar. Verificar que pasan.

## 3. Aplicación e infraestructura

- [ ] 3.1 Escribir las pruebas de integración de `MisPostulaciones` y `DetalleDeMiPostulacion`: CA-12.1, FA-1, FA-2, FA-3, FA-4, CA-12.5. Verificar que fallan.
- [ ] 3.2 Escribir las pruebas de los consumidores con eventos repetidos y fuera de estado.
- [ ] 3.3 Implementar. Verificar que pasan.

## 4. API y frontend

- [ ] 4.1 Endpoints de la decisión 4; prueba de que la respuesta no contiene campos de evaluación (CA-12.4).
- [ ] 4.2 Frontend Mis postulaciones y detalle con línea de etapas, documentos y próxima acción.

## 5. Verificación de la HU

- [ ] 5.1 Verificar que cada escenario del spec (CA-12.1 a CA-12.5, FA-1 a FA-5, RD-135) tiene al menos una prueba.
- [ ] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 5.3 Ejecutar `openspec validate hu12-consultar-estado-postulacion --strict`.

- [ ] Probar los eventos vigentes de Programas, la correspondencia entre cuenta y perfil y la desaparición de acciones al cambiar el estado o vencer el plazo.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu12-consultar-estado-postulacion` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu12-consultar-estado-postulacion --yes`.
