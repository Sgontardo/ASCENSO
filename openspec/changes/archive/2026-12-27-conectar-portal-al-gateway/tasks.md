# Tasks

## 1. Pruebas (TDD — fase roja)

- [x] 1.1 Agregar pruebas en `src/Gateway/tests/Ascenso.Gateway.Tests/CorsTests.cs` verificando que cuando un backend destino devuelve `Access-Control-Allow-Origin` y `Access-Control-Allow-Credentials`, el Gateway responde un único valor de cada encabezado, y que `Access-Control-Expose-Headers` incluye `Content-Disposition` y `X-Correlation-Id`. Verificar que fallan antes de implementar (`dotnet test src/Gateway/Ascenso.Gateway.sln`).
- [x] 1.2 Agregar prueba en `src/Gateway/tests/Ascenso.Gateway.Tests/EnrutamientoTests.cs` verificando que `GET /api/postulaciones/postulantes/buscar?termino=V-123` enruta a `/postulantes/buscar?termino=V-123` preservando `Authorization`, y confirmar que `BloqueoInternoTests.cs` sigue cubriendo el `404` en `/api/postulaciones/internos/postulantes/buscar`.
- [x] 1.3 Agregar pruebas de integración en `src/Postulaciones/tests/Ascenso.Postulaciones.Integration.Tests/Api/` cubriendo `GET /postulantes/buscar`: `200 OK` para personal con 2FA (proyección mínima sin expediente ni datos socioeconómicos), `403 Forbidden` para `Postulante` y personal sin `amr=otp`, y `401 Unauthorized` sin token, manteniendo intactas las pruebas de `GET /internos/postulantes/buscar`. Verificar fallo previo a la implementación (`dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`).
- [x] 1.4 Actualizar y ampliar las pruebas en `src/Web/src/features/identidad/api/__tests__/calendarioYConflictosApi.test.ts` y `src/Web/src/features/postulacion/__tests__/enrutamiento.test.ts` para exigir `/api/postulaciones/postulantes/buscar` en `conflictosApi` y en los rewrites de `next.config.ts`. Verificar que fallan antes de implementar (`npm test` en `src/Web`).

## 2. Backend: Postulaciones y Gateway (fase verde)

- [x] 2.1 Agregar `[HttpGet("postulantes/buscar")]` con `[Authorize(Policy = PoliticasDeAutorizacion.PersonalConSegundoFactor)]` en `src/Postulaciones/Ascenso.Postulaciones.Api/Controllers/PostulantesController.cs`, reutilizando `BuscarPostulantesParaConflictoQuery(termino, programaId, false)` y conservando `GET /internos/postulantes/buscar` sin cambios. Registrar nota de verificación sobre auditoría/trazabilidad (la operación es de solo lectura mínima; la declaración del conflicto sí registra bitácora en Administración). Verificar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln` en verde.
- [x] 2.2 Actualizar `src/Gateway/Ascenso.Gateway.Api/Program.cs` para añadir `WithExposedHeaders("Content-Disposition", "X-Correlation-Id")` en la política `PortalWeb` y un transform global de respuesta YARP que elimine encabezados `Access-Control-*` provenientes de los backends destino. Verificar `dotnet test src/Gateway/Ascenso.Gateway.sln` en verde.

## 3. Portal Web y Docker Compose (fase verde)

- [x] 3.1 Actualizar `src/Web/src/features/identidad/api/conflictosApi.ts` y `src/Web/next.config.ts` para usar `/postulantes/buscar` en lugar de `/internos/postulantes/buscar`, conservando fallbacks locales fuera de Compose. Verificar en `src/Web`: `npm test`, `npm run lint` y `npm run build` en verde.
- [x] 3.2 Actualizar el bloque `services.web` en `docker-compose.yml` para apuntar `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_COMUNICACIONES_API_URL`, `NEXT_PUBLIC_REPORTERIA_API_URL` y `NEXT_PUBLIC_ADMINISTRACION_API_URL` a `http://localhost:${GATEWAY_PORT:-5000}`, `POSTULACIONES_API_URL` a `http://gateway:8080/api/postulaciones`, `PROGRAMAS_API_URL`, `DESEMBOLSOS_API_URL` y `GESTION_BECAS_API_URL` a `http://gateway:8080` (en `build.args` y `environment`), y añadir `gateway: { condition: service_started }` en `depends_on`. Verificar `docker compose config --quiet`.

## 4. Documentación alineada al código

- [x] 4.1 Actualizar `docs/seguridad/matriz-roles.md` agregando los 3 endpoints omitidos de Programas (`IntegracionAreas67Controllers.cs`: `ResponsablesDeProgramaController.Obtener`, `ConfiguracionAcademicaController.Obtener`, `PeriodosEnUsoController.EnUso`) y `GET /postulantes/buscar` de Postulaciones, actualizando los totales exactos (`Postulaciones`: 42, `Programas`: 76, `Total`: **325**). Verificar conteo contra los controladores.
- [x] 4.2 Actualizar `docs/acuerdos/ci-y-proteccion-de-ramas.md` cambiando la referencia de 8 a **9 soluciones `.NET`** (incluyendo `Gateway`). Verificar que no queden menciones obsoletas a 8 soluciones en ese documento.

## 5. Verificación integral y cierre

- [x] 5.1 Ejecutar `openspec validate conectar-portal-al-gateway --strict`, verificar que `git status --short` solo incluya archivos de este alcance sin secretos ni cambios fuera de ámbito, y ejecutar una comprobación real del contenedor `gateway` en `:5000` (o del stack en Compose si está activo) confirmando `200` en `/salud`, único `Access-Control-Allow-Origin` en respuestas proxiadas y `404` en `/api/postulaciones/internos/postulantes/buscar`.

## Workflow follow-up

- Sincronizar los delta specs (`api-gateway`, `postulaciones`, `web-frontend`) en `openspec/specs/` y archivar el change tras completar y validar las tareas.
- Hacer commit, push y abrir PR `feature/conectar-portal-al-gateway → develop`.
