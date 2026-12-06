# Tasks: HU-04 Consultar las convocatorias abiertas

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md` (Lectura).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar la sección Lectura de `07-agregado-ciclo-de-postulacion.md` con el filtro por ventana y el acceso público (RD-115).
- [x] 1.2 Actualizar `16-trazabilidad-reglas.md` con HU-04 y RD-115.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `IndicadorDeElegibilidad` (CA-04.3, carrera elegible, universidad no elegible) y verificar que fallan.
- [x] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación e infraestructura

- [x] 3.1 Escribir las pruebas de integración de `ListarConvocatorias`: CA-04.1 solo Abiertos, orden por cierre, CA-04.4 próximas aperturas, ciclo vencido sin procesar no aparece. Verificar que fallan.
- [x] 3.2 Escribir las pruebas de `DetalleConvocatoria` (CA-04.2).
- [x] 3.3 Implementar las consultas y los índices. Verificar que pasan.

## 4. API y frontend

- [x] 4.1 Endpoints anónimos con token opcional; pruebas sin token (RD-115), con token sin perfil (FA-3) y con perfil.
- [x] 4.2 Páginas Convocatorias y detalle en Next.js con estados vacío y de error con Reintentar (FA-4).

## 5. Verificación de la HU

- [x] 5.1 Verificar que cada escenario del spec (CA-04.1 a CA-04.4, FA-1 a FA-4, RD-115) tiene al menos una prueba.
- [x] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 5.3 Ejecutar `openspec validate hu04-consultar-convocatorias-abiertas --strict`.

- [x] Probar que lista, detalle e inicio comparten la ventana cuando el planificador se retrasa.

## Workflow follow-up

- [x] Abrir el PR de `feature/hu04-consultar-convocatorias-abiertas` hacia `develop`; el merge lo hace Sergio.
- [x] Tras el merge, archivar con `openspec archive hu04-consultar-convocatorias-abiertas --yes`.
