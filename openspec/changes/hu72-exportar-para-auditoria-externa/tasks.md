# Tasks: HU-72 Exportar información para auditorías externas

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-6/12-agregado-exportacion-para-auditoria.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-70.

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `ExportacionParaAuditoria` y verificar que fallan: estados, `EnlaceVigente` a los 7 y 8 días, `Regenerar` con los mismos filtros.
- [ ] 1.2 Implementar el agregado. Verificar que pasan.

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de `EstimarPaqueteDeAuditoria` y `SolicitarExportacionParaAuditoria` y verificar que fallan: vista previa, CA-72.3 (sin datos).
- [ ] 2.2 Escribir las pruebas de `GenerarPaqueteDeAuditoria` con dobles de los puertos y verificar que fallan: CA-72.1 (contenido), FA-2 (faltante), CA-72.4 (datos protegidos), rango de fechas.
- [ ] 2.3 Implementar los casos de uso y el generador. Verificar que pasan.

## 3. Infraestructura y API

- [ ] 3.1 Trabajo de Hangfire, subida a Firebase y URL firmada con vencimiento.
- [ ] 3.2 Adaptadores de `IConsultaFinanciera` e `IConsultaDeDocumentos`.
- [ ] 3.3 Endpoints con el permiso `ExportarParaAuditoria`; prueba con un Coordinador (403).
- [ ] 3.4 Registro `ExportacionParaAuditoriaGenerada` en la bitácora (CA-72.5) y aviso al solicitante (CA-72.2).

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu72-exportar-para-auditoria-externa --strict`.
- [ ] 4.3 Acordar con las Áreas 2, 3 y 4 los contratos de consulta financiera y de documentos.
