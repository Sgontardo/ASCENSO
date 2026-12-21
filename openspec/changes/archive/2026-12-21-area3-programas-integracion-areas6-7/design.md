# Diseño técnico — `area3-programas-integracion-areas6-7`

Referencias obligatorias:

- Acuerdo congelado: `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.2, §3.1, §3.3, §5.3, §6, §7.1, §7.2, §8.1, §9, §10).
- Contratos Área 4: `src/Desembolsos/CONTRATOS-PENDIENTES.md` §2 (`PresupuestoProgramaAdapter` y `DatosDePagoDelConvenioAdapter`).
- Contrato Área 5: `src/GestionDeBecas/CONTRATOS-PENDIENTES.md` §1 (`ConfiguracionAcademicaHttp.Leer()`).

## Decisión 1 — Autorización dinámica D-A7-08 + 2FA + `PersonalInterno` (Tarea 4.1)

- **Invariante crítica de arquitectura:** `DependenciasEntreCapasTests.HU27_TodoRequestDeAplicacion_DeclaraSuTipoDeUsuario` exige que **todo** `IRequest`/`IRequest<T>` en `Ascenso.Programas.Application` tenga `[RequiereTipoDeUsuario(...)]`. Conservar siempre ese atributo en cada request existente y nuevo.
- **Puerto y contrato (`Application/Autorizacion/Autorizacion.cs`):**
  - `ContextoDeAutorizacion(Guid UsuarioId, bool Activo, string Tipo, IReadOnlySet<string> Permisos, string Alcance, IReadOnlySet<Guid> Programas)` con `Tiene(string permiso)`, `TieneAlguno(IReadOnlyCollection<string> permisos)` y `TieneAccesoAlPrograma(Guid programaId)` (`Alcance == "Todos"` sin distinguir mayúsculas o `Programas.Contains(programaId)`).
  - `IAutorizacion { Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default); }`
  - `RequierePermisoAttribute(params string[] permisos)` (semántica OR entre permisos aceptados).
  - `PermisosDeProgramas`: `RegistrarProgramas`, `AprobarProgramas`, `RegistrarDonantesYAportes`, `RegistrarConvenios`, `ConfigurarProgramas`, `EmitirOfertas`, `RevisarCompromisos`, `VerConsolidadoInstitucional`, `ConsultarBitacora`.
  - Error `Integracion.AutorizacionNoDisponible` mapeado a `503 Service Unavailable` en `Api/Common/ResultExtensions.cs`.
- **Roles y políticas (`TiposDeUsuario`, `ClaimsDeAscenso`, `ConfiguracionDeSeguridad`):**
  - Añadir `TiposDeUsuario.PersonalInterno = "PersonalInterno"` y `TiposDeUsuario.ServicioInterno = "ServicioInterno"`.
  - Incluir `PersonalInterno` en `ClaimsDeAscenso.TiposDeUsuarioDelArea` y en las políticas humanas con 2FA (`PoliticaDireccion`, `PoliticaCoordinador`, `PoliticaUsuarioInterno`, `PoliticaFinanzasODireccion`, `PoliticaConveniosParaIntegracion`, `PoliticaPresupuestoDelPrograma`, `PoliticaDesembolsos`, `PoliticaHistorial`).
  - Añadir `PoliticaServicioInterno` (rol `Integracion` o `ServicioInterno`) y `PoliticaAuditoriaInterna` (rol `Integracion` y, si `PROGRAMAS_AUDITORIA_CLIENT_ID` está configurada, claim `azp == PROGRAMAS_AUDITORIA_CLIENT_ID`).
- **Behaviors (compatibles con `AutorizacionYAlcanceTests`):**
  - `AutorizacionBehavior<TRequest, TResponse>(IUsuarioActual actual, IAutorizacion? autorizacion = null)`:
    - Sin `[RequiereTipoDeUsuario]` → `ProgramaErrors.AccesoDenegado`.
    - Roles M2M (`Integracion`, `ServicioInterno`), externos (`Postulante`, `Becario`) o `Sistema` → se evalúan únicamente por `[RequiereTipoDeUsuario]` sin consultar `IAutorizacion`.
    - Personal interno (`Direccion`, `Coordinador`, `AdministradorFinanciero`, `PersonalInterno`): exige 2FA si `requisito.Requiere2FA`. Cuando `autorizacion is not null` y el request declara `[RequierePermiso]`, consulta `ObtenerContextoAsync(_actual.UsuarioId, ct)`: `null` → `503`; `!contexto.Activo || !contexto.TieneAlguno(permisos)` → `403`. Un usuario `PersonalInterno` puede pasar aunque `requisito.Tipos` solo liste roles base si su contexto dinámico otorga el permiso requerido. Si `autorizacion is null` (tests unitarios puros), conserva el comportamiento original de `[RequiereTipoDeUsuario]`.
  - `AlcanceDelProgramaBehavior<TRequest, TResponse>(IUsuarioActual actual, IProgramaRepository programas, IAutorizacion? autorizacion = null)`:
    - Mantiene la verificación `programa.EsResponsable(_actual.UsuarioId)` para `Coordinador` (CA-27.6 / FA-6).
    - Para `PersonalInterno`, si `autorizacion is not null`, verifica `contexto.TieneAccesoAlPrograma(operacion.ProgramaId)` (`null` → `503`; inactivo o fuera de alcance → `403`).
- **Adaptadores (`Infrastructure/Adapters/Autorizacion.cs`):**
  - `AutorizacionHttp` (scoped por request, **sin caché entre solicitudes** para cumplir I-T4): `GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}`, timeout 5 s, M2M opcional con prefijo `PROGRAMAS_ADMINISTRACION`. `404` → inactivo (`403`); fallo de red, timeout, `5xx`, `401`, `403` o JSON inválido → `null` (`503` fail-closed).
  - `AutorizacionSimulada` (registrada solo en `AgregarAdaptadoresSimuladosDeDesarrollo` para `Development`/`Testing`): overrides por `usuarioId` (`Configurar`, `Revocar`, `Desactivar`, `Restablecer`) y perfil base D-A7-08 desde `IUsuarioActual.Rol` (`PersonalInterno` sin override → sin permisos `403`).
  - `AutorizacionNoDisponible`: registrada por defecto cuando falta `AREA7_AUTORIZACION_URL` (no lanza en startup para no romper `DespachadorDeOutboxTests.ServiciosDeOtorgamiento`; responde `503` al usarse).

## Decisión 2 — `RegistroDeBitacora` hacia Reportería sin duplicar outbox (Tarea 4.3)

- **Compatibilidad:** `PublicadorDeIntegracionHttp(HttpClient http, IReadOnlyList<Uri> destinos, IServiceScopeFactory? scopeFactory = null, Uri? destinoBitacora = null)` conserva las llamadas existentes de 2 parámetros en `DespachadorDeOutboxTests`.
- **Invariante de persistencia:** NO se modifican `EscritorDeOutbox` ni `BandejaDeSalidaEnOutbox` (1 fila en `programas.outbox` por evento).
- **Envío selectivo:** solo cuando el host del destino contiene `reporteria` (o coincide con `PROGRAMAS_BITACORA_DESTINO_URL`, enviado una sola vez si no está ya en `_destinos`), tras el sobre de dominio envía un segundo `POST` con sobre común:
  - `eventoId` determinista: `SHA256("bitacora:{mensaje.Id:D}")` truncado a 16 bytes.
  - `tipo = "RegistroDeBitacora"`, `origen = "Ascenso.Programas"`, `ocurridoEn = mensaje.OcurridoEn`, `correlacion = mensaje.Correlacion`.
  - `contenido`: `registroId`, `eventoId`, `accion`, `evento`, `agregado`, `programaId`, `actor` (`tipo`, `usuarioId`, `rol`), `actorId`, `actorRol`, `ocurridoEn`, `justificacion` (leída de `bitacora_auditoria` vía `scopeFactory` cuando exista coincidencia por evento/agregado/actor, o extraída del payload) y `datos` saneados recursivamente (RD-25: elimina `identificacion`, `correo`, `telefono`, `numeroDeCuenta`, `cuentaBancaria`, `ingreso`, `ingresoFamiliar`, `composicionFamiliar`, `contrasena`, `password`, `otp`, `token`, `secreto`).

## Decisión 3 — `BecarioHabilitado.nombre` y `GET /internos/programas/{programaId}/responsables` (Tarea 2.2)

- **`BecarioHabilitado` con `nombre` (§3.3):**
  - Ampliar de forma retrocompatible `BecarioHabilitado(Guid BecarioId, Guid PostulanteId, Guid UsuarioId, Guid OfertaId, DateTimeOffset OcurridoEn, string? Nombre = null)` y `Becario.Habilitar(..., string? nombre = null)`.
  - Añadir `Task<string?> ObtenerNombreAsync(Guid postulacionId, CancellationToken ct = default)` en `IPostulacionesSeleccionadasReader` (lee `PostulacionSeleccionadaFila.NombreDelPostulante`).
  - Invocarlo en `AceptarOfertaHandler` al habilitar un becario nuevo.
  - En `TraductorDeEventosDeIntegracion`, incluir `nombre` cuando no sea vacío/nulo (sin `identificacion`, correo ni datos sensibles RD-25).
- **`GET /internos/programas/{programaId:guid}/responsables` (§3.1):**
  - Conservar intacto `GET /internos/programas/{programaId:guid}/responsable` (singular).
  - Añadir ruta plural con `[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]` (rol `Integracion`, audiencia `programas-api`) y query `ConsultarResponsablesDePrograma(Guid ProgramaId)` con `[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]`.
  - Si el programa no existe → `404`.
  - Resolver `nombre` y `correo` de `programa.CoordinadorId` mediante puerto `IConsultaContactoUsuario` (`GET {AREA7_ADMINISTRACION_URL ?? AREA7_AUTORIZACION_URL}/internos/usuarios/{id}/contacto`, timeout 5 s, M2M opcional `PROGRAMAS_ADMINISTRACION`). Si Administración falla o no está configurada → `503 Service Unavailable` (nunca inventar correo). En `Development`/`Testing`, si no hay URL configurada, registrar adaptador simulado determinista.
  - Respuesta `200`: `{ programaId, coordinadores: [{ usuarioId, nombre, correo }], direccion: null }`.

## Decisión 4 — `GET /internos/periodos/{codigo}/en-uso` (Tarea 6.3, CA-78.6, §8.1)

- Ruta `GET /internos/periodos/{codigo}/en-uso`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` (`Integracion` o `ServicioInterno`).
- Validar `codigo` contra `^\d{4}-[1-9]\d*$` (`400 Bad Request` si no cumple).
- Resolver `codigo` a `periodoAcademicoId` mediante `IResolutorDePeriodoPorCodigo` (usa `PeriodosParaDesembolsosHttp` contra `AREA7_CALENDARIO_URL`, o adaptador simulado en `Development`/`Testing` solo sin URL). Si el calendario devuelve `404` → `200 { codigo, enUso: false, motivo: null }`. Si el calendario falla/timeout → `503`.
- Consultar con `AsNoTracking()` si `periodoAcademicoId` aparece en `Programas` (`PeriodoInicioId`), `Aportes`, `Reservas`, `Ofertas`, `CostosDeMatricula`, `PostulacionesSeleccionadas` o `HistorialBecas`. Responder `200 { codigo, enUso, motivo }`.

