# Design

## Context

`Ascenso.Evaluacion` (Área 2) sigue una arquitectura Hexagonal + DDD en cuatro capas (`Domain`, `Application`, `Infrastructure`, `Api`), con CQRS vía MediatR, concurrencia optimista (`xmin` y `FOR UPDATE`/`FOR SHARE` por ciclo), bitácora inmutable y outbox transaccional despachado por Hangfire (`TrabajoDespacharOutbox` → `DespachadorDeOutbox`).

El análisis cruzado contra el resto de los microservicios (`src/Postulaciones`, `src/Programas`, `src/Comunicaciones`, `src/Reporteria`, `src/Administracion`), `docker-compose.yml` y `.env.example` mostró el estado real de las interfaces:
- **Postulaciones (Área 1):** `Evaluacion` ya cuenta con `AutenticacionDePostulaciones` (`client_credentials`, rol `ServicioInterno`) en `CatalogoDeCiclosHttp`, `CatalogoDePostulacionesHttp`, `ConsultaDeExpedienteHttp`, `CoordinacionDeEmisionHttp` y `ProyectarResultadosHttp`. Además, `ConflictosDeInteresController` en Área 1 ya acepta el sobre común `{ eventoId, tipo: "ConflictoDeInteresDeclarado", ocurridoEn, contenido }` con el cliente en `POSTULACIONES_CONFLICTOS_CLIENTES`. Sin embargo, `ProyectarResultadosHttp` aún no implementa `IManejadorDeEvento<ConflictoDeInteresDeclarado>`, `CatalogoDeCiclosHttp` descarta `periodoAcademicoId` del JSON de `GET /ciclos/{id}`, y `CatalogoDePostulacionesHttp` no intenta leer `identificacion`, `universidadId` ni `carreraId` opcionales.
- **Programas (Área 3):** `CondicionesDeOtorgamientoController` (`POST /api/programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento`) exige `PoliticaCondicionesParaCiclos` (rol `Integracion`), pero `CondicionesDelProgramaHttp` en Área 2 hace llamadas anónimas. Asimismo, `IntegracionEventosController` (`POST /internos/eventos`) exige `PoliticaIntegracionDeEventos` (rol `Integracion`), mientras que `PublicadorDeIntegracionHttp` en Área 2 envía sin JWT. Por último, `ManejadorDeSeleccionadas` espera objetos completos en `RankingEmitido.seleccionadas` (`postulacionId`, `postulanteId`, `nombreDelPostulante`, `identificacion`, `universidadId`, `carreraId`, `periodoAcademicoId`, `tieneDiscrepancia`) y esos mismos metadatos en `PostulanteDeListaDeEsperaPropuesto`.
- **Comunicaciones (Área 6):** `CatalogoDePlazos` consume `EvaluadorAsignado` y solicitó un `loteId` por operación de asignación para agrupar notificaciones sin depender de ventanas de 1 minuto.
- **Receptor de Evaluación (`EventosInternosController`):** tras el PR #178 ignora con `200 OK` cuando `montoLiberado == 0m` en `OfertaRechazada`/`OfertaExpirada`, pero `TryLeerLiberacion` y `TryLeerOfertaEmitida` aceptan `Guid.Empty` y el descarte por monto cero no deja log.

Ver `proposal.md` para la motivación completa y trazabilidad RF/RNF.

## Goals / Non-Goals

**Goals:**
- Autenticar con OAuth2 `client_credentials` (Keycloak) tanto la consulta síncrona de condiciones de otorgamiento (`CondicionesDelProgramaHttp`) como el envío asíncrono de eventos hacia `Programas` (`PublicadorDeEventosAutenticados`), evitando duplicar entregas sin token desde `EVENTOS_DESTINOS`.
- Propagar `ConflictoDeInteresDeclarado` del comité hacia Postulaciones (vía `ProyectarResultadosHttp` + `AutenticacionDePostulaciones`) y Programas (vía `PublicadorDeEventosAutenticados`).
- Extender de manera **estrictamente aditiva y retrocompatible** el modelo y los eventos `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto` para entregar los metadatos que exige `ManejadorDeSeleccionadas` de Programas sin romper `Postulaciones`, `Reporteria`, `evaluacion.outbox` ni las pruebas existentes.
- Incorporar `LoteId` (`Guid?`) en `EvaluadorAsignado` generado por `AsignarEvaluadoresHandler`.
- Blindar `EventosInternosController` contra `Guid.Empty` y añadir trazabilidad en log cuando se ignora `montoLiberado == 0`.
- Dejar listo `docker-compose.yml` (bloque `evaluacion`) y `.env.example` sin secretos, y cerrar las verificaciones manuales E2E de Flujos 1–3.

