# Tasks: HU-03 Publicar la convocatoria de un ciclo de postulación

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `07-agregado-ciclo-de-postulacion.md` con la apertura inmediata (RD-109), la superposición sobre [apertura, cierre) (RD-110), tipos únicos (RD-111), cupo consultado al publicar (RD-112), admisión por ventana (RD-113) y rangos de criterios (RD-114).
- [ ] 1.2 Actualizar `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `VentanaCiclo`, `Cupo` y `CriteriosAdicionales` (CA-03.3, FA-1, FA-2, RD-114) y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `CicloPostulacion` y verificar que fallan:
  - CA-03.1 publicación Programada; RD-109 apertura inmediata;
  - CA-03.4 cupo con desglose; CA-03.5 y RD-111 documentos;
  - CA-03.8 programa no vigente; CA-03.9 elegibilidad heredada;
  - FA-5 edición en Programado; CA-03.6 no editable en Abierto;
  - CA-03.2 abrir y cerrar idempotentes; RD-113 `AdmiteEnvio`.
- [ ] 2.3 Escribir las pruebas de `PoliticaVentanaSinSuperposicion` (FA-4, RD-110).
- [ ] 2.4 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de `PublicarCiclo`, `ModificarCiclo`, `AbrirCiclo` y `CerrarCiclo` con dobles de `IProgramas` e `ICalendarioAcademico`; alcance del coordinador (CA-03.7). Verificar que fallan.
- [ ] 3.2 Implementar los casos de uso y la consulta `DatosParaNuevoCiclo`. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de `ciclos` y tablas hijas con la restricción `EXCLUDE` (`btree_gist`).
- [ ] 4.2 Prueba de integración: dos publicaciones simultáneas superpuestas dejan una sola.
- [ ] 4.3 Trabajo de Hangfire `AbrirYCerrarCiclos`; prueba de que dos ejecuciones no duplican eventos.
- [ ] 4.4 `CicloDePostulacionCerrado` por outbox con el sobre común.

## 5. API y autorización

- [ ] 5.1 Endpoints de la decisión 5 con sus políticas.
- [ ] 5.2 Pruebas de API: sin verificación en dos pasos (403), coordinador ajeno (403), 409 por concurrencia, `GET /ciclos/{id}` con token de servicio.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-03.1 a CA-03.9, FA-1 a FA-7, RD-109 a RD-114) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu03-publicar-convocatoria-ciclo --strict`.

- [ ] Probar las ventanas consecutivas, la constancia obligatoria y el cupo disponible reducido por reservas vigentes.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu03-publicar-convocatoria-ciclo` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu03-publicar-convocatoria-ciclo --yes`.
