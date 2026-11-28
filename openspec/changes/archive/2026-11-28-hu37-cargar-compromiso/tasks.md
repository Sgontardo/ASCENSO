# Tasks: HU-37 Cargar el compromiso firmado

Referencias: `design.md` (decisiones 1 a 8) y `docs/ddd/area-3/10` (INV-COM-01, 04, 05, 07). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/10`, `13`, `14`, `15` y `17` con `Cargar`, `AlertarVencimiento`, versiones, `IConsultaEstadoBeca` y los eventos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: cargar desde Pendiente y Rechazado (versiones conservadas), dueño, en revisión, aprobado, después del límite, `ArchivoFirmado` (formatos y tamaño), alerta una sola vez y solo vencido.
- [x] 2.2 Implementar hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas con dobles y verificar que fallan: cargar (firma del archivo, beca no Otorgada, sin compromiso, ajeno, falla al guardar), mi compromiso, documento, habilita desembolsos, alerta diaria, autorización y bitácora.
- [x] 3.2 Implementar comandos, consultas, servicio y puertos hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: versiones persistidas, réplica de estados de beca por eventos del Área 5, alerta por proceso.
- [x] 4.2 Mapear versiones y estados de beca, PDF del compromiso (`EscritorPdf`), trabajo diario, migración `Hu37CargaDelCompromiso`.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: CA-37.1, CA-37.2 (con rechazo simulado), FA-1, FA-4, CA-37.3, CA-37.5, documento PDF y autorización.
- [x] 5.2 Implementar las rutas y la política del becario hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