**Non-Goals:**
- No modificar código C#/TS de ningún otro microservicio (`Programas`, `Postulaciones`, `Comunicaciones`, `Reporteria`, `Administracion`, `Web`).
- No alterar el contrato vigente de `BecaRevocada`, los montos negativos (`400 Bad Request`) ni las políticas `2FA` (`amr: otp`) existentes en `Ascenso.Evaluacion.Api`.
- No modificar filas históricas ya almacenadas en `evaluacion.outbox` ni `evaluacion.bitacora`.

## Decisions

### D1. Autenticación de servicio reutilizable y soporte JWT en `CondicionesDelProgramaHttp`
- **Decisión:** Extraer la obtención de tokens `client_credentials` desde Keycloak hacia una utilidad/delegating handler reutilizable en `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Identidad/AutenticacionDeServicio.cs` (o `CredencialesDeServicio`), parametrizada por prefijo de configuración (`EVALUACION_POSTULACIONES` y `EVALUACION_PROGRAMAS`). Mantener `AutenticacionDePostulaciones` usando esa lógica compartida y agregar un `DelegatingHandler` (`AutenticacionParaProgramas` o `AutenticacionDeServicioHandler`) en `AddHttpClient<ICondicionesDelPrograma, CondicionesDelProgramaHttp>(...)` dentro de `DependencyInjection.AgregarCondicionesDelPrograma`.
- **Resolución de autoridad y credenciales:** Soportar `KEYCLOAK_AUTHORITY` o `{KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}` (con `AllowAutoRedirect = false` en el `HttpClient` de identidad). Leer `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET`.
- **Alternativa considerada:** Modificar el constructor de `CondicionesDelProgramaHttp` para pedir `IConfiguration`/`IHttpClientFactory` manualmente. Se descarta porque acoplaría el adaptador HTTP al transporte OAuth2 y rompería el patrón estándar de `HttpClient` + `DelegatingHandler` (además de mantener intacto `new CondicionesDelProgramaHttp(httpClient)` para tests aislados).
- **Comportamiento ante ausencia o rechazo de credenciales:** Si las credenciales de Programas faltan al ejecutar la llamada autenticada o Keycloak devuelve error/token vacío, lanzar `HttpRequestException` (capturada por `CondicionesDelProgramaHttp` y traducida a `RankingErrors.CondicionesNoDisponibles`). Si el desarrollador solo configuró `AREA3_PROGRAMAS_URL` sin credenciales en entornos de prueba aislados con servidor mock anónimo, considerar: si ambas `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET` están vacías, permitir no adjuntar el handler únicamente si el entorno es `Development` o documentar claramente que en modo HTTP real se requieren ambas variables y fallar en runtime al solicitar condiciones si faltan; optar por adjuntar el handler siempre que `EVALUACION_PROGRAMAS_CLIENT_ID` o `EVALUACION_PROGRAMAS_CLIENT_SECRET` estén presentes (y fuera de `Development`, exigir ambas en `AgregarCondicionesDelPrograma` o al enviar).

