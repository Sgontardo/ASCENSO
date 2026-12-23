# Proposal

## Why

El microservicio `Ascenso.Evaluacion` (Área 2) ya cuenta con su dominio, API, migraciones y pantallas de los Flujos 1–3 verificados con adaptadores simulados. Sin embargo, al avanzar el resto de los microservicios (`Postulaciones`, `Programas`, `GestionDeBecas`, `Comunicaciones`, `Reporteria` y `Administracion`) quedaron seis brechas concretas de interoperabilidad y cierre operativo que impiden ejecutar el flujo completo de punta a punta en el entorno integrado con Keycloak y Docker Compose:

1. **Autenticación faltante hacia Programas en condiciones de otorgamiento (`HU-20`):** `CondicionesDelProgramaHttp` invoca `POST /api/programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento` sin token JWT, mientras que Programas protege esa ruta con la política `PoliticaCondicionesParaCiclos` (rol `Integracion`), bloqueando la consolidación del ranking.
2. **Publicación saliente de eventos sin JWT hacia Programas y propagación incompleta hacia Postulaciones (`HU-17`, `HU-20`, `HU-24`):** `PublicadorDeIntegracionHttp` envía sin token JWT a `EVENTOS_DESTINOS`, por lo que Programas (`POST /internos/eventos`, política `IntegracionDeEventos`) rechaza con `401 Unauthorized` los eventos `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` y `ConflictoDeInteresDeclarado`. Además, `ProyectarResultadosHttp` no propaga `ConflictoDeInteresDeclarado` al receptor de conflictos de Postulaciones (`POST integracion/eventos/conflictos-de-interes`).
3. **Desacople de esquema en `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto` con Programas (`HU-20`, `HU-24`):** Evaluación emite `RankingEmitido.seleccionadas` como una lista de UUIDs (`IReadOnlyList<PostulacionId>`) y `PostulanteDeListaDeEsperaPropuesto` sin `identificacion`, `universidadId`, `carreraId` ni `periodoAcademicoId`. El receptor `ManejadorDeSeleccionadas.GuardarAsync` de Programas espera objetos con esos campos y falla con `500 Internal Server Error` (evidenciado en la prueba de Programas `RankingEmitidoDeEvaluacion_ConIdsEnLaSeleccion_FallaYNoLlenaLaBandeja`).
4. **Agrupación determinística por lote en `EvaluadorAsignado` (`HU-16` / `HU-64`):** Comunicaciones agrupa hoy las asignaciones del comité mediante una ventana temporal de 1 minuto y solicitó explícitamente un `loteId` por operación de asignación para no depender de esa ventana.
5. **Validación de GUID vacío y observabilidad en `EventosInternosController` (post-PR #178, `HU-24`):** tras incorporar el descarte de `montoLiberado == 0` para `OfertaRechazada` y `OfertaExpirada`, `TryLeerLiberacion` y `TryLeerOfertaEmitida` aceptan `Guid.Empty` (un `cicloId == Guid.Empty` con `montoLiberado == 0` responde `200` ignorado en lugar de `400`), y el descarte por monto cero no deja registro informativo en el log.
6. **Cableado de compose, plantilla `.env.example` y cierre E2E de Flujos 1–3:** el bloque `evaluacion` en `docker-compose.yml` hereda `${KEYCLOAK_AUDIENCIA:-evaluacion-api}` con riesgo de colisión frente a un `.env` compartido y carece de valores por defecto de red interna hacia Programas y Administración (`AREA3_PROGRAMAS_URL`, `AREA7_CONFLICTOS_URL`), `.env.example` aún no documenta `EVALUACION_PROGRAMAS_*`, y siguen pendientes las verificaciones manuales de punta a punta de los Flujos 1–3 contra la API y el portal en Docker/Keycloak.

### Trazabilidad RF / RNF

- **RF-07 (`HU-16`):** Asignación en lote de evaluadores con `loteId` compartido en `EvaluadorAsignado`.
- **RF-08 (`HU-17`) y RF-39:** Propagación de `ConflictoDeInteresDeclarado` hacia Postulaciones (Área 1) y Programas (Área 3).
- **RF-09 (`HU-20`):** Consulta autenticada de condiciones de otorgamiento en Área 3 y emisión de `RankingEmitido` compatible con el consumidor de otorgamiento sin perder compatibilidad con Área 1 ni Área 6.
- **RF-10 (`HU-24`):** Emisión de `PostulanteDeListaDeEsperaPropuesto` con los datos requeridos por otorgamiento y validación estricta de `cicloId` / `postulacionId` en `POST /internos/eventos`.
- **RF-29 (`HU-64`):** Soporte del identificador de lote de asignación para agrupación exacta de avisos al comité.
- **RF-35:** Trazabilidad en bitácora y logs estructurados al descartar cierres de oferta sin liberación de cupo (`montoLiberado == 0`).
- **RF-37:** Autenticación servicio a servicio mediante OAuth2 `client_credentials` (JWT de Keycloak) sin secretos en el código.
- **RNF (Interoperabilidad, Seguridad, Retrocompatibilidad e Idempotencia):** Contratos aditivos que conservan la deserialización de eventos históricos en `evaluacion.outbox`, deduplicación por `eventoId` y configuración declarativa por variables de entorno.

## What Changes

- Incorporar autenticación OAuth2 `client_credentials` (JWT de Keycloak) en `CondicionesDelProgramaHttp` para consumir `POST /api/programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento`.
- Agregar un publicador decorador autenticado (`PublicadorDeEventosAutenticados`) para despachar con JWT `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` y `ConflictoDeInteresDeclarado` hacia `EVALUACION_PROGRAMAS_EVENTOS_URL` sin duplicar entregas sin token desde `EVENTOS_DESTINOS`.
- Propagar `ConflictoDeInteresDeclarado` desde `ProyectarResultadosHttp` hacia el endpoint de conflictos de Postulaciones usando `AutenticacionDePostulaciones`.
- Extender de forma aditiva `CatalogoDeCiclosHttp` (`periodoAcademicoId`), `CatalogoDePostulacionesHttp` (`identificacion`, `universidadId`, `carreraId`), `Ranking`, `ListaDeEspera`, `PostulanteDeListaDeEsperaPropuesto` y `RankingEmitido` (mediante `DetalleSeleccionadas`, proyectado como `seleccionadas` en el sobre enviado a Programas), con migración EF Core aditiva y total retrocompatibilidad para mensajes históricos.
- Agregar la propiedad aditiva `LoteId` (`Guid?`) a `EvaluadorAsignado`, generada una vez por ejecución de `AsignarEvaluadores`.
- Endurecer `EventosInternosController` para rechazar `Guid.Empty` en `cicloId` y `postulacionId` (`400 Bad Request`) y registrar `LogInformation` cuando se ignore `OfertaRechazada` u `OfertaExpirada` con `montoLiberado == 0`.
- Actualizar la configuración del servicio `evaluacion` en `docker-compose.yml` y documentar `EVALUACION_PROGRAMAS_EVENTOS_URL`, `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET` en `.env.example`, completando las verificaciones E2E integradas de los Flujos 1–3.

## Capabilities

### New Capabilities
<!-- Sin capacidades nuevas: todo el alcance refuerza los contratos e integraciones de Evaluación. -->

### Modified Capabilities
- `evaluacion`: añade autenticación servicio a servicio hacia Programas, propagación autenticada de eventos de otorgamiento y conflictos hacia Programas y Postulaciones, metadatos aditivos de otorgamiento en `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto`, `LoteId` en `EvaluadorAsignado`, validación estricta de `Guid.Empty` con trazabilidad en log en `POST /internos/eventos`, y configuración Compose/`.env.example`.

## Impact

- **Microservicio afectado:** `Ascenso.Evaluacion` (`src/Evaluacion/`), más la configuración de entorno compartida en `docker-compose.yml` y `.env.example`.
- **Microservicios no modificados:** No se edita código de `Postulaciones`, `Programas`, `GestionDeBecas`, `Desembolsos`, `Comunicaciones`, `Reporteria`, `Administracion` ni `src/Web`.
- **Dependencia coordinada con Área 1 (`Postulaciones`):** `CatalogoDePostulacionesHttp` leerá `identificacion`, `universidadId` y `carreraId` de `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion` de forma opcional; mientras Área 1 aún devuelva solo `universidad` y `carrera` como texto, Evaluación conservará fallback controlado (`identificacion` desde `nombreDelPostulante` y `Guid.Empty` al proyectar `universidadId`/`carreraId` nulos hacia Programas) sin romper la consolidación ni la emisión.
- **Compatibilidad hacia atrás:** Se conservan el contrato vigente de `BecaRevocada`, el rechazo `400` para montos negativos, la política `PoliticaIntegracionDeEventos`, los endpoints existentes y la deserialización de eventos históricos de `evaluacion.outbox`.
