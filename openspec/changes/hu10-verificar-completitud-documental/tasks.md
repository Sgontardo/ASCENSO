# Tasks: HU-10 Verificar automáticamente la completitud documental

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `09-procesos-programados-y-verificacion-documental.md` con la fecha propia (RD-130), el resumen único (RD-131) y `CompletitudDelCicloResuelta`.
- [ ] 1.2 Documentar el contrato con el Área 2 en `03-bounded-context-y-context-map.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `PoliticaCompletitudDocumental` (CA-10.1, CA-10.2, CA-10.3, FA-2) y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `Postulacion.ResolverCompletitud` (CA-10.6, CA-10.7, FA-3, RD-130). Verificar que fallan.
- [ ] 2.3 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de `ResolverCompletitud` y del resumen del ciclo (FA-4, RD-131). Verificar que fallan.
- [ ] 3.2 Escribir las pruebas de las consultas del Área 2 (CA-10.5, expediente 404).
- [ ] 3.3 Implementar. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de las columnas e índices de la decisión de migración.
- [ ] 4.2 Trabajo de Hangfire `ResolverCompletitudVencida`; prueba de doble ejecución sin duplicados.
- [ ] 4.3 Prueba de contrato con el adaptador del Área 2 (`src/Evaluacion`) para la lista y el expediente.

## 5. API y autorización

- [ ] 5.1 Endpoints internos con la política `ServicioInterno`; un token de usuario recibe 403.
- [ ] 5.2 Pruebas de API: expediente de No elegible responde 404.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-10.1 a CA-10.7, FA-1 a FA-4, RD-130, RD-131) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu10-verificar-completitud-documental --strict`.

- [ ] Probar las notificaciones en ambos resultados y reintentar tras un cierre demorado.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu10-verificar-completitud-documental` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu10-verificar-completitud-documental --yes`.