### D2. Publicador decorador `PublicadorDeEventosAutenticados` (`IPublicadorDeIntegracion`)
- **Decisión:** Implementar el patrón **Decorator** en `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Mensajeria/PublicadorDeEventosAutenticados.cs` envolviendo el `IPublicadorDeIntegracion` base (`PublicadorDeIntegracionHttp` o `PublicadorDeIntegracionEnLog`), siguiendo el mismo diseño ya validado en `src/Programas/Ascenso.Programas.Infrastructure/Mensajeria/PublicadorDeEventosAutenticados.cs`.
- **Eventos despachados con JWT hacia Programas:** `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` y `ConflictoDeInteresDeclarado`.
- **Configuración y deduplicación:**
  - Leer `EVALUACION_PROGRAMAS_EVENTOS_URL` (validar URI absoluta `http`/`https` y sin `UserInfo`).
  - Cuando esa URL está configurada, filtrar de los destinos de `PublicadorDeIntegracionHttp` (`EVENTOS_DESTINOS` / `EVALUACION_EVENTOS_DESTINO_URL`) cualquier URI equivalente (comparación por esquema, host, puerto y ruta sin `/` final, case-insensitive) para evitar enviar el mismo sobre dos veces (una con JWT y otra sin JWT) cuando alguien pone todos los destinos en `EVENTOS_DESTINOS`.
  - Si `EVALUACION_PROGRAMAS_EVENTOS_URL` está vacío, no se registra el decorador y se preserva 100% el comportamiento previo (`PublicadorDeIntegracionHttp` o `PublicadorDeIntegracionEnLog`).
- **Tolerancia a fallos:** Cualquier error de token o respuesta HTTP distinta de `2xx` lanza excepción antes de marcar `mensaje.ProcesadoEn` en `DespachadorDeOutbox`, dejando el mensaje pendiente con `Intentos++` para reintento idempotente conservando `mensaje.Id` (`eventoId`).

### D3. Propagación de `ConflictoDeInteresDeclarado` a Postulaciones
- **Decisión:** Extender `ProyectarResultadosHttp` en `src/Evaluacion/Ascenso.Evaluacion.Infrastructure/Postulaciones/ProyectarResultadosHttp.cs` para implementar también `IManejadorDeEvento<ConflictoDeInteresDeclarado>`.
- **Contrato hacia Postulaciones:** Invocar `POST integracion/eventos/conflictos-de-interes` (reutilizando el `HttpClient` con `AutenticacionDePostulaciones` ya registrado en `DependencyInjection.AgregarCatalogoDeCiclos`) enviando el sobre común:
  `{ eventoId, tipo = "ConflictoDeInteresDeclarado", ocurridoEn, contenido = { evaluadorId, postulanteId, postulacionId, causa, explicacion } }`.
  `ConflictosDeInteresController` en Postulaciones ya soporta `tipo`/`contenido` (además de `nombre`/`datos`) y lee `evaluadorId` y `postulanteId`.
- **Registro DI:** En `AgregarCatalogoDeCiclos`, registrar `services.AddTransient<IManejadorDeEvento<ConflictoDeInteresDeclarado>>(sp => sp.GetRequiredService<ProyectarResultadosHttp>());`. Cuando `CatalogoDeCiclos:UsarSimulado=true` en `Development`, no se dispara el envío HTTP hacia Área 1.

