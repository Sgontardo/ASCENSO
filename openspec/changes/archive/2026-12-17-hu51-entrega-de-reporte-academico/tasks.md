# Tasks: HU-51 Entregar el reporte académico del periodo

Referencias: `design.md` (decisiones 1 a 6), `docs/ddd/area-5/07`, `08`, `10`, `12`, `15`. En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Dependencia de la primera etapa

- [x] 1.1 Verificar que `area5-primera-etapa-receptor-otorgamiento` está implementado y archivado (solución `Ascenso.GestionDeBecas`, agregado `Beca`, receptor de `OfertaAceptada`/`CompromisoAprobado`, bitácora, outbox y pruebas de arquitectura)

## 2. Dominio: agregado `SeguimientoAcademico`

- [x] 2.1 Escribir las pruebas de `Promedio` (rango por escala), `ValorDeCondicion`, `EstadoDeMatricula` y `ReferenciaDeArchivo`; implementar y verificar
- [x] 2.2 Escribir las pruebas de `SeguimientoAcademico.Abrir` y `RecibirReporteDelBecario`: reporte completo (CA-51.1), promedio fuera de rango (CA-51.3), condición obligatoria faltante (CA-51.4), entrega tardía (CA-51.2), reporte de la universidad ya existente (FA-3); implementar y verificar
- [x] 2.3 Escribir las pruebas de `CorregirReporte` (antes y después de `Evaluado`, versión anterior conservada); implementar y verificar

## 3. Aplicación: casos de uso

- [x] 3.1 Definir los puertos nuevos (`ISeguimientoAcademicoRepository`, `IConfiguracionDelPrograma`, `IConsultaDePeriodos`, `IAlmacenDeArchivos`, `INotificador`, `IUsuarioActual`); verificar con `dotnet build`
- [x] 3.2 Escribir las pruebas e implementar el manejador de `PeriodoDeReporteAbierto` (idempotente por beca y periodo); verificar
- [x] 3.3 Escribir las pruebas e implementar `EntregarReporteAcademico`, `CorregirReporte` y la consulta del formulario con NSubstitute (beca ajena, periodo no cubierto, constancias, notificación al Coordinador si es tardío); verificar

## 4. Infraestructura

- [x] 4.1 Ampliar `GestionDeBecasDbContext` con los mapeos de `seguimientos_academicos`, `reportes_academicos` y `periodos_de_reporte` (concurrencia con `xmin`, unicidad por beca y periodo) y migración incremental; verificar con `dotnet ef database update`
- [x] 4.2 Implementar `SeguimientoAcademicoRepository`; verificar con pruebas de integración (Testcontainers), incluida la unicidad por beca y periodo
- [x] 4.3 Implementar `ConfiguracionDelProgramaHttp` (`GET /api/programas/{id}/configuracion`), el adaptador de periodos (Área 7) y `AlmacenDeArchivosFirebase`; verificar con un servidor HTTP simulado

## 5. API y autorización

- [x] 5.1 Agregar la política `Becario` e `IUsuarioActual` con `ClaimsDeAscenso` (`becarioId`); verificar 401 sin token y 403 con el `becarioId` de otro
- [x] 5.2 Implementar los controladores de reportes del becario (`GET /mi-beca/reportes/{periodo}`, `POST /mi-beca/reportes`, `PUT /mi-beca/reportes/{reporteId}`) con `ResultadoHttp` y registrar `PeriodoDeReporteAbierto` en el receptor de eventos; verificar de punta a punta con `WebApplicationFactory` y PostgreSQL los escenarios CA-51.1 a CA-51.5
- [x] 5.3 Agregar a `.env.example` las claves nuevas sin valores que aún no estén (`AREA3_PROGRAMAS_URL`, `AREA7_*_URL`, claves de Firebase) y documentar los endpoints con Swagger

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; `dotnet test src/GestionDeBecas/Ascenso.GestionDeBecas.sln` en verde
- [x] 6.2 Ejecutar `openspec validate hu51-entrega-de-reporte-academico --strict` y verificar que pasa

## Verificación backend del Área 5 (opción B)

- D7 usa el rol Becario y el sujeto JWT con titularidad en BD. D13 conserva `/api/seguimiento/mi-beca/reportes`.
- La entrega y la corrección usan un mismo manejador con el identificador de la versión a corregir. `ISeguimientos` agrupa persistencia y apertura. Los avisos salen del outbox y reutilizan el despachador.
- D2 consume la apertura con programa opcional. D5 se probó con HTTP simulado en `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica`. Se reutilizó Calendario.
- EF Core aplicó, revirtió y reaplicó la migración en Testcontainers mediante su API de migraciones. Se probó el almacén local y la compensación. Firebase real queda pendiente de credenciales y bucket.
- Los escenarios de la especificación se verificaron con pruebas de dominio, aplicación y PostgreSQL con WebApplicationFactory. La notificación se verifica hasta la entrega HTTP y el reintento con receptores simulados.
- Pendientes externos: emisor de apertura, consulta interna de Programas y catálogo de avisos en Comunicaciones. La evaluación de permanencia queda en HU-54.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu51-entrega-de-reporte-academico`.
- `openspec archive hu51-entrega-de-reporte-academico`.
