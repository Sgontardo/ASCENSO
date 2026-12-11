# Tasks: HU-71 Consultar la bitácora de auditoría

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/11-agregado-registro-de-bitacora.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-70.

## 1. Consulta

- [x] 1.1 Escribir las pruebas de `ConsultarBitacora` y verificar que fallan: CA-71.1 (beca en orden), CA-71.2 (por actor), rango de fechas y acción, FA-1 (sin resultados).
- [x] 1.2 Implementar la consulta e índices. Verificar que pasan.

## 2. Alcance

- [x] 2.1 Escribir las pruebas y verificar que fallan: CA-71.4 (Coordinador solo sus programas), CA-71.5 (Administrador financiero 403), FA-3 (becario 403), sesión sin segundo factor rechazada.
- [x] 2.2 Implementar el filtro de alcance con el servicio de autorización de Administración (`/internos/autorizacion/contexto`). Verificar que pasan.

## 3. Exportación

- [x] 3.1 Escribir las pruebas de `ExportarBitacora` y del registro `BitacoraExportada`, y verificar que fallan.
- [x] 3.2 Implementar CSV y PDF con un máximo de 10 000 registros por exportación. Verificar que pasan.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba y que la API no expone edición (CA-71.3).
- [x] 4.2 Ejecutar `openspec validate hu71-consultar-bitacora-de-auditoria --strict`.