### D4. Metadatos de otorgamiento aditivos, migración EF Core y proyección ACL de `RankingEmitido`
- **Decisión:** Mantener una **capa anticorrupción (ACL)** y una evolución aditiva del esquema:
  1. **Puertos y adaptadores HTTP hacia Área 1:**
     - `PuertosDelCiclo.cs`: agregar parámetro opcional `Guid? PeriodoAcademicoId = null` al final de `CicloDePostulacion`. En `CatalogoDeCiclosHttp`, ampliar `CicloDelArea1` con `Guid? PeriodoAcademicoId = null` para leer `periodoAcademicoId` devuelto por `GET /ciclos/{id}`.
     - `PuertosDeAsignacion.cs`: agregar parámetros opcionales al final de `PostulacionEnEvaluacion`: `string Identificacion = ""`, `Guid? UniversidadId = null`, `Guid? CarreraId = null`. En `CatalogoDePostulacionesHttp`, ampliar `PostulacionDelArea1` con `string? Identificacion = null`, `Guid? UniversidadId = null`, `Guid? CarreraId = null`. Si `Identificacion` llega nulo o vacío, usar `NombreDelPostulante` como respaldo explícito (Postulaciones hoy coloca la identificación formateada `V-12345678` en `NombreDelPostulante`).
  2. **Dominio (`Ranking`, `ListaDeEspera`) y Aplicación (`PreparacionDeLaConsolidacion`):**
     - `PostulacionAConsolidar` y `ResultadoDeConsolidacion` (`ValoresDelRanking.cs`), `PosicionEnRanking` (`Ranking.cs`) y `EntradaDeListaDeEspera` (`EntradaDeListaDeEspera.cs`) incorporan `Identificacion`, `UniversidadId`, `CarreraId` (y `PeriodoAcademicoId` en `Ranking` / `ListaDeEspera` o en cada posición/entrada) con valores por defecto opcionales en constructores para mantener 100% compatibilidad con pruebas unitarias existentes.
     - `PreparacionDeLaConsolidacion.PrepararDatos` ya carga `CicloDePostulacion` y `PostulacionEnEvaluacion`, por lo que `ComponerEntradas` y `EmitirRankingHandler` trasladan estos valores sin consultas HTTP adicionales.
  3. **Persistencia EF Core (`EvaluacionDbContext.cs`) + migración aditiva:**
     - En `posicion_en_ranking` (`MapearRanking`) y `entrada_de_lista_de_espera` (`MapearListaDeEspera`), mapear columnas aditivas: `identificacion` (`varchar(100)`, default `""`), `universidad_id` (`uuid`, nullable), `carrera_id` (`uuid`, nullable) y `periodo_academico_id` (`uuid`, nullable) —o `periodo_academico_id` en `ranking` y `lista_de_espera` (y propagado en emisión/propuesta). Colocar `periodo_academico_id` en `ranking` y `lista_de_espera` (o en ambos) simplifica el agregado porque el periodo académico es único por ciclo.
     - Generar la migración EF Core correspondiente (`MetadatosDeOtorgamientoEnRankingYLista`) con columnas aditivas que no invaliden filas preexistentes.
  4. **Eventos de dominio y proyección específica para Programas:**
     - **`PostulanteDeListaDeEsperaPropuesto` (`EventosDeListaDeEspera.cs`):** conservar los parámetros posicionales actuales y agregar propiedades `init` aditivas:
       `public string Identificacion { get; init; } = string.Empty;`
       `public Guid? UniversidadId { get; init; }`
       `public Guid? CarreraId { get; init; }`
       `public Guid? PeriodoAcademicoId { get; init; }`
       Al serializar en camelCase produce exactamente `identificacion`, `universidadId`, `carreraId`, `periodoAcademicoId`.
     - **`RankingEmitido` (`EventosDelRanking.cs`):** conservar intacto `IReadOnlyList<PostulacionId> Seleccionadas` (para no romper `evaluacion.outbox`, `Postulaciones`, `Reporteria` ni deserialización histórica) y agregar:
       `public sealed record SeleccionadaParaOtorgamiento(PostulacionId PostulacionId, PostulanteId PostulanteId, string NombreDelPostulante, string Identificacion, Guid? UniversidadId, Guid? CarreraId, Guid? PeriodoAcademicoId, bool TieneDiscrepancia);`
       `public IReadOnlyList<SeleccionadaParaOtorgamiento> DetalleSeleccionadas { get; init; } = Array.Empty<SeleccionadaParaOtorgamiento>();`
     - **Proyección hacia Programas en `PublicadorDeEventosAutenticados`:** únicamente al construir el sobre saliente para `EVALUACION_PROGRAMAS_EVENTOS_URL`:
       - Si `mensaje.Tipo == "RankingEmitido"` y `contenido` tiene `detalleSeleccionadas` no vacío, construir un `JsonObject` clonando `contenido`, sustituir `"seleccionadas"` por el arreglo proyectado desde `detalleSeleccionadas` (asegurando UUIDs no nulos usando `Guid.Empty` si algún UUID faltase por respuesta incompleta de Área 1) y remover `"detalleSeleccionadas"` del sobre para Programas (opcional o mantenido, sustituyendo `seleccionadas` que es la propiedad que lee `ManejadorDeRankingEmitido`).
       - Si `mensaje.Tipo == "PostulanteDeListaDeEsperaPropuesto"`, asegurar que `universidadId`, `carreraId` y `periodoAcademicoId` viajen como UUID (`Guid.Empty` si fuesen `null`) para que `GetProperty(...).GetGuid()` en `ManejadorDeSeleccionadas.GuardarAsync` nunca lance excepción ni responda `500`.