## Decisión 5 — `GET /internos/auditoria/documentos/{documentoId:guid}` (Tarea 5.3, §7.1 y §7.2)

- Controlador `AuditoriaDocumentosController` con `[Route("internos/auditoria/documentos")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
- `documentoId == Guid.Empty` → `400 Bad Request`.
- Orden de búsqueda:
  1. `OfertaDeBeca` con `BecaId == documentoId` (`CartaDeOtorgamiento`) → lee `IAlmacenDeDocumentos.LeerAsync(oferta.Carta.Ruta, ct)` → `200 application/pdf`, `Content-Disposition: attachment; filename="carta-otorgamiento-{documentoId:D}.pdf"`.
  2. `Convenio` con `Id == documentoId` (`ConvenioConUniversidad`) → lee `IAlmacenDeDocumentos.LeerAsync(convenio.Documento.Ruta, ct)` → `200 application/pdf`, `Content-Disposition: attachment; filename="convenio-{documentoId:D}.pdf"`.
- Inexistente o archivo ausente en almacén → `404 Not Found`; excepción del almacén → `503 Service Unavailable`.

## Decisión 6 — Emisión idempotente de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (§2.2)

- Añadir `"PeriodoDeReporteAbierto"` y `"VentanaDeRenovacionAbierta"` a la lista de tipos de `PublicadorDeEventosAutenticados` para `destinoBecas` (`PROGRAMAS_GESTION_BECAS_*`) en `Infrastructure/DependencyInjection.cs` (además de viajar por `EVENTOS_DESTINOS` hacia Comunicaciones).
- Puerto `ICalendarioParaAperturas` (`GET {AREA7_CALENDARIO_URL}/api/calendario/periodo-actual` → `{ id, codigo, fechaInicio, fechaFin }`).
- Servicio `EmisionDeAperturasAcademicas` + trabajo Hangfire `TrabajoEmitirAperturasAcademicas` (registrado en `RegistroDeTrabajosRecurrentes`):
  - Si el calendario falla o faltan fechas, registra advertencia y NO emite aperturas parciales.
  - Recorre programas con `Estado == EstadoPrograma.Vigente` y `Configuracion != null`:
    - Si `Plazos.DiasParaReporteAcademico is > 0`: `fechaLimiteDeEntrega = fechaFin.AddDays(dias)` (`YYYY-MM-DD`), `eventoId` determinista `SHA256("PeriodoDeReporteAbierto:{programaId:D}:{periodoId:D}")[..16]`. Si no existe en `Outbox`, inserta `PeriodoDeReporteAbierto` con `{ periodoAcademicoId, periodo, fechaLimiteDeEntrega, programaId }`.
    - Si `Renovacion.VentanaDeSolicitudEnDias is > 0`: `hasta` = fin del día local `America/Caracas` (`-04:00`) de `fechaFin`, `desde = hasta.AddDays(-ventanaDias)` (`desde < hasta`), `version = 1`, `eventoId` determinista `SHA256("VentanaDeRenovacionAbierta:{programaId:D}:{periodoId:D}:v1")[..16]`. Si no existe en `Outbox`, inserta `VentanaDeRenovacionAbierta` con `{ programaId, periodoAcademicoId, periodo, desde, hasta, version }`.

## Decisión 7 — Contratos Área 4 §2 (presupuesto por periodo M2M y universidad M2M)

- **Presupuesto M2M:**
  - `PoliticaPresupuestoDelPrograma` acepta rol `Integracion` (sin 2FA) además de los roles humanos con 2FA.
  - Añadir `TiposDeUsuario.Integracion` a `[RequiereTipoDeUsuario]` en `PresupuestoDeProgramasQuery` y `DetalleDelPresupuestoQuery`.
  - `PresupuestoDeProgramaDto` añade propiedades opcionales al final (retrocompatibles): `string? Periodo = null`, `string Moneda = "USD"`, `decimal? LiberadoPorRevocacion = null`.
  - `GET /api/programas/{id:guid}/presupuesto?periodo={AAAA-N}`:
    - Sin `periodo`: mantiene comportamiento actual (`Periodo = null`, `Moneda = "USD"`).
    - Con `periodo`: valida `^\d{4}-[1-9]\d*$` (`400`), resuelve `periodoAcademicoId` (`404` si no existe, `503` si falla calendario), calcula cifras filtradas al `periodoAcademicoId` (aportes del periodo + sus ajustes, reservas vigentes/liberadas del periodo, `LiberadoPorRevocacion = Σ(MontoLiberadoOriginal ?? 0)` de reservas liberadas del periodo, y `aportesPorDonante` filtrados al periodo), devolviendo `{ cifras, aportesPorDonante }` en la raíz (100 % compatible con `PresupuestoProgramaAdapter`).
- **Universidad M2M:**
  - Cambiar `[Authorize]` de `GET /api/programas/universidades/{id:guid}` a `ClaimsDeAscenso.PoliticaConveniosParaIntegracion` (`Integracion` o roles humanos + 2FA).
  - Añadir `TiposDeUsuario.Integracion` a `[RequiereTipoDeUsuario]` en `ObtenerUniversidadAliadaQuery`.

## Decisión 8 — Contrato crítico Área 5 §1 (`configuracion-academica`)

- Ruta `GET /internos/programas/{programaId:guid}/universidades/{universidadId:guid}/configuracion-academica`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]` (rol `Integracion`), query `ConsultarConfiguracionAcademicaQuery` con `[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]`.
- Si el programa no existe, no tiene `Configuracion`, la universidad no existe o la universidad no está entre `programa.Configuracion.Universidades` → `404`.
- DTO JSON exacto que consume `ConfiguracionAcademicaHttp.Leer()` en `src/GestionDeBecas`:
  - `coordinadorId` (`Guid` no vacío)
  - `escalaMinima` (`decimal`: `universidad.Integracion?.EscalaMinima ?? 0m`)
  - `escalaMaxima` (`decimal`: `universidad.Integracion?.EscalaMaxima ?? 20m`)
  - `intercambioDeDatosHabilitado` (`bool`: `universidad.Integracion is not null`)
  - `convenioVigente` (`bool`: `universidad.EstaDisponibleEn(FechaDeCaracas.De(reloj.Ahora))`)
  - `condiciones[]`: `{ nombre, tipoDeDato (int 1..4), obligatoria, esPromedioMinimo, minimo, maximo, valorEsperado (null), campoAcademico ("Promedio" si EsPromedioMinimo, si no null), consecuencia (string enum o null) }`
  - `consecuenciaPorReporteNoEntregado` (`string`: consecuencia de la condición promedio si existe, o `"LlamadoDeAtencion"`)
  - `promedioMinimoDeRenovacion` (`decimal?`: `Configuracion.Renovacion?.PromedioMinimo`)
  - `excepcionAConclusionAutomatica` (`bool`: `Configuracion.Renovacion?.ExcepcionAConclusionAutomatica ?? false`)
  - `duracionMaximaDePausaEnDias` (`int?`: `Configuracion.Plazos?.DuracionMaximaDePausaEnDias`)

## Decisión 9 — Docker Compose y `.env.example`

- **`docker-compose.yml` (solo servicio `programas`):** añadir `AREA7_AUTORIZACION_URL: http://administracion:8080`, `AREA7_ADMINISTRACION_URL: http://administracion:8080` y `administracion: { condition: service_started }` en `depends_on`.
- **`.env.example` (bloque `# Microservicio Programas (Área 3)`):** añadir vacías `PROGRAMAS_AUDITORIA_CLIENT_ID=`, `PROGRAMAS_BITACORA_DESTINO_URL=` y `AREA7_ADMINISTRACION_URL=`.
