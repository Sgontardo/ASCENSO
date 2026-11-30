# Tasks: HU-06 Cargar los documentos de soporte

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` y `12-servicios-fabricas-y-repositorios.md` con RD-120 a RD-123 y el orden de subida.
- [ ] 1.2 Cerrar el punto abierto 4 de `18-decisiones-y-supuestos.md` con 5 MB por defecto (pendiente de confirmar).

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `ValidadorArchivo` (CA-06.2, CA-06.3, RD-120) y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `CargarDocumento` y `ReemplazarDocumento` y verificar que fallan:
  - CA-06.1 versión 1 Cargada; CA-06.4 avance; CA-06.5 versión anterior conservada (RD-121);
  - tipo no requerido; FA-7 Recibida con ciclo Abierto; FA-4 ciclo Cerrado.
- [ ] 2.3 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de `CargarDocumento` con un doble de `IAlmacenDeArchivos` que falla (FA-2) y de la limpieza de huérfanos. Verificar que fallan.
- [ ] 3.2 Escribir las pruebas de `ObtenerEnlaceDeDocumento` con dueño, otro postulante (CA-06.6) y Coordinador responsable.
- [ ] 3.3 Implementar. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de documentos, versiones y huérfanos.
- [ ] 4.2 Adaptador `AlmacenFirebase` (subida y URL firmada) y adaptador en memoria; reglas de seguridad del bucket sin acceso público.
- [ ] 4.3 Trabajo de Hangfire de limpieza de huérfanos.
- [ ] 4.4 Prueba de integración: falla al confirmar la transacción deja el archivo como huérfano y el documento sin cambios.

## 5. API y autorización

- [ ] 5.1 Endpoints de la decisión 5 con el límite de tamaño de Kestrel.
- [ ] 5.2 Frontend: lista de documentos con estado, avance, mensajes de formato y tamaño e historial.

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-06.1 a CA-06.6, FA-1 a FA-4, HU-05 FA-7, RD-120 a RD-123) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu06-cargar-documentos-soporte --strict`.

- [ ] Probar el rechazo de una primera carga sobre una postulación Recibida y el bloqueo al llegar la hora del cierre aunque el estado persistido aún sea Abierto.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu06-cargar-documentos-soporte` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu06-cargar-documentos-soporte --yes`.