- **Alternativa considerada:** Cambiar directamente `RankingEmitido.Seleccionadas` de `IReadOnlyList<PostulacionId>` a objetos complejos en el evento de dominio. Se descarta porque rompería la deserialización de mensajes históricos ya guardados en `evaluacion.outbox`/`evaluacion.bitacora` (el `SerializadorDeEventos` fallaría con `JsonException` al leer `["guid"]` como objeto). La propiedad aditiva + proyección en el publicador hacia Programas cumple el patrón ACL y garantiza cero regresiones.

### D5. Identificador de lote (`LoteId`) en `EvaluadorAsignado`
- **Decisión:** Agregar `public Guid? LoteId { get; init; }` en `src/Evaluacion/Ascenso.Evaluacion.Domain/Evaluaciones/EvaluadorAsignado.cs`.
- En `AsignarEvaluadoresHandler.Handle` generar `var loteId = Guid.NewGuid();` al inicio del lote y pasarlo mediante parámetro opcional `Guid? loteId = null` a `ServicioDeAsignacion.Asignar(...)` → `Evaluacion.Asignar(...)` → `new EvaluadorAsignado(...) { LoteId = loteId }`.
- **Retrocompatibilidad:** Al ser `Guid?` con `init`, la deserialización de eventos históricos sin `loteId` sigue funcionando sin error (`LoteId == null`) y los tests unitarios existentes que llaman `Evaluacion.Asignar(...)` o `ServicioDeAsignacion.Asignar(...)` sin ese parámetro compilan sin cambios.

### D6. Validación estricta de `Guid.Empty` y trazabilidad en `EventosInternosController`
- **Decisión:** En `src/Evaluacion/Ascenso.Evaluacion.Api/Controllers/EventosInternosController.cs`:
  - `TryLeerLiberacion`: exigir `cicloId != Guid.Empty`.
  - `TryLeerOfertaEmitida`: exigir `cicloId != Guid.Empty && postulacionId != Guid.Empty`.
  - En el bloque `if (montoLiberado == 0m && (sobre.Tipo is OfertaRechazada or OfertaExpirada))`, registrar `_logger.LogInformation("Evento {Tipo} ({EventoId}) ignorado por Ascenso.Evaluacion: montoLiberado es 0 (sin nueva liberación de cupo)", sobre.Tipo, sobre.EventoId);` antes de devolver `SobreIgnorado(sobre)`.
- No se modifica `IntegracionEventosController` (ya valida `CicloId` no vacío vía FluentValidation y solo expone el contrato directo de HU-24).

### D7. Configuración de Compose y plantilla `.env.example`
- **Decisión:** En `docker-compose.yml`, servicio `evaluacion`:
  - Fijar `KEYCLOAK_AUDIENCIA: evaluacion-api` (sin `${KEYCLOAK_AUDIENCIA:-...}` para evitar que un valor distinto en `.env` rompa la validación de audiencia del contenedor).
  - Agregar valores por defecto internos: `AREA3_PROGRAMAS_URL: ${AREA3_PROGRAMAS_URL:-http://programas:8080/api}` y `AREA7_CONFLICTOS_URL: ${AREA7_CONFLICTOS_URL:-http://administracion:8080/api}`, dejando opcional `EVALUACION_PROGRAMAS_EVENTOS_URL: ${EVALUACION_PROGRAMAS_EVENTOS_URL:-http://programas:8080/internos/eventos}` (o configurable por entorno) sin secretos ni valores quemados.
