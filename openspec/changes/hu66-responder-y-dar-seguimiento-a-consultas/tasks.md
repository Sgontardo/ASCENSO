# Tasks: HU-66 Responder y dar seguimiento a las consultas

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-6/08-agregado-consulta.md` y `14-servicios-fabricas-y-repositorios.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-62 y HU-65.

## 1. Dominio

- [ ] 1.1 Escribir las pruebas y verificar que fallan: CA-66.1 (responder → Respondida y `ConsultaRespondida`), FA-4 (respuesta vacía → error), CA-66.2 (cerrar → Cerrada), FA-3 (derivar y responder como Administrador financiero).
- [ ] 1.2 Escribir las pruebas de `CalendarioDeDiasHabiles` (fin de semana y feriados) y verificar que fallan.
- [ ] 1.3 Implementar los métodos y el servicio. Verificar que pasan.

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de la bandeja y verificar que fallan: CA-66.3 (filtro), CA-66.4 (alcance), FA-2 (enlace directo a otro programa), conflicto de interés → responsable alterno.
- [ ] 2.2 Escribir las pruebas de `DetectarConsultasSinRespuesta` (CA-66.5, un solo aviso, reinicio al reabrir) y verificar que fallan.
- [ ] 2.3 Implementar los casos de uso, la proyección y el trabajo. Verificar que pasan.

## 3. Infraestructura y API

- [ ] 3.1 Migración `Hu66SeguimientoDeConsultas` y trabajo de Hangfire.
- [ ] 3.2 Endpoints de bandeja, responder, cerrar y derivar con autorización por alcance.
- [ ] 3.3 Prueba de integración de tiempo real de CA-66.1.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario de `specs/consultas/spec.md` tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu66-responder-y-dar-seguimiento-a-consultas --strict`.
