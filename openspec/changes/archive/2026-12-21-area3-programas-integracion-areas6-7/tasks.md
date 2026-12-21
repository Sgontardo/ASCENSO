# Tasks — `area3-programas-integracion-areas6-7`

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Crear pruebas unitarias en `src/Programas/tests/Ascenso.Programas.Application.Tests/` para:
  - `AutorizacionBehavior` y `AlcanceDelProgramaBehavior` con `IAutorizacion`: permiso concedido/denegado (`403`), usuario inactivo (`403`), `IAutorizacion` devuelve `null` (`503`), `PersonalInterno` con permiso y alcance, bypass M2M/externos/Sistema y fallback cuando `autorizacion` es `null`.
  - `EmisionDeAperturasAcademicas`: emisión idempotente de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`, `desde < hasta`, `fechaLimiteDeEntrega` `YYYY-MM-DD`, no emisión parcial si el calendario falla.
- [x] 1.2 Crear pruebas de integración en `src/Programas/tests/Ascenso.Programas.Integration.Tests/` para:
  - Autorización dinámica + `PersonalInterno` + fail-closed `503` + `AutorizacionHttp` sin caché entre solicitudes.
  - `PublicadorDeIntegracionHttp` (ampliar `DespachadorDeOutboxTests`): destino con host `reporteria` (y `PROGRAMAS_BITACORA_DESTINO_URL`) recibe evento de dominio + `RegistroDeBitacora` con `eventoId` determinista y campos sensibles RD-25 eliminados, sin duplicar `programas.outbox` ni alterar `comunicaciones`/`postulacion`.
  - `BecarioHabilitado.nombre` en `TraductorDeEventosDeIntegracionTests` y `AceptarOfertaHandler` (sin datos sensibles).
  - `GET /internos/programas/{id}/responsables`: `200` con `coordinadores`, `404` programa inexistente, `503` si Administración falla, `401`/`403` sin rol `Integracion`, y `/responsable` singular intacto.
  - `GET /internos/periodos/{codigo}/en-uso`: `200 true` (en uso por programa/aporte/oferta/reserva/costo), `200 false`, `400` formato inválido, `503` si falla calendario, `401` sin JWT.
  - `GET /internos/auditoria/documentos/{documentoId}`: `CartaDeOtorgamiento` (`becaId`), `ConvenioConUniversidad` (`convenioId`), `400` `Guid.Empty`, `404` inexistente, `401`/`403` sin autorización válida o `azp` incorrecto.
  - `GET /api/programas/{id}/presupuesto?periodo=` y `GET /api/programas/universidades/{id}` con JWT M2M `Integracion` (validando `cifras` + `aportesPorDonante` en raíz y `disponible`/`datosBancarios`).
  - `GET /internos/programas/{p}/universidades/{u}/configuracion-academica`: `200` con estructura exacta esperada por Área 5, `404` si falta programa/configuración/universidad o no es elegible, `401`/`403` sin rol `Integracion`.
- [x] 1.3 Ejecutar `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` y confirmar fase roja antes de implementar.

## 2. Autorización dinámica D-A7-08 + 2FA + `PersonalInterno` (Tarea 4.1)

- [x] 2.1 Crear `Application/Autorizacion/Autorizacion.cs` (`IAutorizacion`, `ContextoDeAutorizacion`, `[RequierePermiso]`, `PermisosDeProgramas`, `Integracion.AutorizacionNoDisponible`).
- [x] 2.2 Decorar los requests humanos de `Application` con `[RequierePermiso]` **conservando `[RequiereTipoDeUsuario]` en todos los requests** (exigido por `ArchitectureTests`).
- [x] 2.3 Actualizar `AutorizacionBehavior<,>` y `AlcanceDelProgramaBehavior<,>` con parámetro opcional `IAutorizacion? autorizacion = null` y mapear `Integracion.AutorizacionNoDisponible` → `503` en `Api/Common/ResultExtensions.cs`.
- [x] 2.4 Actualizar `TiposDeUsuario`, `ClaimsDeAscenso`, `ConfiguracionDeSeguridad` (`PersonalInterno`, `ServicioInterno`, `PoliticaServicioInterno`, `PoliticaAuditoriaInterna`) y `UsuarioActualDesdeClaims`.
- [x] 2.5 Crear `Infrastructure/Adapters/Autorizacion.cs` (`AutorizacionHttp` scoped sin caché entre solicitudes, `AutorizacionSimulada` para `Development`/`Testing`, `AutorizacionNoDisponible` fail-closed) y registrarlo en `DependencyInjection.cs` (sin lanzar en startup si falta URL).

## 3. `RegistroDeBitacora` hacia Reportería (Tarea 4.3)

- [x] 3.1 Ampliar `PublicadorDeIntegracionHttp` con `IServiceScopeFactory? scopeFactory = null` y `Uri? destinoBitacora = null` opcionales para enviar `RegistroDeBitacora` con `eventoId` determinista SHA-256 y saneamiento recursivo RD-25 solo hacia Reportería, sin duplicar `programas.outbox`.
- [x] 3.2 Actualizar el registro de `PublicadorDeIntegracionHttp` en `Infrastructure/DependencyInjection.cs` leyendo `PROGRAMAS_BITACORA_DESTINO_URL`.

## 4. `BecarioHabilitado.nombre` y `GET /internos/programas/{programaId}/responsables` (Tarea 2.2)

- [x] 4.1 Ampliar `BecarioHabilitado`/`Becario.Habilitar` con `Nombre` opcional, añadir `ObtenerNombreAsync` en `IPostulacionesSeleccionadasReader`, invocarlo en `AceptarOfertaHandler` y emitir `nombre` en `TraductorDeEventosDeIntegracion` sin datos sensibles.
- [x] 4.2 Crear `IConsultaContactoUsuario`, adaptador HTTP (`AREA7_ADMINISTRACION_URL ?? AREA7_AUTORIZACION_URL`, M2M opcional `PROGRAMAS_ADMINISTRACION`) y simulado de desarrollo, query `ConsultarResponsablesDePrograma` y endpoint `GET /internos/programas/{programaId:guid}/responsables` (conservando `/responsable` singular).

## 5. Uso de periodo (Tarea 6.3) y documentos de auditoría (Tarea 5.3)

- [x] 5.1 Crear `IResolutorDePeriodoPorCodigo` (reutilizando `PeriodosParaDesembolsosHttp` + simulado solo en `Development`/`Testing`), query/handler y endpoint `GET /internos/periodos/{codigo}/en-uso` (`PoliticaServicioInterno`).
- [x] 5.2 Crear query/handler y `AuditoriaDocumentosController` (`GET /internos/auditoria/documentos/{documentoId:guid}`, `PoliticaAuditoriaInterna`) sirviendo `CartaDeOtorgamiento` (`becaId`) y `ConvenioConUniversidad` (`convenioId`).

## 6. Emisión de aperturas académicas (§2.2)

- [x] 6.1 Añadir `"PeriodoDeReporteAbierto"` y `"VentanaDeRenovacionAbierta"` a `PublicadorDeEventosAutenticados` de `destinoBecas` (`PROGRAMAS_GESTION_BECAS_*`) en `Infrastructure/DependencyInjection.cs`.
- [x] 6.2 Crear `ICalendarioParaAperturas`, `EmisionDeAperturasAcademicas` y `TrabajoEmitirAperturasAcademicas` (Hangfire), con `eventoId` determinista SHA-256, idempotencia contra `Outbox` y sin emisiones parciales ante fallo del calendario.

## 7. Contratos Área 4 §2 y Área 5 §1

- [x] 7.1 Habilitar rol `Integracion` en `PoliticaPresupuestoDelPrograma`, `PresupuestoDeProgramasQuery` y `DetalleDelPresupuestoQuery`; añadir filtro `?periodo={AAAA-N}` con `Periodo`, `Moneda = "USD"`, `LiberadoPorRevocacion` y `aportesPorDonante` filtrados por periodo (manteniendo el modo sin filtro).
- [x] 7.2 Habilitar rol `Integracion` en `GET /api/programas/universidades/{id:guid}` (`PoliticaConveniosParaIntegracion` y `ObtenerUniversidadAliadaQuery`).
- [x] 7.3 Crear `ConsultarConfiguracionAcademicaQuery`/handler y endpoint `GET /internos/programas/{programaId:guid}/universidades/{universidadId:guid}/configuracion-academica` (`PoliticaCondicionesParaCiclos`) con el contrato exacto de Área 5.

## 8. Docker Compose y `.env.example`

- [x] 8.1 Actualizar solo el bloque `programas` en `docker-compose.yml` (`AREA7_AUTORIZACION_URL`, `AREA7_ADMINISTRACION_URL`, `depends_on: administracion`).
- [x] 8.2 Añadir en `.env.example` (vacías, sin secretos) `PROGRAMAS_AUDITORIA_CLIENT_ID=`, `PROGRAMAS_BITACORA_DESTINO_URL=` y `AREA7_ADMINISTRACION_URL=`.

## 9. Verificación, sincronización y archivado

- [x] 9.1 Ejecutar `dotnet test src/Programas/Ascenso.Programas.sln --nologo` y confirmar 0 fallos (Domain, Application, Architecture e Integration, incluido `HU27_TodoRequestDeAplicacion_DeclaraSuTipoDeUsuario`).
- [x] 9.2 Ejecutar `docker compose config --quiet` y comprobar 0 errores.
- [x] 9.3 Verificar que no se añadieron referencias a `Moq`, migraciones EF Core ni secretos, y que solo se tocaron `src/Programas/**`, `docker-compose.yml`, `.env.example` y `openspec/`.
- [x] 9.4 Ejecutar `openspec validate area3-programas-integracion-areas6-7 --strict` (0 errores), sincronizar delta specs en `openspec/specs/{programas-y-fondos,control-de-acceso,bitacora-de-auditoria}/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-21-area3-programas-integracion-areas6-7/` y ejecutar `openspec validate --specs`.
