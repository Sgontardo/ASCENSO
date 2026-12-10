# Tasks: HU-06 Cargar los documentos de soporte

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `08-agregado-postulacion.md` y `12-servicios-fabricas-y-repositorios.md` con RD-120 a RD-123 y el orden de subida.
- [x] 1.2 Cerrar el punto abierto 4 de `18-decisiones-y-supuestos.md` con 5 MB por defecto (pendiente de confirmar).

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `ValidadorArchivo` (CA-06.2, CA-06.3, RD-120) y verificar que fallan.
- [x] 2.2 Escribir las pruebas de `CargarDocumento` y `ReemplazarDocumento` y verificar que fallan:
  - CA-06.1 versión 1 Cargada; CA-06.4 avance; CA-06.5 versión anterior conservada (RD-121);
  - tipo no requerido; FA-7 Recibida con ciclo Abierto; FA-4 ciclo Cerrado.
- [x] 2.3 Implementar. Verificar que pasan.

## 3. Aplicación

- [x] 3.1 Probar la carga con un doble de almacenamiento que falla (FA-2) y la limpieza de huérfanos.
- [x] 3.2 Escribir las pruebas de `ObtenerEnlaceDeDocumento` con dueño, otro postulante (CA-06.6) y Coordinador responsable.
- [x] 3.3 Implementar. Verificar que pasan.

## 4. Infraestructura

- [x] 4.1 Migración de documentos, versiones y huérfanos.
- [x] 4.2 Adaptador `AlmacenFirebase` (subida y URL firmada) y adaptador en memoria; reglas de seguridad para el bucket privado.
- [x] 4.3 Trabajo de Hangfire de limpieza de huérfanos.
- [x] 4.4 Prueba de integración: falla al confirmar la transacción deja el archivo como huérfano y el documento sin cambios.

## 5. API y autorización

- [x] 5.1 Endpoints de la decisión 5 con el límite de tamaño de Kestrel.
- [x] 5.2 Frontend: lista de documentos con estado, avance, mensajes de formato y tamaño e historial.

## 6. Verificación de la HU

- [x] 6.1 Verificar que cada escenario del spec (CA-06.1 a CA-06.6, FA-1 a FA-4, HU-05 FA-7, RD-120 a RD-123) tiene al menos una prueba.
- [x] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 6.3 Ejecutar `openspec validate hu06-cargar-documentos-soporte --strict`.

- [x] Probar el rechazo de una primera carga sobre una postulación Recibida y el bloqueo al llegar la hora del cierre aunque el estado persistido aún sea Abierto.

- [x] Verificar con almacenamiento en memoria la carga, el reemplazo, el acceso de Evaluación y el vencimiento de enlaces. Probar la firma V4 del adaptador Firebase con una clave RSA de prueba.
- Validación de despliegue diferida para Postulaciones y Evaluación. Comprobar una descarga desde el bucket configurado con las credenciales del entorno. La prueba local usa un almacén en memoria y credenciales de prueba.

## Workflow follow-up

- [x] Integrar `feature/hu06-cargar-documentos-soporte` en `develop` (PR #126).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu06-cargar-documentos-soporte`.
