# Tasks: HU-72 Exportar información para auditorías externas

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-6/12-agregado-exportacion-para-auditoria.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-70.

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `ExportacionParaAuditoria` y verificar que fallan: estados, `EnlaceVigente` a los 7 y 8 días, `Regenerar` con los mismos filtros.
- [x] 1.2 Implementar el agregado. Verificar que pasan.

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de `EstimarPaqueteDeAuditoria` y `SolicitarExportacionParaAuditoria` y verificar que fallan: vista previa, CA-72.3 (sin datos).
- [x] 2.2 Escribir las pruebas de `GenerarPaqueteDeAuditoria` con dobles de los puertos y verificar que fallan: CA-72.1 (contenido), FA-2 (faltante), CA-72.4 (datos protegidos), rango de fechas.
- [x] 2.3 Implementar los casos de uso y el generador. Verificar que pasan.

## 3. Infraestructura y API

- [x] 3.1 Trabajo de Hangfire que genera el ZIP, lo guarda en la base del servicio y entrega un enlace que vence.
- [x] 3.2 Proyecciones de eventos financieros (`OfertaAceptada`, `DesembolsoPagado`/`Devuelto`, `AporteRegistrado`/`Ajustado`, presupuesto, convenios, ranking y casos límite).
- [x] 3.3 Endpoints con el permiso `ExportarParaAuditoria`; prueba con un Coordinador (403).
- [x] 3.4 Registro `ExportacionParaAuditoriaGenerada` en la bitácora (CA-72.5) y aviso al solicitante (CA-72.2).

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu72-exportar-para-auditoria-externa --strict`.
