# Tasks: HU-52 Recibir el reporte académico desde la universidad aliada

Referencias: `design.md` y `docs/ddd/area-5/03`, `07`, `08`, `09`, `10`, `12`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `EstatusAcademicoNormalizado` y `Promedio.NormalizarA20()` (8,4/10 → 16,8/20; 16,8/20 → 16,8); implementar y verificar
- [x] 1.2 Escribir las pruebas de `RecibirReporteCertificado` (reporte con origen Universidad, vigente, discrepancia, becario ya con reporte) y de `RegistrarRetiroInformado`; implementar y verificar
- [x] 1.3 Escribir las pruebas de `ResolutorDeReporteVigente` (prevalece la universidad; conserva el del becario); implementar y verificar

## 2. Aplicación

- [x] 2.1 Definir el puerto `IProveedorEstatusAcademico` y `IFabricaDeProveedores`; verificar con `dotnet build`
- [x] 2.2 Escribir las pruebas e implementar el proceso `ConsultarReportesDeUniversidades`: idempotencia por beca y periodo, 3 intentos totales espaciados, alerta tras el tercero, continuar tras fallos por becario, no reconocido, datos inválidos, retiro; verificar con NSubstitute
- [x] 2.3 Escribir las pruebas e implementar las notificaciones al Becario y al Coordinador (certificado, discrepancia, retiro, falla)

## 3. Infraestructura

- [x] 3.1 Implementar `FabricaDeProveedoresAcademicos` y al menos dos adaptadores simulados (escala 0–10 y 0–20) con credenciales desde variables de entorno; verificar con un servidor HTTP simulado (HttpMessageHandler simulado)
- [x] 3.2 Crear la migración (respuestas para revisión, marca de discrepancia, sin certificación) y registrar el proceso en Hangfire; verificar con pruebas de integración (Testcontainers) la idempotencia y la bitácora en la misma transacción
- [x] 3.3 Agregar a `.env.example` las claves de cada universidad sin valores; verificar que no hay credenciales en el repositorio (CA-52.5)

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu52-reporte-desde-universidad --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar que la certificación y su proyección en el historial local funcionan con los datos de universidad y periodo y que los avisos salen por outbox.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu52-reporte-desde-universidad`.
- `openspec archive hu52-reporte-desde-universidad`.