- En `.env.example`, bajo la sección `# Microservicio Evaluación (Área 2)`, documentar `EVALUACION_PROGRAMAS_EVENTOS_URL=`, `EVALUACION_PROGRAMAS_CLIENT_ID=` y `EVALUACION_PROGRAMAS_CLIENT_SECRET=` vacíos.

## Autorización por endpoint y llamada entre servicios

| Endpoint / Llamada | Dirección | Política / Autenticación | Rol / Claim requerido |
|---|---|---|---|
| `POST /internos/eventos` (Evaluación) | Entrante | `PoliticaIntegracionDeEventos` (JWT Keycloak) | Rol `Integracion`, o `Coordinador` con `amr: otp` |
| `POST /api/programas/{id}/ciclos/{cicloId}/condiciones-de-otorgamiento` | Saliente → Área 3 | OAuth2 `client_credentials` (`EVALUACION_PROGRAMAS_*`) | Rol `Integracion`, audiencia `programas-api` |
| `POST {EVALUACION_PROGRAMAS_EVENTOS_URL}` (`RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto`, `ConflictoDeInteresDeclarado`) | Saliente → Área 3 | OAuth2 `client_credentials` (`EVALUACION_PROGRAMAS_*`) | Rol `Integracion`, audiencia `programas-api` |
| `POST {AREA1_CICLOS_URL}/integracion/eventos/conflictos-de-interes` (`ConflictoDeInteresDeclarado`) | Saliente → Área 1 | `AutenticacionDePostulaciones` (`EVALUACION_POSTULACIONES_*`) | Rol `ServicioInterno` y `azp` en `POSTULACIONES_CONFLICTOS_CLIENTES` |
| `GET {AREA7_CONFLICTOS_URL}/conflictos-de-interes` | Saliente → Área 7 | `[AllowAnonymous]` en Área 7 (contrato actual) | Sin cambio en este change |

## Risks / Trade-offs

- **[Área 1 aún no incluye `universidadId`/`carreraId` en `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion`]** → **Mitigación:** El código de `CatalogoDePostulacionesHttp` lee esos campos de forma opcional (`null` si faltan) y `PublicadorDeEventosAutenticados` proyecta `Guid.Empty` al traducir hacia Programas hasta que Área 1 los añada, evitando excepciones `KeyNotFoundException` o fallos de deserialización en Evaluación.
- **[Duplicación de envío a Programas si la URL está en `EVENTOS_DESTINOS` y en `EVALUACION_PROGRAMAS_EVENTOS_URL`]** → **Mitigación:** `PublicadorDeIntegracionHttp` deduplica y excluye el URI normalizado de `EVALUACION_PROGRAMAS_EVENTOS_URL` para los tres tipos gestionados por el publicador autenticado (o para la URL dedicada).
- **[Error `CS0854` en .NET 8 con lambdas que invoquen métodos con parámetros opcionales]** → **Mitigación:** No invocar métodos con parámetros opcionales dentro de árboles de expresión (`Expression<Func<...>>`) en EF Core, NSubstitute o Hangfire.
- **[Ruptura de retrocompatibilidad en `evaluacion.outbox` o pruebas existentes de serialización]** → **Mitigación:** Conservar intactos `RankingEmitido.Seleccionadas` y la firma posicional previa de `EvaluadorAsignado` y `PostulanteDeListaDeEsperaPropuesto`, validando con pruebas explícitas de deserialización sobre JSON históricos.

## Migration Plan

1. Implementar en orden TDD dentro de `src/Evaluacion/` usando `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln`.
2. Generar migración EF Core aditiva (`dotnet ef migrations add MetadatosDeOtorgamientoEnRankingYLista`) sobre `EvaluacionDbContext` con columnas nullable / default `""` para no afectar registros existentes.
3. Aplicar configuraciones en `docker-compose.yml` y `.env.example`, verificar con `docker compose config` y `docker build -f src/Evaluacion/Dockerfile src/Evaluacion`.
4. En caso de rollback de código, los campos añadidos en `Evaluacion` y en BD son aditivos (no destructivos) y el publicador autenticado se desactiva si `EVALUACION_PROGRAMAS_EVENTOS_URL` queda vacío.
