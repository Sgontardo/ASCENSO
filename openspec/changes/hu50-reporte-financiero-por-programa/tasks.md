# Tasks: HU-50 Generar el reporte de estado financiero por programa

Referencias: `design.md` (decisiones 1 a 5), `docs/ddd/area-4/11-casos-de-uso.md` y `12-consistencia-y-concurrencia.md`. Pruebas **antes** que el código (TDD).

## 1. Aplicación

- [ ] 1.1 Escribir las pruebas del cálculo con NSubstitute: CA-50.1 (disponible 18.000 con total 50.000, comprometido 20.000, desembolsado 12.000), CA-50.2 (suspendida comprometida y revocada liberada), CA-50.3 (Devuelto no suma), fecha de corte, FA-1 (sin datos), FA-3 (filtro por donante); definir el DTO e implementar `GenerarReporteFinancieroHandler`; verificar que pasan
- [ ] 1.2 Escribir las pruebas e implementar `ExportadorCsv` y `ExportadorPdf` (CA-50.4: mismas cifras en ambos y ningún campo de nombre ni identificación); FA-4 (formato no elegido); verificar que pasan
- [ ] 1.3 Escribir las pruebas del alcance por rol: Coordinador de otro programa → `AccesoDenegado` (FA-5); implementar el behavior de alcance y verificar que pasan

## 2. Infraestructura

- [ ] 2.1 Crear la migración de `reportes_financieros` y verificar con `dotnet ef database update`
- [ ] 2.2 Implementar las consultas de lectura de desembolsos y becas por estado; verificar con pruebas de integración (Testcontainers) las cifras contra datos sembrados
- [ ] 2.3 Implementar `PresupuestoProgramaAdapter.ObtenerResumen` (HTTP al Área 3) y su versión simulada (solo `Development` y pruebas); verificar con un servidor HTTP simulado
- [ ] 2.4 Implementar el trabajo en segundo plano con Hangfire y la entrega del archivo en Firebase (`IAlmacenDeArchivos`); verificar con una prueba de integración que un reporte grande responde `202`, termina y publica `ReporteFinancieroListo` (CA-50.5) y que una confirmación de desembolso concurrente responde con normalidad
- [ ] 2.5 Verificar con una prueba de integración que `ReporteFinancieroExportado` queda en la bitácora con el usuario, los criterios, el formato y la fecha de corte

## 3. API y autorización

- [ ] 3.1 Implementar `ReportesFinancierosController` con los tres endpoints de `design.md` (decisión 5), las políticas por rol con verificación en dos pasos y `ResultadoHttp`; verificar `403` para Becario, comité y sesión sin 2FA
- [ ] 3.2 Verificar con pruebas de API (Testcontainers) CA-50.1 a CA-50.5 de punta a punta, y documentar los endpoints con Swagger
- [ ] 3.3 Agregar a `.env.example` las claves del Área 3 y de Firebase sin valores

## 4. Verificación de la HU

- [ ] 4.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [ ] 4.2 Ejecutar `openspec validate 2026-11-24-hu50-reporte-financiero-por-programa --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu50-reporte-financiero-por-programa`.
- `openspec archive 2026-11-24-hu50-reporte-financiero-por-programa`.