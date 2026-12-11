# Tasks: HU-03 Publicar la convocatoria de un ciclo de postulación

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `07-agregado-ciclo-de-postulacion.md` con la apertura inmediata (RD-109), la superposición sobre [apertura, cierre) (RD-110), tipos únicos (RD-111), cupo consultado al publicar (RD-112), admisión por ventana (RD-113) y rangos de criterios (RD-114).
- [x] 1.2 Actualizar `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `VentanaCiclo`, `Cupo` y `CriteriosAdicionales` (CA-03.3, FA-1, FA-2, RD-114) y verificar que fallan.
- [x] 2.2 Escribir las pruebas de `CicloPostulacion` y verificar que fallan:
  - CA-03.1 publicación Programada; RD-109 apertura inmediata;
  - CA-03.4 cupo con desglose; CA-03.5 y RD-111 documentos;
  - CA-03.8 programa no vigente; CA-03.9 elegibilidad heredada;
  - FA-5 edición en Programado; CA-03.6 no editable en Abierto;
  - CA-03.2 abrir y cerrar idempotentes; RD-113 `AdmiteEnvio`.
- [x] 2.3 Escribir las pruebas de `PoliticaVentanaSinSuperposicion` (FA-4, RD-110).
- [x] 2.4 Implementar. Verificar que pasan.

## 3. Aplicación

- [x] 3.1 Cubrir publicación, modificación, apertura y cierre con dobles de Programas y Calendario en las pruebas de aplicación y API, incluido el alcance del coordinador (CA-03.7).
- [x] 3.2 Implementar los casos de uso y la consulta `DatosParaNuevoCiclo`. Verificar que pasan.

## 4. Infraestructura

- [x] 4.1 Migración de `ciclos` con documentos y elegibilidad en `jsonb` con la restricción `EXCLUDE` (`btree_gist`).
- [x] 4.2 Prueba de integración: dos publicaciones simultáneas superpuestas dejan una sola.
- [x] 4.3 Trabajo de Hangfire `AbrirYCerrarCiclos`; prueba de que dos ejecuciones no duplican eventos.
- [x] 4.4 Cierre en bitácora y `CierreDeCicloRegistrado` por outbox con el sobre común.

## 5. API y autorización

- [x] 5.1 Endpoints de la decisión 5 con sus políticas.
- [x] 5.2 Pruebas de API: sin verificación en dos pasos (403), coordinador ajeno (403), 409 por concurrencia, `GET /ciclos/{id}` con token de servicio.
- [x] 5.3 Agregar la pantalla Nuevo ciclo de postulación y cubrir la precarga, apertura inmediata y programada, elegibilidad heredada y rechazo sin autorización.
- [x] 5.4 Publicar y releer un ciclo con un periodo creado por la API real de Calendario, PostgreSQL de prueba, Programas simulado y un JWT RS256 obtenido del entorno de pruebas. Verificar por separado la publicación desde la pantalla.
- Validación de despliegue diferida para los responsables de Postulaciones y Administración. Repetir desde el portal con Programas y Keycloak del entorno compartido cuando esté disponible la configuración.

## 6. Verificación de la HU

- [x] 6.1 Verificar que cada escenario del spec (CA-03.1 a CA-03.9, FA-1 a FA-7, RD-109 a RD-114) tiene al menos una prueba.
- [x] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 6.3 Ejecutar `openspec validate hu03-publicar-convocatoria-ciclo --strict`.

- [x] Probar las ventanas consecutivas, la constancia obligatoria y el cupo disponible reducido por reservas vigentes.

## Workflow follow-up

- [x] Integrar el PR de `feature/hu03-publicar-convocatoria-ciclo` hacia `develop` (PR #97).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu03-publicar-convocatoria-ciclo`.
