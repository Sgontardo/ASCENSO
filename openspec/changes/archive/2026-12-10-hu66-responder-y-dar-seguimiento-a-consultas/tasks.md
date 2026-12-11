# Tasks: HU-66 Responder y dar seguimiento a las consultas

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-6/08-agregado-consulta.md` y `14-servicios-fabricas-y-repositorios.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-62 y HU-65.

## 1. Dominio

- [x] 1.1 Escribir las pruebas y verificar que fallan: CA-66.1 (responder → Respondida y `ConsultaRespondida`), FA-4 (respuesta vacía → error), CA-66.2 (cerrar → Cerrada), FA-3 (derivar y responder como Administrador financiero).
- [x] 1.2 Escribir las pruebas de `CalendarioDeDiasHabiles` (fin de semana) y verificar que fallan.
- [x] 1.3 Implementar los métodos y el servicio. Verificar que pasan.

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de la bandeja y verificar que fallan: CA-66.3 (filtro), CA-66.4 (alcance), FA-2 (enlace directo a otro programa), conflicto de interés → responsable alterno.
- [x] 2.2 Escribir las pruebas de `DetectarConsultasSinRespuesta` (CA-66.5, un solo aviso, reinicio al reabrir) y verificar que fallan.
- [x] 2.3 Implementar los casos de uso, la proyección y el trabajo. Verificar que pasan.

## 3. Infraestructura y API

- [x] 3.1 Migración `Hu65Hu66Consultas` (compartida con la HU-65) y trabajo horario de Hangfire.
- [x] 3.2 Endpoints de bandeja, responder, cerrar y derivar con autorización por alcance.
- [x] 3.3 Prueba de integración de tiempo real de CA-66.1.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario de `specs/consultas/spec.md` tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu66-responder-y-dar-seguimiento-a-consultas --strict`.
