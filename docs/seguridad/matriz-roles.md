# Matriz de roles, endpoints y menú del portal — ASCENSO

> Documento generado desde el código fuente real el **2026-12-25** para el change `seguridad-matriz-roles-y-limpieza-auditor`.
> Fuentes: `deploy/keycloak/realm-ascenso.json`, todos los `*Controller*.cs` de los 8 microservicios bajo
> `src/*/Ascenso.*.Api/Controllers/`, las políticas de `*/Seguridad/ConfiguracionDeSeguridad.cs` (y `ClaimsDeAscenso.cs`),
> `src/Web/src/shared/auth/navegacionPorRol.ts` y las guardias de `src/Web/src/app/(portal)/**/page.tsx`.

**Criterios de extracción:**
- Se leyeron los **97 controladores** (`*Controller*.cs`, 328 acciones HTTP) combinando atributos de clase y de método: `[Route]`, `[Http*]`, `[Authorize]`, `[AllowAnonymous]`, `[RequierePermiso]` y `[RequiereTipoDeUsuario]`.
- Una plantilla con `~/` en el método sobrescribe la ruta de clase (p. ej. `CartasDeOtorgamientoController.Leer`).
- Los atributos `[RequierePermiso]` y `[RequiereTipoDeUsuario]` **no aparecen en los controladores** (0 ocurrencias); residen en comandos/consultas de la capa de aplicación y se evalúan con los comportamientos de autorización. Por eso la columna *Política / Roles / Permiso* muestra la política/rol efectivo del controlador y la leyenda por servicio indica el permiso dinámico D-A7-08 cuando aplica.
- Las políticas se muestran por su nombre real de ASP.NET Core (p. ej. `ClaimsDeAscenso.PoliticaPersonal` → `Personal`).
- **0 endpoints internos/M2M anónimos** y **0 endpoints cuyo único requisito sea `[Authorize]` sin política, rol o permiso**.
- Alcance: acciones HTTP de controladores; los endpoints mínimos `/salud` y `/descargas-documentales/{token}` de `Program.cs` no forman parte del inventario de controladores.
- Los endpoints públicos por diseño (`[AllowAnonymous]`) se justifican en la sección 2; no hay secretos ni credenciales en este documento.

## 1. Catálogo oficial de roles (`deploy/keycloak/realm-ascenso.json`)

### 1.1 Roles humanos del portal (6)

| Rol | Descripción en el realm | Compuesto | 2FA (política del realm) |
|---|---|---|---|
| `Postulante` | Postulante (HU-73): cuenta propia creada desde el portal. | No | No |
| `Becario` | Becario/a: la misma cuenta del postulante al aceptar una oferta (CA-73.5). | No | No |
| `Coordinador` | Coordinador/a de programa. | Sí → `RequiereSegundoFactor` | Sí |
| `MiembroDelComite` | Miembro del comité de evaluación (interno o externo). | Sí → `RequiereSegundoFactor` | Sí |
| `AdministradorFinanciero` | Administrador/a financiero. | Sí → `RequiereSegundoFactor` | Sí |
| `Direccion` | Dirección de la Fundación. | Sí → `RequiereSegundoFactor` | Sí |

### 1.2 Roles técnicos y de compatibilidad

| Rol | Descripción / origen | Compuesto | 2FA |
|---|---|---|---|
| `PersonalInterno` | Tipos de usuario internos creados por la Dirección (HU-76). | Sí → `RequiereSegundoFactor` | Sí |
| `RequiereSegundoFactor` | Marca de los roles del personal: el inicio de sesión exige el segundo factor (HU-74, RN-12). | No | No aplica (marca) |
| `BecarioA` | Alias de compatibilidad manejado en código (`ClaimsDeAscenso.RolBecarioA` en Comunicaciones, Reportería y Administración). **No está declarado como rol de realm en `realm-ascenso.json`**; se documenta por ser referenciado en políticas. | — | — |

### 1.3 Roles M2M y externos

| Rol | Descripción en el realm | Uso |
|---|---|---|
| `Integracion` | Cuenta de servicio para integraciones. | Tokens `client_credentials` de servicios y eventos internos. |
| `ServicioInterno` | Cuenta de servicio para llamadas entre microservicios. | Rutas internas (`/internos/*`, `/api/identidad/otp/*`, etc.). |
| `Universidad` | Usuario de una universidad aliada (reportes académicos). | Universidad aliada como API externa; no es rol del portal. |

### 1.4 Retiro del rol fantasma `Auditor`

El rol `"Auditor"` **no existe en `deploy/keycloak/realm-ascenso.json`** y fue retirado de `src/Web` (`RolAscenso`, `ROLES_CONOCIDOS`, `USUARIOS_DE_PRUEBA`, `NAVEGACION`, `ROLES_DEL_PERSONAL` y `ETIQUETAS_ROL`). Las funciones de auditoría y exportación corresponden ahora únicamente a `Direccion` y `AdministradorFinanciero` (p. ej. `/reporteria/auditoria` → `AdministradorFinanciero`, `Direccion`; `/reporteria/bitacora` → `Direccion`, `Coordinador`; y la entrada de menú `comunicaciones` → solo `Direccion`). `keycloakPkce` descarta cualquier rol desconocido de `realm_access.roles`, incluido `Auditor`.

## 2. Resumen cuantitativo por microservicio

| Microservicio | Total endpoints | Con rol/política/permiso explícito | Públicos por diseño (`[AllowAnonymous]`) | Internos/M2M (total, incluye mixtos) | Internos anónimos | Solo `[Authorize]` |
|---|---:|---:|---:|---:|---:|---:|
| Área 1 · Postulaciones (`postulaciones`) | 42 | 40 | 2 | 14 | **0** | **0** |
| Área 2 · Evaluación (`evaluacion`) | 36 | 36 | 0 | 5 | **0** | **0** |
| Área 3 · Programas (`programas`) | 79 | 79 | 0 | 34 | **0** | **0** |
| Área 4 · Desembolsos (`desembolsos`) | 26 | 26 | 0 | 3 | **0** | **0** |
| Área 5 · Gestión de Becas (`gestion-de-becas`) | 59 | 59 | 0 | 15 | **0** | **0** |
| Área 6 · Comunicaciones (`comunicaciones`) | 16 | 16 | 0 | 1 | **0** | **0** |
| Área 6 · Reportería (`reporteria`) | 30 | 29 | 1 | 2 | **0** | **0** |
| Área 7 · Administración (Identidad y Calendario) (`administracion`) | 40 | 33 | 7 | 9 | **0** | **0** |
| **Total** | **328** | **318** | **10** | **83** | **0** | **0** |

### 2.1 Públicos por diseño (10 endpoints `[AllowAnonymous]`)

| Microservicio | Método y ruta | Controlador.Acción | Justificación |
|---|---|---|---|
| `postulaciones` | `GET /convocatorias` | `ConvocatoriasController.Listar` | Catálogo público de convocatorias que consulta el portal antes del login; sin datos personales. |
| `postulaciones` | `GET /convocatorias/{id:guid}` | `ConvocatoriasController.Detalle` | Detalle público de una convocatoria para postulantes anónimos; sin datos personales. |
| `reporteria` | `GET /api/reporteria/reportes-de-impacto/enlaces/{token}` | `ReportesDeImpactoController.PorEnlace` | Enlace firmado con token temporal (30 días por defecto) para que el donante descargue el PDF; única ruta anónima de Reportería. |
| `administracion` | `GET /api/calendario/periodo-actual` | `CalendarioController.PeriodoActual` | Servicio abierto de calendario consumido por otras áreas sin token (periodos académicos no sensibles). |
| `administracion` | `GET /api/calendario/periodos` | `CalendarioController.Listar` | Servicio abierto de calendario (listado de periodos) para integraciones internas y consulta pública. |
| `administracion` | `GET /api/calendario/periodos/{id:guid}` | `CalendarioController.PorId` | Servicio abierto de calendario (consulta por id) sin datos sensibles. |
| `administracion` | `GET /api/calendario/periodos/por-codigo/{codigo}` | `CalendarioController.PorCodigo` | Servicio abierto de calendario (consulta por código AAAA-N) sin datos sensibles. |
| `administracion` | `POST /api/identidad/cuentas` | `CuentasController.Crear` | Registro público de cuenta de postulante (HU-73) con verificación por correo. |
| `administracion` | `POST /api/identidad/cuentas/verificacion/reenvio` | `CuentasController.ReenviarVerificacion` | Reenvío público del correo de verificación de cuenta. |
| `administracion` | `POST /api/identidad/cuentas/recuperacion` | `CuentasController.Recuperar` | Recuperación de contraseña pública de Keycloak. |

**Verificación:** los 83 endpoints clasificados como Interno/M2M (incluidos 52 con ruta `/internos/*` o `/integracion/*`) están protegidos por política explícita (no existe ningún endpoint interno anónimo). Todos los endpoints protegidos tienen política o rol explícito; ninguno depende solo de `[Authorize]`.

## 3. Inventario completo de endpoints de los 8 microservicios

Columnas: `Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo`. La columna **2FA** resume la exigencia efectiva de `amr=otp` (políticas, middleware `SesionConDosPasosMiddleware` o verificación manual en la acción); **Tipo** distingue `Portal`, `Público` e `Interno/M2M` (mixto cuando la política acepta personal humano y cuentas de servicio).

### 3.1 Área 1 · Postulaciones — `Ascenso.Postulaciones.Api` (puerto 5001, 42 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `BusquedaDePostulantes` | `[Authorize(Policy = PoliticasDeAutorizacion.BusquedaDePostulantes)]` | ServicioInterno o personal con 2FA | Según rol | Búsqueda interna de postulantes |
| `CoordinadorDelPrograma` | `[Authorize(Policy = PoliticasDeAutorizacion.CoordinadorDelPrograma)]` | Coordinador (o Coordinador de programa) | Sí | 2FA `amr=otp`; alcance por programas autorizados |
| `ExpedientesDeEvaluacion` | `[Authorize(Policy = PoliticasDeAutorizacion.ExpedientesDeEvaluacion)]` | ServicioInterno + `azp` autorizado | No (M2M) | Cliente `POSTULACIONES_EVALUACION_CLIENT_ID` |
| `LecturaDeCiclos` | `[Authorize(Policy = PoliticasDeAutorizacion.LecturaDeCiclos)]` | ServicioInterno o Coordinador con 2FA | Según rol | Lectura de ciclos para integración o coordinación |
| `ListarDocumentos` | `[Authorize(Policy = PoliticasDeAutorizacion.ListarDocumentos)]` | Postulante verificado o Coordinador con 2FA | Según rol | Acceso documental por dueño/alcance |
| `PersonalConSegundoFactor` | `[Authorize(Policy = PoliticasDeAutorizacion.PersonalConSegundoFactor)]` | Coordinador, MiembroDelComite, Direccion, AdministradorFinanciero o PersonalInterno | Sí | `GET /postulantes/{id}` omite datos socioeconómicos sin permiso y sin postulación enviada en un programa asignado; el comité debe consultar el expediente de evaluación (HU-01, RD-103, CA-77.3) |
| `Postulante` | `[Authorize(Policy = PoliticasDeAutorizacion.Postulante)]` | Postulante con `email_verified=true` (alcance propio por `sub`) | No | Política exige rol Postulante y correo verificado; sin 2FA (CA-74.5) |
| `ReprocesarCierre` | `[Authorize(Policy = PoliticasDeAutorizacion.ReprocesarCierre)]` | ServicioInterno + `azp` autorizado | No (M2M) | Cliente `POSTULACIONES_SOPORTE_CLIENT_ID` |
| `ServicioInterno` | `[Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]` | ServicioInterno | No (M2M) | Llamada entre microservicios |
| `SolicitarEnlaceDocumental` | `[Authorize(Policy = PoliticasDeAutorizacion.SolicitarEnlaceDocumental)]` | Postulante verificado, Coordinador con 2FA o ServicioInterno | Según rol | Enlace documental temporal |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `CiclosController.DatosParaNuevoCiclo` | GET | `/programas/{programaId:guid}/nuevo-ciclo` | Política: CoordinadorDelPrograma | Sí | Portal |
| `CiclosController.PeriodosParaNuevoCiclo` | GET | `/programas/{programaId:guid}/nuevo-ciclo/periodos` | Política: CoordinadorDelPrograma | Sí | Portal |
| `CiclosController.Publicar` | POST | `/programas/{programaId:guid}/ciclos` | Política: CoordinadorDelPrograma | Sí | Portal |
| `CiclosController.Modificar` | PUT | `/ciclos/{cicloId:guid}` | Política: CoordinadorDelPrograma | Sí | Portal |
| `CiclosController.Obtener` | GET | `/ciclos/{cicloId:guid}` | Política: LecturaDeCiclos | Según rol | Interno/M2M (mixto) |
| `CiclosController.VerificarDobleBeneficio` | GET | `/ciclos/{cicloId:guid}/verificacion-doble-beneficio` | Política: Postulante | No | Portal |
| `CiclosController.ReprocesarCierre` | POST | `/ciclos/{cicloId:guid}/cierre/reprocesar` | Política: ReprocesarCierre | No (M2M) | Interno/M2M |
| `CiclosController.PeriodoEnUso` | GET | `/internos/periodos/{codigo}/en-uso` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `ConvocatoriasController.Listar` | GET | `/convocatorias` | AllowAnonymous | No | Público |
| `ConvocatoriasController.Detalle` | GET | `/convocatorias/{id:guid}` | AllowAnonymous | No | Público |
| `DocumentosController.Listar` | GET | `/postulaciones/{id:guid}/documentos` | Política: ListarDocumentos | Según rol | Portal |
| `DocumentosController.Cargar` | POST | `/postulaciones/{id:guid}/documentos/{tipo}` | Política: Postulante | No | Portal |
| `DocumentosController.Subsanar` | POST | `/postulaciones/{id:guid}/documentos/{tipo}/subsanacion` | Política: Postulante | No | Portal |
| `DocumentosController.Enlace` | GET | `/postulaciones/{id:guid}/documentos/{tipo}/versiones/{numero:int:min(1)}/enlace` | Política: SolicitarEnlaceDocumental | Según rol | Interno/M2M (mixto) |
| `EmisionDeRankingController.Reservar` | POST | `/ciclos/{ciclo:guid}/ranking/reserva-de-emision` | Política: ExpedientesDeEvaluacion | No (M2M) | Interno/M2M |
| `EmisionDeRankingController.Registrar` | POST | `/integracion/eventos/ranking-emitido` | Política: ExpedientesDeEvaluacion | No (M2M) | Interno/M2M |
| `ExpedientesDeEvaluacionController.Listar` | GET | `/ciclos/{cicloId:guid}/postulaciones` | Política: ExpedientesDeEvaluacion | No (M2M) | Interno/M2M |
| `ExpedientesDeEvaluacionController.Obtener` | GET | `/postulaciones/{id:guid}/expediente` | Política: ExpedientesDeEvaluacion | No (M2M) | Interno/M2M |
| `PostulacionesController.MisPostulaciones` | GET | `/mis-postulaciones` | Política: Postulante | No | Portal |
| `PostulacionesController.Iniciar` | POST | `/ciclos/{cicloId:guid}/postulaciones` | Política: Postulante | No | Portal |
| `PostulacionesController.Obtener` | GET | `/mis-postulaciones/{id:guid}` | Política: Postulante | No | Portal |
| `PostulacionesController.Retirar` | POST | `/mis-postulaciones/{id:guid}/retiro` | Política: Postulante | No | Portal |
| `PostulacionesController.Enviar` | POST | `/postulaciones/{id:guid}/envio` | Política: Postulante | No | Portal |
| `PostulantesController.NombreInterno` | GET | `/internos/personas/{personaId:guid}/nombre` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `PostulantesController.ContactoInterno` | GET | `/internos/personas/{personaId:guid}/contacto` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `PostulantesController.BuscarPostulantes` | GET | `/internos/postulantes/buscar` | Política: BusquedaDePostulantes | Según rol | Interno/M2M (mixto) |
| `PostulantesController.BuscarPostulantesPublico` | GET | `/postulantes/buscar` | Política: PersonalConSegundoFactor | Sí | Portal |
| `PostulantesController.ListarUniversidades` | GET | `/universidades` | Política: Postulante | No | Portal |
| `PostulantesController.ListarCarreras` | GET | `/universidades/{id:guid}/carreras` | Política: Postulante | No | Portal |
| `PostulantesController.ObtenerMiPerfil` | GET | `/perfil` | Política: Postulante | No | Portal |
| `PostulantesController.RegistrarPerfil` | POST | `/perfil` | Política: Postulante | No | Portal |
| `PostulantesController.ActualizarPerfil` | PUT | `/perfil` | Política: Postulante | No | Portal |
| `PostulantesController.ObtenerPerfilPostulante` | GET | `/postulantes/{id:guid}` | Política: PersonalConSegundoFactor | Sí | Portal |
| `ResultadosExternosController.Registrar` | POST | `/integracion/eventos/resultados-postulacion` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `ResultadosExternosController.DatosDeSeleccion` | GET | `/integracion/postulaciones/{id:guid}/datos-de-seleccion` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `VerificacionController.Ciclos` | GET | `/verificacion/ciclos` | Política: CoordinadorDelPrograma | Sí | Portal |
| `VerificacionController.Bandeja` | GET | `/ciclos/{id:guid}/verificacion` | Política: CoordinadorDelPrograma | Sí | Portal |
| `VerificacionController.Detalle` | GET | `/postulaciones/{id:guid}/verificacion` | Política: CoordinadorDelPrograma | Sí | Portal |
| `VerificacionController.Anular` | POST | `/postulaciones/{id:guid}/anulacion-no-elegible` | Política: CoordinadorDelPrograma | Sí | Portal |
| `VerificacionController.Aprobar` | POST | `/postulaciones/{id:guid}/documentos/{tipo}/versiones/{n:int:min(1)}/aprobacion` | Política: CoordinadorDelPrograma | Sí | Portal |
| `VerificacionController.Rechazar` | POST | `/postulaciones/{id:guid}/documentos/{tipo}/versiones/{n:int:min(1)}/rechazo` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ConflictosDeInteresController.Recibir` | POST | `/integracion/eventos/conflictos-de-interes` | Política: ServicioInterno | No (M2M) | Interno/M2M |

### 3.2 Área 2 · Evaluación — `Ascenso.Evaluacion.Api` (puerto 5002, 36 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `AuditoriaInterna` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]` | Integracion (+`azp` si `EVALUACION_AUDITORIA_CLIENT_ID`) | No (M2M) | Documentos de auditoría (JWT M2M) |
| `ConsultaDeEmision` | `[Authorize(Policy = ConfiguracionDeSeguridad.ConsultaDeEmision)]` | ServicioInterno + `azp` autorizado | No (M2M) | Cliente `EVALUACION_RANKING_POSTULACIONES_CLIENT_ID` |
| `CoordinadorDelPrograma` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorDelPrograma)]` | Coordinador o PersonalInterno | Sí | AdministradorFinanciero excluido (CA-77.8); permiso dinámico D-A7-08 vía `IAutorizacion` |
| `CoordinadorOJefaturaDelComite` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinadorOJefaturaDelComite)]` | Coordinador, MiembroDelComite o PersonalInterno (Jefatura/rol válido en handler) | Sí | Permiso dinámico D-A7-08; `ResolutorDeDecisor` verifica jefatura/rol y conflicto |
| `EvaluadorDelComite` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaEvaluadorDelComite)]` | MiembroDelComite o PersonalInterno | Sí | Solo evaluaciones asignadas propias (CA-77.7); permiso dinámico |
| `IntegracionDeEventos` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]` | Integracion/ServicioInterno o Coordinador con 2FA | Según rol | Eventos de integración entre áreas |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `AsignacionController.ObtenerBandeja` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/asignaciones` | Política: CoordinadorDelPrograma | Sí | Portal |
| `AsignacionController.ObtenerEvaluadoresDisponibles` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/asignaciones/postulaciones/{postulacionId:guid}/evaluadores-disponibles` | Política: CoordinadorDelPrograma | Sí | Portal |
| `AsignacionController.Asignar` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/asignaciones` | Política: CoordinadorDelPrograma | Sí | Portal |
| `AuditoriaDocumentosController.Obtener` | GET | `/internos/auditoria/documentos/{documentoId:guid}` | Política: AuditoriaInterna | No (M2M) | Interno/M2M |
| `ComiteEvaluadorController.ObtenerComite` | GET | `/api/evaluacion/programas/{programaId:guid}/comite` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ComiteEvaluadorController.BuscarCandidatos` | GET | `/api/evaluacion/programas/{programaId:guid}/comite/candidatos` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ComiteEvaluadorController.AgregarMiembros` | POST | `/api/evaluacion/programas/{programaId:guid}/comite/miembros` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ComiteEvaluadorController.DesactivarMiembro` | POST | `/api/evaluacion/programas/{programaId:guid}/comite/miembros/{usuarioId:guid}/desactivacion` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ComiteEvaluadorController.DesignarJefatura` | PUT | `/api/evaluacion/programas/{programaId:guid}/comite/jefatura` | Política: CoordinadorDelPrograma | Sí | Portal |
| `ComiteEvaluadorController.RequierenReasignacion` | GET | `/api/evaluacion/programas/{programaId:guid}/evaluaciones/requieren-reasignacion` | Política: CoordinadorDelPrograma | Sí | Portal |
| `EstadoDelRankingController.Obtener` | GET | `/api/evaluacion/ciclos/{ciclo:guid}/ranking/emitido` | Política: ConsultaDeEmision | No (M2M) | Interno/M2M |
| `EventosInternosController.Recibir` | POST | `/internos/eventos` | Política: IntegracionDeEventos | Según rol | Interno/M2M (mixto) |
| `IntegracionEventosController.CupoLiberado` | POST | `/api/evaluacion/integracion/eventos/cupo-liberado` | Política: IntegracionDeEventos | Según rol | Interno/M2M (mixto) |
| `IntegracionEventosController.OfertaEmitida` | POST | `/api/evaluacion/integracion/eventos/oferta-emitida` | Política: IntegracionDeEventos | Según rol | Interno/M2M (mixto) |
| `ListaDeEsperaController.Obtener` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/lista-de-espera` | Política: CoordinadorDelPrograma | Sí | Portal |
| `MisEvaluacionesController.ObtenerBandeja` | GET | `/api/evaluacion/mis-evaluaciones` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.Obtener` | GET | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.ObtenerExpediente` | GET | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/expediente` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.DeclararSinConflicto` | POST | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/declaracion-sin-conflicto` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.DeclararConflicto` | POST | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/declaracion-de-conflicto` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.GuardarBorrador` | PUT | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/borrador` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.Enviar` | POST | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/envio` | Política: EvaluadorDelComite | Sí | Portal |
| `MisEvaluacionesController.ObtenerPuntuacionesDelComite` | GET | `/api/evaluacion/mis-evaluaciones/{evaluacionId:guid}/puntuaciones-del-comite` | Política: EvaluadorDelComite | Sí | Portal |
| `RankingController.Obtener` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking` | Política: CoordinadorOJefaturaDelComite | Sí | Portal |
| `RankingController.Consolidar` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/consolidacion` | Política: CoordinadorOJefaturaDelComite + CoordinadorDelPrograma | Sí | Portal |
| `RankingController.Emitir` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/emision` | Política: CoordinadorOJefaturaDelComite + CoordinadorDelPrograma | Sí | Portal |
| `RankingController.ObtenerDiscrepancia` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/postulaciones/{postulacionId:guid}/discrepancia` | Política: CoordinadorOJefaturaDelComite + CoordinadorDelPrograma | Sí | Portal |
| `RankingController.PedirEvaluacionAdicional` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/postulaciones/{postulacionId:guid}/evaluaciones-adicionales` | Política: CoordinadorOJefaturaDelComite + CoordinadorDelPrograma | Sí | Portal |
| `RankingController.ConfirmarPuntajeEnDiscrepancia` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/postulaciones/{postulacionId:guid}/confirmacion-puntaje` | Política: CoordinadorOJefaturaDelComite + CoordinadorDelPrograma | Sí | Portal |
| `RankingController.ObtenerCasoLimite` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/casos-limite/{casoLimiteId:guid}` | Política: CoordinadorOJefaturaDelComite | Sí | Portal |
| `RankingController.ResolverCasoLimite` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking/casos-limite/{casoLimiteId:guid}/resolucion` | Política: CoordinadorOJefaturaDelComite | Sí | Portal |
| `RevisionController.ObtenerAvance` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/revision` | Política: CoordinadorDelPrograma | Sí | Portal |
| `RevisionController.Cerrar` | POST | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/revision/cierre` | Política: CoordinadorDelPrograma | Sí | Portal |
| `RubricaController.Obtener` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/rubrica` | Política: CoordinadorDelPrograma | Sí | Portal |
| `RubricaController.ObtenerDelCicloAnterior` | GET | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/rubrica/ciclo-anterior` | Política: CoordinadorDelPrograma | Sí | Portal |
| `RubricaController.Guardar` | PUT | `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/rubrica` | Política: CoordinadorDelPrograma | Sí | Portal |

### 3.3 Área 3 · Programas — `Ascenso.Programas.Api` (puerto 5003, 79 endpoints)

La prueba `MatrizDeProgramasTests` compara acción, verbo y ruta de esta sección con el ensamblado de la API. Para recibir `OfertaEmitida` se requiere además el cliente `GESTION_BECAS_PROGRAMAS_CLIENT_ID` y la escritura de Programas pausada. El acceso a cartas de Gestión exige el cliente `GESTION_BECAS_PRESUPUESTO_CLIENT_ID`. Solo puede guardar o borrar cartas en `cartas/gestion/` con esa misma pausa.

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `AuditoriaInterna` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]` | Integracion (+`azp` si `PROGRAMAS_AUDITORIA_CLIENT_ID`) | No (M2M) | Documentos de auditoría |
| `BeneficiosParaPostular` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaBeneficiosParaPostular)]` | Integracion | No (M2M) | Integración con Área 1 |
| `CondicionesParaCiclos` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaCondicionesParaCiclos)]` | Integracion | No (M2M) | Integración servicio a servicio |
| `ConveniosParaIntegracion` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaConveniosParaIntegracion)]` | Integracion (M2M) o Direccion/Coordinador/PersonalInterno con 2FA | Según rol | Convenios para Área 1 |
| `HabilitaDesembolsos` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaDesembolsos)]` | Integracion (M2M) o AdministradorFinanciero/Direccion/PersonalInterno con 2FA | Según rol | CA-37.3: ¿habilita desembolsos? |
| `HistorialDeBecas2FA` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaHistorial)]` | Coordinador, Direccion, AdministradorFinanciero o PersonalInterno | Sí | Historial de becas |
| `IntegracionDeEventos` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracionDeEventos)]` | Integracion/ServicioInterno (M2M) o Direccion con 2FA | Según rol | Eventos de integración |
| `PresupuestoDelPrograma2FA` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaPresupuestoDelPrograma)]` | Integracion (M2M) o Direccion/AdministradorFinanciero/Coordinador/PersonalInterno con 2FA | Según rol | Cifras del programa |
| `RequiereBecario` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]` | Becario | No | Compromiso del becario |
| `RequiereCoordinador2FA` | `[Authorize(Policy = "RequiereCoordinador2FA")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaCoordinador)]` | Coordinador o PersonalInterno | Sí | Alcance de programa en handler + permiso dinámico D-A7-08 |
| `RequiereDireccion2FA` | `[Authorize(Policy = "RequiereDireccion2FA")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]` | Direccion o PersonalInterno | Sí | 2FA + permiso dinámico D-A7-08 vía `IAutorizacion`; comandos/consultas llevan `[RequiereTipoDeUsuario]`/`[RequierePermiso]` en capa de aplicación |
| `RequiereFinanzasODireccion2FA` | `[Authorize(Policy = "RequiereFinanzasODireccion2FA")]` | AdministradorFinanciero, Direccion o PersonalInterno | Sí | Permiso dinámico D-A7-08 |
| `RequierePostulante` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaPostulante)]` | Postulante | No | Respuesta de oferta propia |
| `RequiereUsuarioInterno2FA` | `[Authorize(Policy = "RequiereUsuarioInterno2FA")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioInterno)]` | Coordinador, Direccion o PersonalInterno | Sí | Permiso dinámico D-A7-08 |
| `ReservasDePresupuesto` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaReservasDePresupuesto)]` | Integracion | No (M2M) | Reserva/libera presupuesto para Áreas 4 y 5 |
| `ServicioInterno` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` | ServicioInterno | No (M2M) | Consulta de uso de periodos (CA-78.6) |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `AportesController.RegistrarAporte` | POST | `/api/programas/{programaId:guid}/aportes` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `AportesController.RegistrarAjuste` | POST | `/api/programas/{programaId:guid}/aportes/{aporteId:guid}/ajustes` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `AportesController.Consultar` | GET | `/api/programas/aportes` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `AprobacionDeProgramasController.Pendientes` | GET | `/api/programas/pendientes-de-aprobacion` | Política: RequiereDireccion2FA | Sí | Portal |
| `AprobacionDeProgramasController.Resumen` | GET | `/api/programas/{id:guid}/resumen-de-revision` | Política: RequiereDireccion2FA | Sí | Portal |
| `AprobacionDeProgramasController.Aprobar` | POST | `/api/programas/{id:guid}/aprobacion` | Política: RequiereDireccion2FA | Sí | Portal |
| `AprobacionDeProgramasController.Devolver` | POST | `/api/programas/{id:guid}/devolucion` | Política: RequiereDireccion2FA | Sí | Portal |
| `AprobacionDeProgramasController.PuedePublicarCiclos` | GET | `/api/programas/{id:guid}/puede-publicar-ciclos` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `AuditoriaDocumentosController.Obtener` | GET | `/internos/auditoria/documentos/{documentoId:guid}` | Política: AuditoriaInterna | No (M2M) | Interno/M2M |
| `BeneficiosParaPostularController.ConsultarBecas` | POST | `/api/programas/beneficios-para-postular` | Política: BeneficiosParaPostular | No (M2M) | Interno/M2M |
| `BeneficiosParaPostularController.ConsultarPrograma` | GET | `/api/programas/{programaId:guid}/configuracion-para-postular` | Política: BeneficiosParaPostular | No (M2M) | Interno/M2M |
| `ResponsablesDeProgramaController.Obtener` | GET | `/internos/programas/{programaId:guid}/responsables` | Política: CondicionesParaCiclos | No (M2M) | Interno/M2M |
| `ConfiguracionAcademicaController.Obtener` | GET | `/internos/programas/{programaId:guid}/universidades/{universidadId:guid}/configuracion-academica` | Política: CondicionesParaCiclos | No (M2M) | Interno/M2M |
| `PeriodosEnUsoController.EnUso` | GET | `/internos/periodos/{codigo}/en-uso` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.LeerDeGestion` | GET | `/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}/gestion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.GuardarDeGestion` | PUT | `/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}/gestion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.EliminarDeGestion` | DELETE | `/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}/gestion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.Leer` | GET | `/internos/otorgamiento/programas/{programaId:guid}/cartas/{ofertaId:guid}` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.Guardar` | PUT | `/internos/ensayo/programas/{programaId:guid}/cartas/{ofertaId:guid}` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CartasDeOtorgamientoController.Eliminar` | DELETE | `/internos/ensayo/programas/{programaId:guid}/cartas/{ofertaId:guid}` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `CompromisoDelBecarioController.Obtener` | GET | `/api/programas/becas/{becaId:guid}/compromiso` | Política: RequiereBecario | No | Portal |
| `CompromisoDelBecarioController.Documento` | GET | `/api/programas/becas/{becaId:guid}/compromiso/documento` | Política: RequiereBecario | No | Portal |
| `CompromisoDelBecarioController.Cargar` | POST | `/api/programas/becas/{becaId:guid}/compromiso/versiones` | Política: RequiereBecario | No | Portal |
| `CompromisoDelBecarioController.HabilitaDesembolsos` | GET | `/api/programas/becas/{becaId:guid}/compromiso/habilita-desembolsos` | Política: HabilitaDesembolsos | Según rol | Interno/M2M (mixto) |
| `CondicionesDeOtorgamientoController.Consultar` | POST | `/api/programas/{programaId:guid}/ciclos/{cicloId:guid}/condiciones-de-otorgamiento` | Política: CondicionesParaCiclos | No (M2M) | Interno/M2M |
| `CondicionesParaCiclosController.Obtener` | GET | `/api/programas/{programaId:guid}/condiciones-para-ciclo` | Política: CondicionesParaCiclos | No (M2M) | Interno/M2M |
| `ResponsableDeProgramaController.Obtener` | GET | `/internos/programas/{programaId:guid}/responsable` | Política: CondicionesParaCiclos | No (M2M) | Interno/M2M |
| `ConfiguracionDelProgramaController.UniversidadesElegibles` | GET | `/api/programas/{id:guid}/universidades-elegibles` | Política: RequiereCoordinador2FA | Sí | Portal |
| `ConfiguracionDelProgramaController.Obtener` | GET | `/api/programas/{id:guid}/configuracion` | Política: RequiereCoordinador2FA | Sí | Portal |
| `ConfiguracionDelProgramaController.Guardar` | PUT | `/api/programas/{id:guid}/configuracion` | Política: RequiereCoordinador2FA | Sí | Portal |
| `ConfiguracionDelProgramaController.Enviar` | POST | `/api/programas/{id:guid}/configuracion/enviar` | Política: RequiereCoordinador2FA | Sí | Portal |
| `DonantesController.Registrar` | POST | `/api/programas/donantes` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `DonantesController.Buscar` | GET | `/api/programas/donantes` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `DonantesController.Obtener` | GET | `/api/programas/donantes/{id:guid}` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `DonantesController.ActualizarContacto` | PUT | `/api/programas/donantes/{id:guid}/contacto` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `DonantesController.Desactivar` | POST | `/api/programas/donantes/{id:guid}/desactivacion` | Política: RequiereFinanzasODireccion2FA | Sí | Portal |
| `HistorialDeBecasController.Consultar` | GET | `/api/programas/historial` | Política: HistorialDeBecas2FA | Sí | Portal |
| `IntegracionEventosController.Recibir` | POST | `/internos/eventos` | Política: IntegracionDeEventos | Según rol | Interno/M2M (mixto) |
| `MisOfertasController.Obtener` | GET | `/api/programas/ofertas/{id:guid}` | Política: RequierePostulante | No | Portal |
| `MisOfertasController.Carta` | GET | `/api/programas/ofertas/{id:guid}/carta` | Política: RequierePostulante | No | Portal |
| `MisOfertasController.Aceptar` | POST | `/api/programas/ofertas/{id:guid}/aceptacion` | Política: RequierePostulante | No | Portal |
| `MisOfertasController.Rechazar` | POST | `/api/programas/ofertas/{id:guid}/rechazo` | Política: RequierePostulante | No | Portal |
| `OfertasController.Seleccionadas` | GET | `/api/programas/{id:guid}/postulaciones-seleccionadas` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `OfertasController.Emitir` | POST | `/api/programas/{id:guid}/ofertas` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `PreparacionDeOtorgamientoController.PrepararAceptacion` | POST | `/internos/otorgamiento/programas/{programaId:guid}/preparacion-aceptacion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.ValidarRevision` | POST | `/internos/otorgamiento/programas/{programaId:guid}/validar-revision` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.GuardarCompromiso` | PUT | `/internos/otorgamiento/becas/{becaId:guid}/compromisos/{archivoId:guid}` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.DatosCompromiso` | POST | `/internos/otorgamiento/programas/{programaId:guid}/datos-compromiso` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.GenerarDocumento` | POST | `/internos/otorgamiento/compromisos/documento` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.LeerCompromiso` | POST | `/internos/otorgamiento/compromisos/archivo` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PreparacionDeOtorgamientoController.Consultar` | POST | `/internos/otorgamiento/programas/{programaId:guid}/postulaciones/{postulacionId:guid}/preparacion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `PresupuestoDeProgramasController.Listar` | GET | `/api/programas/presupuesto` | Política: PresupuestoDelPrograma2FA | Según rol | Interno/M2M (mixto) |
| `PresupuestoDeProgramasController.Detalle` | GET | `/api/programas/{id:guid}/presupuesto` | Política: PresupuestoDelPrograma2FA | Según rol | Interno/M2M (mixto) |
| `ProgramasDeBecaController.Registrar` | POST | `/api/programas` | Política: RequiereDireccion2FA | Sí | Portal |
| `ProgramasDeBecaController.Modificar` | PUT | `/api/programas/{id:guid}` | Política: RequiereDireccion2FA | Sí | Portal |
| `ProgramasDeBecaController.CambiarCoordinador` | PUT | `/api/programas/{id:guid}/coordinador` | Política: RequiereDireccion2FA | Sí | Portal |
| `ReservasDePresupuestoController.Reservar` | POST | `/api/programas/{id:guid}/reservas` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `ReservasDePresupuestoController.Liberar` | POST | `/api/programas/{id:guid}/reservas/{origenId:guid}/liberacion` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `ReservasDePresupuestoController.VincularABeca` | PUT | `/api/programas/{id:guid}/reservas/{reservaId:guid}/vinculo-beca` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `ReservasDePresupuestoController.ConsultarOperacion` | GET | `/api/programas/{id:guid}/reservas/operaciones/{operacionId:guid}` | Política: ReservasDePresupuesto | No (M2M) | Interno/M2M |
| `ReservasDePresupuestoController.Consultar` | GET | `/api/programas/{id:guid}/reservas` | Política: PresupuestoDelPrograma2FA | Según rol | Interno/M2M (mixto) |
| `RevisionDeCompromisosController.PorRevisar` | GET | `/api/programas/compromisos/por-revisar` | Política: RequiereCoordinador2FA | Sí | Portal |
| `RevisionDeCompromisosController.Archivo` | GET | `/api/programas/compromisos/{id:guid}/versiones/{numero:int:min(1)}/archivo` | Política: RequiereCoordinador2FA | Sí | Portal |
| `RevisionDeCompromisosController.Aprobar` | POST | `/api/programas/compromisos/{id:guid}/aprobacion` | Política: RequiereCoordinador2FA | Sí | Portal |
| `RevisionDeCompromisosController.Rechazar` | POST | `/api/programas/compromisos/{id:guid}/rechazo` | Política: RequiereCoordinador2FA | Sí | Portal |
| `UniversidadesAliadasController.Registrar` | POST | `/api/programas/universidades` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.Buscar` | GET | `/api/programas/universidades` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `UniversidadesAliadasController.Obtener` | GET | `/api/programas/universidades/{id:guid}` | Política: ConveniosParaIntegracion | Según rol | Interno/M2M (mixto) |
| `UniversidadesAliadasController.Renovar` | POST | `/api/programas/universidades/{id:guid}/convenios` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.AgregarCarrera` | POST | `/api/programas/universidades/{id:guid}/carreras` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.RetirarCarrera` | POST | `/api/programas/universidades/{id:guid}/carreras/{carreraId:guid}/retiro` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.DocumentoDelConvenio` | GET | `/api/programas/universidades/{id:guid}/convenios/{convenioId:guid}/documento` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `UniversidadesAliadasController.HistorialDeCostos` | GET | `/api/programas/universidades/{id:guid}/costos` | Política: RequiereUsuarioInterno2FA | Sí | Portal |
| `UniversidadesAliadasController.RegistrarCostos` | POST | `/api/programas/universidades/{id:guid}/costos` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.CorregirCosto` | PUT | `/api/programas/universidades/{id:guid}/costos/{carreraId:guid}/{periodoId:guid}` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.SolicitarCambioDeDatosBancarios` | POST | `/api/programas/universidades/{id:guid}/datos-bancarios/solicitud` | Política: RequiereDireccion2FA | Sí | Portal |
| `UniversidadesAliadasController.ConfirmarCambioDeDatosBancarios` | PUT | `/api/programas/universidades/{id:guid}/datos-bancarios` | Política: RequiereDireccion2FA | Sí | Portal |
| `ConveniosController.UniversidadesVigentes` | GET | `/api/programas/convenios/universidades-vigentes` | Política: ConveniosParaIntegracion | Según rol | Interno/M2M (mixto) |
| `ConveniosController.Carreras` | GET | `/api/programas/convenios/universidades/{id:guid}/carreras` | Política: ConveniosParaIntegracion | Según rol | Interno/M2M (mixto) |

### 3.4 Área 4 · Desembolsos — `Ascenso.Desembolsos.Api` (puerto 5004, 26 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `AdministradorFinanciero` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaAdministradorFinanciero)]` | AdministradorFinanciero | Sí | 2FA transversal del personal |
| `AdministradorFinancieroOIntegracion` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaFinanzasOIntegracion)]` | Integracion (M2M) o AdministradorFinanciero con 2FA | Según rol | Finanzas o integración |
| `AlertasDeRevisionDeSuspension` | `[Authorize(Policy = "AlertasDeRevisionDeSuspension")]` | Coordinador | Sí | Revisión de suspensiones con 2FA |
| `AuditoriaInterna` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]` | Integracion (+`azp` si `DESEMBOLSOS_AUDITORIA_CLIENT_ID`) | No (M2M) | Documentos de auditoría |
| `Becario` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]` | Becario con claim `becarioId` válido | No | Datos propios; dueño por `sub`/`becarioId` |
| `Integracion` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaIntegracion)]` | Integracion | No (M2M) | Eventos internos |
| `ReportesFinancieros` | `[Authorize(Policy = ClaimsDeAscenso.Reportes)]` | AdministradorFinanciero, Direccion o Coordinador | Sí | Reportes financieros con 2FA |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `AlertasDeRevisionController.Obtener` | GET | `/api/desembolsos/alertas/revision-de-suspension` | Política: AlertasDeRevisionDeSuspension | Sí | Portal |
| `AuditoriaDocumentosController.Descargar` | GET | `/internos/auditoria/documentos/{documentoId:guid}` | Política: AuditoriaInterna | No (M2M) | Interno/M2M |
| `CalendarioController.BecasPorProgramar` | GET | `/api/desembolsos/becas-por-programar` | Política: AdministradorFinanciero | Sí | Portal |
| `CalendarioController.Proponer` | POST | `/api/desembolsos/becas/{becaId:guid}/calendario/propuesta` | Política: AdministradorFinanciero | Sí | Portal |
| `CalendarioController.Programar` | POST | `/api/desembolsos/becas/{becaId:guid}/calendario` | Política: AdministradorFinanciero | Sí | Portal |
| `CalendarioController.AgregarDesembolso` | POST | `/api/desembolsos/becas/{becaId:guid}/calendario/desembolsos` | Política: AdministradorFinanciero | Sí | Portal |
| `DatosDePagoController.Registrar` | POST | `/api/desembolsos/mi-beca/datos-de-pago` | Política: Becario | No | Portal |
| `DatosDePagoController.Obtener` | GET | `/api/desembolsos/mi-beca/datos-de-pago` | Política: Becario | No | Portal |
| `DatosDePagoController.SolicitarModificacion` | POST | `/api/desembolsos/mi-beca/datos-de-pago/modificacion/solicitud` | Política: Becario | No | Portal |
| `DatosDePagoController.ConfirmarModificacion` | POST | `/api/desembolsos/mi-beca/datos-de-pago/modificacion/confirmacion` | Política: Becario | No | Portal |
| `DatosDePagoController.Historial` | GET | `/api/desembolsos/mi-beca/datos-de-pago/historial` | Política: Becario | No | Portal |
| `DatosDePagoFinanzasController.SolicitarModificacion` | POST | `/api/desembolsos/becarios/{becarioId:guid}/datos-de-pago/modificacion/solicitud` | Política: AdministradorFinanciero | Sí | Portal |
| `DatosDePagoFinanzasController.ConfirmarModificacion` | POST | `/api/desembolsos/becarios/{becarioId:guid}/datos-de-pago/modificacion/confirmacion` | Política: AdministradorFinanciero | Sí | Portal |
| `DatosDePagoFinanzasController.Historial` | GET | `/api/desembolsos/becarios/{becarioId:guid}/datos-de-pago/historial` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.Programados` | GET | `/api/desembolsos/programados` | Política: AdministradorFinancieroOIntegracion | Según rol | Interno/M2M (mixto) |
| `DesembolsosController.SolicitarConfirmacion` | POST | `/api/desembolsos/{desembolsoId:guid}/confirmacion/solicitud` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.Confirmar` | POST | `/api/desembolsos/{desembolsoId:guid}/confirmacion` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.PorResolver` | GET | `/api/desembolsos/por-resolver` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.RegistrarFalla` | POST | `/api/desembolsos/{desembolsoId:guid}/falla` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.RegistrarDevolucion` | POST | `/api/desembolsos/{desembolsoId:guid}/devolucion` | Política: AdministradorFinanciero | Sí | Portal |
| `DesembolsosController.Reprogramar` | POST | `/api/desembolsos/{desembolsoId:guid}/reprogramacion` | Política: AdministradorFinanciero | Sí | Portal |
| `IntegracionEventosController.Recibir` | POST | `/internos/eventos` | Política: Integracion | No (M2M) | Interno/M2M |
| `MiBecaDesembolsosController.Obtener` | GET | `/api/desembolsos/mi-beca/desembolsos` | Política: Becario | No | Portal |
| `ReportesFinancierosController.Generar` | POST | `/api/desembolsos/reportes/financiero` | Política: ReportesFinancieros | Sí | Portal |
| `ReportesFinancierosController.Estado` | GET | `/api/desembolsos/reportes/financiero/{id:guid}` | Política: ReportesFinancieros | Sí | Portal |
| `ReportesFinancierosController.Archivo` | GET | `/api/desembolsos/reportes/financiero/{id:guid}/archivo` | Política: ReportesFinancieros | Sí | Portal |

### 3.5 Área 5 · Gestión de Becas — `Ascenso.GestionDeBecas.Api` (puerto 5005, 59 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `AutorizarSolicitudTardia` | `[Authorize(Policy = "AutorizarSolicitudTardia")]` | Coordinador | Sí | 2FA en política + `sub` |
| `Becario` | `[Authorize(Policy = "Becario")]` | Becario con `sub` válido | No | Datos propios; dueño por `sub` |
| `ConsultarLineaDeTiempoFundacion` | `[Authorize(Policy = "ConsultarLineaDeTiempoFundacion")]` | Coordinador, Direccion o AdministradorFinanciero | Sí | 2FA en política + `sub` |
| `DecidirConsecuencia` | `[Authorize(Policy = "DecidirConsecuencia")]` | Coordinador | Sí | 2FA en política + `sub` |
| `EvaluarPausas` | `[Authorize(Policy = "EvaluarPausas")]` | Coordinador | Sí | 2FA en política + `sub` |
| `Integracion` | `[Authorize(Policy = PoliticasDeAutorizacion.Integracion)]` | Integracion o ServicioInterno | No (M2M) | Rutas internas servicio a servicio (incluye `/api/seguimiento/becas/{becaId}`) |
| `RevocarBeca` | `[Authorize(Policy = "RevocarBeca")]` | Coordinador | Sí | 2FA en política + `sub` |
| `SuspenderBeca` | `[Authorize(Policy = "SuspenderBeca")]` | Coordinador | Sí | 2FA en política + `sub` |
| `Roles: Becario` | `[Authorize(Roles = "Becario")]` | Becario | No | Rol directo; dueño por `sub` en el handler |
| `Roles: Coordinador` | `[Authorize(Roles = "Coordinador")]` | Coordinador | Sí | 2FA verificado en el cuerpo de la acción (`TieneSegundoFactor(User)` → 403) |
| `Roles: Coordinador,Direccion` | `[Authorize(Roles = "Coordinador,Direccion")]` | Coordinador o Direccion | Sí | 2FA verificado en el cuerpo de la acción (`TieneSegundoFactor(User)` → 403) |
| `Roles: Postulante` | `[Authorize(Roles = "Postulante")]` | Postulante | No | Oferta propia; dueño por `sub` en el handler |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `BecasSeguimientoController.ObtenerEstadoParaPagos` | GET | `/api/seguimiento/becas/{becaId:guid}/estado-para-pagos` | Política: Integracion | No (M2M) | Interno/M2M |
| `BecasSeguimientoController.ObtenerDetalle` | GET | `/api/seguimiento/becas/{becaId:guid}` | Política: Integracion | No (M2M) | Interno/M2M |
| `CompromisoDelTitularController.Obtener` | GET | `/api/seguimiento/becas/{becaId:guid}/compromiso` | Roles: Becario | No | Portal |
| `CompromisoDelTitularController.Cargar` | POST | `/api/seguimiento/becas/{becaId:guid}/compromiso/versiones` | Roles: Becario | No | Portal |
| `CompromisoDelTitularController.Aprobar` | POST | `/api/seguimiento/compromisos/{id:guid}/aprobacion` | Roles: Coordinador | Sí | Portal |
| `CompromisoDelTitularController.Documento` | GET | `/api/seguimiento/becas/{becaId:guid}/compromiso/documento` | Roles: Becario | No | Portal |
| `CompromisoDelTitularController.Bandeja` | GET | `/api/seguimiento/compromisos/por-revisar` | Roles: Coordinador | Sí | Portal |
| `CompromisoDelTitularController.Archivo` | GET | `/api/seguimiento/compromisos/{id:guid}/versiones/{numero:int}/archivo` | Roles: Coordinador | Sí | Portal |
| `CompromisoDelTitularController.Rechazar` | POST | `/api/seguimiento/compromisos/{id:guid}/rechazo` | Roles: Coordinador | Sí | Portal |
| `CompromisoDelTitularController.HabilitaDesembolsos` | GET | `/api/seguimiento/becas/{becaId:guid}/compromiso/habilita-desembolsos` | Política: Integracion | No (M2M) | Interno/M2M |
| `ConsecuenciasController.Bandeja` | GET | `/api/seguimiento/becas/incumplimientos` | Política: DecidirConsecuencia | Sí | Portal |
| `ConsecuenciasController.SolicitarOtpDeConsecuencia` | POST | `/api/seguimiento/becas/consecuencias/{id:guid}/otp` | Política: DecidirConsecuencia | Sí | Portal |
| `ConsecuenciasController.ConfirmarConsecuencia` | POST | `/api/seguimiento/becas/consecuencias/{id:guid}/confirmar` | Política: DecidirConsecuencia | Sí | Portal |
| `ConsecuenciasController.AjustarConsecuencia` | POST | `/api/seguimiento/becas/consecuencias/{id:guid}/ajustar` | Política: DecidirConsecuencia | Sí | Portal |
| `ConsecuenciasController.DescartarConsecuencia` | POST | `/api/seguimiento/becas/consecuencias/{id:guid}/descartar` | Política: DecidirConsecuencia | Sí | Portal |
| `EmisionDeEnsayoController.Emitir` | PUT | `/internos/ensayo/otorgamiento/ofertas/{ofertaId:guid}` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.EmitirReemplazo` | PUT | `/internos/ensayo/otorgamiento/ofertas/{ofertaExpiradaId:guid}/reemplazos/{ofertaId:guid}` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.Aceptar` | POST | `/internos/ensayo/otorgamiento/ofertas/{ofertaId:guid}/aceptacion` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.Vencer` | POST | `/internos/ensayo/otorgamiento/ofertas/{ofertaId:guid}/vencimiento` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.ReservarRenovacion` | PUT | `/internos/ensayo/otorgamiento/renovaciones/{renovacionId:guid}/reserva` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.Revertir` | DELETE | `/internos/ensayo/otorgamiento/ofertas/{ofertaId:guid}` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeEnsayoController.RevertirOtorgamiento` | DELETE | `/internos/otorgamiento/ofertas/{ofertaId:guid}` | Política: Integracion | No (M2M) | Interno/M2M |
| `EmisionDeOtorgamientoController.Emitir` | POST | `/api/seguimiento/programas/{programaId:guid}/ofertas` | Roles: Coordinador,Direccion | Sí | Portal |
| `EvaluacionDePausasController.Bandeja` | GET | `/api/seguimiento/pausas` | Política: EvaluarPausas | Sí | Portal |
| `EvaluacionDePausasController.Justificante` | GET | `/api/seguimiento/pausas/{id:guid}/justificante` | Política: EvaluarPausas | Sí | Portal |
| `EvaluacionDePausasController.Aprobar` | POST | `/api/seguimiento/pausas/{id:guid}/aprobar` | Política: EvaluarPausas | Sí | Portal |
| `EvaluacionDePausasController.Rechazar` | POST | `/api/seguimiento/pausas/{id:guid}/rechazar` | Política: EvaluarPausas | Sí | Portal |
| `EventosInternosController.Recibir` | POST | `/internos/eventos` | Política: Integracion | No (M2M) | Interno/M2M |
| `LineaDeTiempoController.MisBecas` | GET | `/api/seguimiento/mi-beca` | Política: Becario | No | Portal |
| `LineaDeTiempoController.MiLineaDeTiempo` | GET | `/api/seguimiento/mi-beca/linea-de-tiempo` | Política: Becario | No | Portal |
| `LineaDeTiempoController.MiDocumento` | GET | `/api/seguimiento/mi-beca/linea-de-tiempo/{eventoId:guid}/documentos/{documentoId:guid}` | Política: Becario | No | Portal |
| `LineaDeTiempoController.LineaDeTiempo` | GET | `/api/seguimiento/becas/{becaId:guid}/linea-de-tiempo` | Política: ConsultarLineaDeTiempoFundacion | Sí | Portal |
| `LineaDeTiempoController.Documento` | GET | `/api/seguimiento/becas/{becaId:guid}/linea-de-tiempo/{eventoId:guid}/documentos/{documentoId:guid}` | Política: ConsultarLineaDeTiempoFundacion | Sí | Portal |
| `OfertasDelTitularController.Obtener` | GET | `/api/seguimiento/ofertas/{ofertaId:guid}` | Roles: Postulante | No | Portal |
| `OfertasDelTitularController.Carta` | GET | `/api/seguimiento/ofertas/{ofertaId:guid}/carta` | Roles: Postulante | No | Portal |
| `OfertasDelTitularController.Aceptar` | POST | `/api/seguimiento/ofertas/{ofertaId:guid}/aceptacion` | Roles: Postulante | No | Portal |
| `OfertasDelTitularController.Rechazar` | POST | `/api/seguimiento/ofertas/{ofertaId:guid}/rechazo` | Roles: Postulante | No | Portal |
| `PausasController.Obtener` | GET | `/api/seguimiento/mi-beca/pausas` | Política: Becario | No | Portal |
| `PausasController.Solicitar` | POST | `/api/seguimiento/mi-beca/pausas` | Política: Becario | No | Portal |
| `PausasController.Retirar` | DELETE | `/api/seguimiento/mi-beca/pausas/{solicitudId:guid}` | Política: Becario | No | Portal |
| `PeriodosEnUsoController.EnUso` | GET | `/internos/periodos/{codigo}/en-uso` | Política: Integracion | No (M2M) | Interno/M2M |
| `PermanenciaController.Consultar` | GET | `/api/seguimiento/mi-beca/permanencia/{periodo}` | Política: Becario | No | Portal |
| `RenovacionesController.Obtener` | GET | `/api/seguimiento/becas/{becaId:guid}/renovaciones` | Roles: Becario | No | Portal |
| `RenovacionesController.Solicitar` | POST | `/api/seguimiento/becas/{becaId:guid}/renovaciones` | Roles: Becario | No | Portal |
| `RenovacionesController.Bandeja` | GET | `/api/seguimiento/renovaciones` | Roles: Coordinador | Sí | Portal |
| `RenovacionesController.Rechazar` | POST | `/api/seguimiento/becas/{becaId:guid}/renovaciones/{renovacionId:guid}/rechazar` | Roles: Coordinador | Sí | Portal |
| `RenovacionesController.Aprobar` | POST | `/api/seguimiento/becas/{becaId:guid}/renovaciones/{renovacionId:guid}/aprobar` | Roles: Coordinador | Sí | Portal |
| `ContextosDeRenovacionController.Registrar` | PUT | `/internos/renovaciones/{becaId:guid}/contexto` | Política: Integracion | No (M2M) | Interno/M2M |
| `ReportesAcademicosCertificadosController.Registrar` | PUT | `/internos/becas/{becaId:guid}/periodos/{periodoId:guid}/reporte-certificado` | Política: Integracion | No (M2M) | Interno/M2M |
| `ReportesAcademicosController.Consultar` | GET | `/api/seguimiento/mi-beca/reportes/{periodo}` | Política: Becario | No | Portal |
| `ReportesAcademicosController.Entregar` | POST | `/api/seguimiento/mi-beca/reportes` | Política: Becario | No | Portal |
| `ReportesAcademicosController.Corregir` | PUT | `/api/seguimiento/mi-beca/reportes/{reporteId:guid}` | Política: Becario | No | Portal |
| `RevocacionDeBecasController.Emitir` | POST | `/api/seguimiento/becas/{becaId:guid}/revocar/otp` | Política: RevocarBeca | Sí | Portal |
| `RevocacionDeBecasController.Revocar` | POST | `/api/seguimiento/becas/{becaId:guid}/revocar` | Política: RevocarBeca | Sí | Portal |
| `SolicitudesTardiasController.Autorizar` | POST | `/api/seguimiento/becas/{becaId:guid}/solicitud-tardia` | Política: AutorizarSolicitudTardia | Sí | Portal |
| `SuspensionDeBecasController.Reactivar` | POST | `/api/seguimiento/becas/{becaId:guid}/reactivar` | Política: SuspenderBeca | Sí | Portal |
| `SuspensionDeBecasController.Posponer` | POST | `/api/seguimiento/becas/{becaId:guid}/suspension/posponer-revision` | Política: SuspenderBeca | Sí | Portal |
| `SuspensionDeBecasController.Suspender` | POST | `/api/seguimiento/becas/{becaId:guid}/suspender` | Política: SuspenderBeca | Sí | Portal |
| `TitularDeBecaInternoController.Obtener` | GET | `/internos/becas/{becaId:guid}/titular` | Política: Integracion | No (M2M) | Interno/M2M |

### 3.6 Área 6 · Comunicaciones — `Ascenso.Comunicaciones.Api` (puerto 5006, 16 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `Personal` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` | Direccion, Coordinador, AdministradorFinanciero, MiembroDelComite o PersonalInterno | Sí | 2FA; permisos y alcance decididos con `IAutorizacion` (D-A7-08) |
| `ServicioInterno` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` | Integracion o ServicioInterno | No (M2M) | Eventos internos |
| `Solicitante` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaSolicitante)]` | Postulante, Becario o BecarioA | No | Solicitante de consultas; dueño por `sub` en el handler |
| `UsuarioDelPortal` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]` | Postulante, Becario, BecarioA, Coordinador, MiembroDelComite, AdministradorFinanciero, Direccion o PersonalInterno | Según rol | `SesionConDosPasosMiddleware` exige 2FA al personal; dueño/permiso en el handler |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `ConsultasController.Abrir` | POST | `/api/comunicaciones/consultas` | Política: Solicitante | No | Portal |
| `ConsultasController.Mias` | GET | `/api/comunicaciones/consultas/mias` | Política: Solicitante | No | Portal |
| `ConsultasController.Bandeja` | GET | `/api/comunicaciones/consultas/bandeja` | Política: Personal | Sí | Portal |
| `ConsultasController.Obtener` | GET | `/api/comunicaciones/consultas/{id:guid}` | Política: UsuarioDelPortal | Según rol | Portal |
| `ConsultasController.Escribir` | POST | `/api/comunicaciones/consultas/{id:guid}/mensajes` | Política: Solicitante | No | Portal |
| `ConsultasController.Responder` | POST | `/api/comunicaciones/consultas/{id:guid}/respuestas` | Política: Personal | Sí | Portal |
| `ConsultasController.Derivar` | POST | `/api/comunicaciones/consultas/{id:guid}/derivacion` | Política: Personal | Sí | Portal |
| `ConsultasController.Cerrar` | POST | `/api/comunicaciones/consultas/{id:guid}/cierre` | Política: UsuarioDelPortal | Según rol | Portal |
| `ConsultasController.Adjunto` | GET | `/api/comunicaciones/consultas/{id:guid}/mensajes/{mensajeId:guid}/adjunto` | Política: UsuarioDelPortal | Según rol | Portal |
| `EventosInternosController.Recibir` | POST | `/internos/eventos` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `NotificacionesController.Mias` | GET | `/api/comunicaciones/notificaciones` | Política: UsuarioDelPortal | Según rol | Portal |
| `NotificacionesController.MarcarLeida` | POST | `/api/comunicaciones/notificaciones/{id:guid}/leida` | Política: UsuarioDelPortal | Según rol | Portal |
| `PoliticaDeComunicacionController.Obtener` | GET | `/api/comunicaciones/programas/{programaId:guid}/politica-de-comunicacion` | Política: Personal | Sí | Portal |
| `PoliticaDeComunicacionController.CambiarAntelaciones` | PUT | `/api/comunicaciones/programas/{programaId:guid}/politica-de-comunicacion/antelaciones` | Política: Personal | Sí | Portal |
| `PoliticaDeComunicacionController.CambiarAntelacionesDelComite` | PUT | `/api/comunicaciones/programas/{programaId:guid}/politica-de-comunicacion/antelaciones-del-comite` | Política: Personal | Sí | Portal |
| `PoliticaDeComunicacionController.CambiarDiasSinRespuesta` | PUT | `/api/comunicaciones/programas/{programaId:guid}/politica-de-comunicacion/dias-sin-respuesta` | Política: Personal | Sí | Portal |

### 3.7 Área 6 · Reportería — `Ascenso.Reporteria.Api` (puerto 5008, 30 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `Becario` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaBecario)]` | Becario o BecarioA | No | Consentimiento de presentación; dueño de la beca en handler |
| `Personal` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` | Personal autenticado (permiso/alcance dinámico D-A7-08) | Sí | La política exige `amr=otp`; el handler decide permiso/alcance con `IAutorizacion` |
| `ServicioInterno` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` | Integracion o ServicioInterno | No (M2M) | Rutas internas (`/internos/eventos`, línea de tiempo interna) |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `AuditoriaExternaController.VistaPrevia` | POST | `/api/reporteria/auditoria/exportaciones/vista-previa` | Política: Personal | Sí | Portal |
| `AuditoriaExternaController.Solicitar` | POST | `/api/reporteria/auditoria/exportaciones` | Política: Personal | Sí | Portal |
| `AuditoriaExternaController.MisExportaciones` | GET | `/api/reporteria/auditoria/exportaciones` | Política: Personal | Sí | Portal |
| `AuditoriaExternaController.Obtener` | GET | `/api/reporteria/auditoria/exportaciones/{id:guid}` | Política: Personal | Sí | Portal |
| `AuditoriaExternaController.Descargar` | GET | `/api/reporteria/auditoria/exportaciones/{id:guid}/paquete` | Política: Personal | Sí | Portal |
| `AuditoriaExternaController.Regenerar` | POST | `/api/reporteria/auditoria/exportaciones/{id:guid}/regeneracion` | Política: Personal | Sí | Portal |
| `BitacoraController.Buscar` | GET | `/api/reporteria/bitacora` | Política: Personal | Sí | Portal |
| `BitacoraController.Exportar` | GET | `/api/reporteria/bitacora/exportar` | Política: Personal | Sí | Portal |
| `BitacoraController.Obtener` | GET | `/api/reporteria/bitacora/{id:guid}` | Política: Personal | Sí | Portal |
| `ConsentimientoController.MisBecas` | GET | `/api/reporteria/mis-becas/privacidad` | Política: Becario | No | Portal |
| `ConsentimientoController.Ver` | GET | `/api/reporteria/becas/{becaId:guid}/consentimiento` | Política: Becario | No | Portal |
| `ConsentimientoController.Otorgar` | POST | `/api/reporteria/becas/{becaId:guid}/consentimiento/otorgamiento` | Política: Becario | No | Portal |
| `ConsentimientoController.Retirar` | POST | `/api/reporteria/becas/{becaId:guid}/consentimiento/retiro` | Política: Becario | No | Portal |
| `ConsolidadoInstitucionalController.Consultar` | GET | `/api/reporteria/consolidado-institucional` | Política: Personal | Sí | Portal |
| `ConsolidadoInstitucionalController.Exportar` | POST | `/api/reporteria/consolidado-institucional/exportaciones` | Política: Personal | Sí | Portal |
| `ConsolidadoInstitucionalController.Exportacion` | GET | `/api/reporteria/consolidado-institucional/exportaciones/{id:guid}` | Política: Personal | Sí | Portal |
| `ConsolidadoInstitucionalController.Archivo` | GET | `/api/reporteria/consolidado-institucional/exportaciones/{id:guid}/archivo` | Política: Personal | Sí | Portal |
| `EventosInternosController.Recibir` | POST | `/internos/eventos` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `LineaDeTiempoInternaController.Obtener` | GET | `/internos/becas/{becaId:guid}/linea-de-tiempo` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `PanelDeIndicadoresController.Consultar` | GET | `/api/reporteria/panel-de-indicadores` | Política: Personal | Sí | Portal |
| `PanelDeIndicadoresController.Detalle` | GET | `/api/reporteria/panel-de-indicadores/{indicador}` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Generar` | POST | `/api/reporteria/reportes-de-impacto` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Listar` | GET | `/api/reporteria/reportes-de-impacto` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Obtener` | GET | `/api/reporteria/reportes-de-impacto/{id:guid}` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Pdf` | GET | `/api/reporteria/reportes-de-impacto/{id:guid}/pdf` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Enviar` | POST | `/api/reporteria/reportes-de-impacto/{id:guid}/envio` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.PorEnlace` | GET | `/api/reporteria/reportes-de-impacto/enlaces/{token}` | AllowAnonymous | No | Público |
| `ReportesDeImpactoController.Programar` | POST | `/api/reporteria/reportes-de-impacto/programaciones` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Programaciones` | GET | `/api/reporteria/reportes-de-impacto/programaciones` | Política: Personal | Sí | Portal |
| `ReportesDeImpactoController.Cancelar` | DELETE | `/api/reporteria/reportes-de-impacto/programaciones/{id:guid}` | Política: Personal | Sí | Portal |

### 3.8 Área 7 · Administración (Identidad y Calendario) — `Ascenso.Administracion.Api` (puerto 5007, 40 endpoints)

**Políticas y roles usados en este servicio**

| Política / rol | Atributo en controlador | Roles / alcance | 2FA | Permiso / notas |
|---|---|---|---|---|
| `Personal` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` | Personal autenticado (permiso/tipo dinámico D-A7-08) | Sí | La política exige `amr=otp`; el handler decide permiso/tipo/alcance con el servicio de autorización |
| `ServicioInterno` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` | Integracion o ServicioInterno | No (M2M) | Rutas internas técnicas (`/internos/*`, `/api/identidad/otp/*`, `/api/conflictos-de-interes`) |
| `UsuarioDelPortal` | `[Authorize(Policy = ClaimsDeAscenso.PoliticaUsuarioDelPortal)]` | Postulante, Becario, BecarioA, Coordinador, MiembroDelComite, AdministradorFinanciero, Direccion o PersonalInterno | Según rol | `SesionConDosPasosMiddleware` exige 2FA al personal; dueño/permiso en el handler |

| Controlador.Acción | Método | Ruta | Política / Roles / Permiso | 2FA | Tipo |
|---|---|---|---|---|---|
| `AutorizacionController.Contexto` | GET | `/internos/autorizacion/contexto/{usuarioId:guid}` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `AutorizacionController.Decidir` | POST | `/internos/autorizacion/decidir` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `AutorizacionController.AccesoDenegado` | POST | `/internos/autorizacion/accesos-denegados` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `CalendarioController.PeriodoActual` | GET | `/api/calendario/periodo-actual` | AllowAnonymous | No | Público |
| `CalendarioController.Listar` | GET | `/api/calendario/periodos` | AllowAnonymous | No | Público |
| `CalendarioController.PorId` | GET | `/api/calendario/periodos/{id:guid}` | AllowAnonymous | No | Público |
| `CalendarioController.PorCodigo` | GET | `/api/calendario/periodos/por-codigo/{codigo}` | AllowAnonymous | No | Público |
| `CalendarioController.Crear` | POST | `/api/calendario/periodos` | Política: Personal | Sí | Portal |
| `CalendarioController.Editar` | PUT | `/api/calendario/periodos/{codigo}` | Política: Personal | Sí | Portal |
| `CalendarioController.Eliminar` | DELETE | `/api/calendario/periodos/{codigo}` | Política: Personal | Sí | Portal |
| `CalendarioController.ActivarAnticipadamente` | POST | `/api/calendario/periodos/{codigo}/activacion-anticipada` | Política: Personal | Sí | Portal |
| `CodigosDeVerificacionController.Emitir` | POST | `/api/identidad/otp/emitir` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `CodigosDeVerificacionController.Validar` | POST | `/api/identidad/otp/validar` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `ConflictosDeInteresController.Consultar` | GET | `/api/conflictos-de-interes` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `ConflictosDeInteresController.Declarar` | POST | `/api/conflictos-de-interes` | Política: Personal | Sí | Portal |
| `ConflictosDeInteresController.Mios` | GET | `/api/conflictos-de-interes/mios` | Política: Personal | Sí | Portal |
| `ConflictosDeInteresController.Reasignaciones` | GET | `/api/conflictos-de-interes/reasignaciones` | Política: Personal | Sí | Portal |
| `ConflictosDeInteresController.AsignarAlterno` | PUT | `/api/conflictos-de-interes/reasignaciones/{id:guid}/alterno` | Política: Personal | Sí | Portal |
| `CuentasController.Crear` | POST | `/api/identidad/cuentas` | AllowAnonymous | No | Público |
| `CuentasController.ReenviarVerificacion` | POST | `/api/identidad/cuentas/verificacion/reenvio` | AllowAnonymous | No | Público |
| `CuentasController.Recuperar` | POST | `/api/identidad/cuentas/recuperacion` | AllowAnonymous | No | Público |
| `EventosInternosController.Recibir` | POST | `/internos/eventos` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `MisPermisosController.Obtener` | GET | `/api/identidad/mis-permisos` | Política: UsuarioDelPortal | Según rol | Portal |
| `TiposDeUsuarioController.Permisos` | GET | `/api/identidad/permisos` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.Listar` | GET | `/api/identidad/tipos-de-usuario` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.Obtener` | GET | `/api/identidad/tipos-de-usuario/{codigo}` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.Crear` | POST | `/api/identidad/tipos-de-usuario` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.VistaPrevia` | POST | `/api/identidad/tipos-de-usuario/{codigo}/permisos/vista-previa` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.CambiarPermisos` | PUT | `/api/identidad/tipos-de-usuario/{codigo}/permisos` | Política: Personal | Sí | Portal |
| `TiposDeUsuarioController.Eliminar` | DELETE | `/api/identidad/tipos-de-usuario/{codigo}` | Política: Personal | Sí | Portal |
| `UsuariosController.Listar` | GET | `/api/identidad/usuarios` | Política: Personal | Sí | Portal |
| `UsuariosController.Obtener` | GET | `/api/identidad/usuarios/{id:guid}` | Política: Personal | Sí | Portal |
| `UsuariosController.Crear` | POST | `/api/identidad/usuarios` | Política: Personal | Sí | Portal |
| `UsuariosController.CambiarTipoYAlcance` | PUT | `/api/identidad/usuarios/{id:guid}/tipo-y-alcance` | Política: Personal | Sí | Portal |
| `UsuariosController.Desactivar` | POST | `/api/identidad/usuarios/{id:guid}/desactivar` | Política: Personal | Sí | Portal |
| `UsuariosController.Reactivar` | POST | `/api/identidad/usuarios/{id:guid}/reactivar` | Política: Personal | Sí | Portal |
| `UsuariosController.RestablecerSegundoFactor` | POST | `/api/identidad/usuarios/{id:guid}/restablecer-segundo-factor` | Política: Personal | Sí | Portal |
| `UsuariosController.Borrar` | DELETE | `/api/identidad/usuarios/{id:guid}` | Política: Personal | Sí | Portal |
| `UsuariosInternosController.Permisos` | GET | `/internos/usuarios/{id:guid}/permisos` | Política: ServicioInterno | No (M2M) | Interno/M2M |
| `UsuariosInternosController.Contacto` | GET | `/internos/usuarios/{id:guid}/contacto` | Política: ServicioInterno | No (M2M) | Interno/M2M |

## 4. Matriz del menú del portal (`src/Web/src/shared/auth/navegacionPorRol.ts` + guardias)

El catálogo tiene **34 entradas** visibles (`navegacionPorRol` filtra por rol y `requiereJefatura`). La columna **Guardia 2FA** refleja la guardia declarada en `page.tsx`; `GuardiaDeIdentidad` exige siempre 2FA mediante su envoltura `SegundoFactor`.

| Clave | Etiqueta | Ruta | Área | Roles | Jefatura | Guardia 2FA |
|---|---|---|---|---|---|---|
| `postulacion` | Mis postulaciones | `/postulacion` | `postulacion` | `Postulante` | No | No — `GuardiaDeRuta` solo valida roles |
| `mi-perfil` | Mi perfil | `/mi-perfil` | `postulacion` | `Postulante` | No | No — `GuardiaDeRuta` solo valida roles |
| `gestion-de-becas` | Gestión de becas | `/seguimiento/becas` | `seguimiento` | `Coordinador`, `Direccion`, `AdministradorFinanciero` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `renovaciones` | Renovaciones | `/seguimiento/renovaciones` | `seguimiento` | `Coordinador` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `solicitudes-de-pausa` | Solicitudes de pausa | `/seguimiento/pausas` | `seguimiento` | `Coordinador` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `incumplimientos-permanencia` | Incumplimientos | `/seguimiento/incumplimientos` | `seguimiento` | `Coordinador` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `seguimiento` | Mi seguimiento | `/seguimiento` | `seguimiento` | `Postulante`, `Becario` | No | No — `GuardiaDeRuta` solo valida roles |
| `evaluacion` | Evaluación | `/evaluacion` | `evaluacion` | `Coordinador`, `Direccion` | No | Sí — validación 2FA en `PanelEvaluacion` |
| `mis-evaluaciones` | Mis evaluaciones | `/evaluacion` | `evaluacion` | `MiembroDelComite` | No | Sí — validación 2FA en `PanelEvaluacion` |
| `ranking` | Ranking y casos límite | `/evaluacion/ranking` | `evaluacion` | `MiembroDelComite`, `Coordinador` | Sí | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `verificacion-documental` | Verificación documental | `/postulacion/verificacion` | `postulacion` | `Coordinador` | No | No — `GuardiaDeRuta` solo valida roles |
| `programas` | Programas | `/programas` | `programas` | `Coordinador`, `Direccion`, `AdministradorFinanciero` | No | No — `GuardiaDeRuta` solo valida roles |
| `aprobacion-de-programas` | Aprobación de programas | `/programas/aprobaciones` | `programas` | `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |
| `donantes-y-aportes` | Donantes y aportes | `/programas/donantes` | `programas` | `Direccion`, `AdministradorFinanciero` | No | No — `GuardiaDeRuta` solo valida roles |
| `universidades-aliadas` | Universidades aliadas | `/programas/universidades` | `programas` | `Direccion`, `Coordinador` | No | No — `GuardiaDeRuta` solo valida roles |
| `compromisos-por-revisar` | Compromisos por revisar | `/programas/compromisos` | `programas` | `Coordinador` | No | No — `GuardiaDeRuta` solo valida roles |
| `historial-de-becas` | Historial de becas | `/programas/historial` | `programas` | `Coordinador`, `Direccion`, `AdministradorFinanciero` | No | No — `GuardiaDeRuta` solo valida roles |
| `reportes-financieros` | Reportes financieros | `/desembolsos/reportes` | `desembolsos` | `AdministradorFinanciero`, `Direccion`, `Coordinador` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `alertas-suspension` | Revisiones de suspensión | `/desembolsos/alertas-suspension` | `desembolsos` | `Coordinador` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `mis-desembolsos` | Mis desembolsos | `/desembolsos/mi-beca` | `desembolsos` | `Becario` | No | No — `GuardiaDeRuta` solo valida roles |
| `desembolsos` | Desembolsos | `/desembolsos` | `desembolsos` | `AdministradorFinanciero`, `Direccion` | No | Sí — `GuardiaDeRuta requiereSegundoFactor` |
| `conflictos-de-interes` | Conflictos de interés | `/identidad/conflictos` | `identidad` | `Coordinador` | No | Sí — `GuardiaDeIdentidad` (2FA obligatorio) |
| `comunicaciones` | Comunicaciones | `/comunicaciones` | `comunicaciones` | `Direccion` | No | No — redirige a bandeja/notificaciones |
| `notificaciones` | Notificaciones | `/comunicaciones/notificaciones` | `comunicaciones` | `Postulante`, `Becario`, `Coordinador`, `Direccion`, `AdministradorFinanciero` | No | No — solo sesión del layout |
| `mis-consultas` | Mis consultas | `/comunicaciones/consultas` | `comunicaciones` | `Postulante`, `Becario` | No | No — `GuardiaDeRuta` solo valida roles |
| `bandeja-de-consultas` | Bandeja de consultas | `/comunicaciones/bandeja` | `comunicaciones` | `Coordinador`, `AdministradorFinanciero` | No | No — `GuardiaDeRuta` solo valida roles |
| `recordatorios-y-avisos` | Recordatorios y avisos | `/comunicaciones/recordatorios` | `comunicaciones` | `Coordinador`, `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |
| `identidad` | Identidad | `/identidad` | `identidad` | `Direccion` | No | Parcial — subpáginas con `GuardiaDeIdentidad` (2FA) |
| `mi-privacidad` | Mi privacidad | `/reporteria/privacidad` | `reporteria` | `Becario` | No | No — `GuardiaDeRuta` solo valida roles |
| `reportes-de-impacto` | Reportes de impacto | `/reporteria/impacto` | `reporteria` | `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |
| `panel-de-indicadores` | Panel de indicadores | `/reporteria/indicadores` | `reporteria` | `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |
| `consolidado-institucional` | Consolidado institucional | `/reporteria/consolidado` | `reporteria` | `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |
| `bitacora` | Bitácora | `/reporteria/bitacora` | `reporteria` | `Direccion`, `Coordinador` | No | No — `GuardiaDeRuta` solo valida roles |
| `exportacion-para-auditoria` | Exportación para auditoría | `/reporteria/auditoria` | `reporteria` | `AdministradorFinanciero`, `Direccion` | No | No — `GuardiaDeRuta` solo valida roles |

**Notas de coherencia del menú:**
- Ninguna entrada contiene el rol `Auditor`; `comunicaciones` queda restringida a `Direccion`.
- `/evaluacion` concentra dos entradas (`evaluacion` para `Coordinador`/`Direccion` y `mis-evaluaciones` para `MiembroDelComite`); la página no usa `GuardiaDeRuta`, pero `PanelEvaluacion` exige 2FA tanto al Coordinador como al MiembroDelComite y muestra `AccesoDenegado` si falta `conSegundoFactor`.
- `/identidad` muestra secciones filtradas por rol en `PanelIdentidad`; cada subpágina usa `GuardiaDeIdentidad` que exige 2FA. La entrada `conflictos-de-interes` declara solo `Coordinador` en el menú, mientras la página acepta `Coordinador`, `MiembroDelComite` y `Direccion`; `bandeja-de-consultas` declara `Coordinador` y `AdministradorFinanciero` tanto en el menú como en `GuardiaDeRuta`.
- Algunas páginas de Comunicaciones, Reportería, Programas e Identidad no declaran `requiereSegundoFactor` en `GuardiaDeRuta`, pero sus endpoints backend exigen 2FA al personal (`Personal`, `UsuarioDelPortal` + `SesionConDosPasosMiddleware`); en Programas varios componentes muestran `AvisoDeSegundoFactor`. La autorización definitiva siempre se valida en la API con el JWT.

## 5. Escenarios base `401` / `403` por área

Resumen base para defensa y para el futuro Excel maestro de certificación; las rutas son las reales del inventario de la sección 3.

| Área / microservicio | Escenario `401` (sin token o token inválido/vencido) | Escenario `403` (autenticado sin rol/alcance/permiso) | Escenario 2FA / nota |
|---|---|---|---|
| Área 1 · Postulaciones | `GET /mis-postulaciones` sin JWT → `401 Unauthorized`. | `GET /mis-postulaciones` con JWT válido de `Becario` o `Coordinador` → `403 Forbidden` (política `Postulante`). | `GET /verificacion/ciclos` con `Coordinador` sin `amr=otp` → `403` (política `CoordinadorDelPrograma`). |
| Área 2 · Evaluación | `GET /api/evaluacion/programas/{programaId}/ciclos/{cicloId}/rubrica` sin JWT → `401 Unauthorized`. | Mismo endpoint con `AdministradorFinanciero` y 2FA → `403 Forbidden` (CA-77.8; solo `Coordinador`/`PersonalInterno`). | Mismo endpoint con `Coordinador` sin `amr=otp` → `403`; `GET /api/evaluacion/ciclos/{ciclo}/ranking/emitido` con rol humano → `403` (solo `ServicioInterno` + `azp`). |
| Área 3 · Programas | `POST /api/programas` sin JWT → `401 Unauthorized`. | `POST /api/programas` con `Postulante` o `Coordinador` → `403 Forbidden` (política `RequiereDireccion2FA`); `POST /api/programas/donantes` con `Coordinador` → `403` (política `RequiereFinanzasODireccion2FA`). | Con `Direccion` sin `amr=otp` en `POST /api/programas` → `403`; `POST /api/programas/beneficios-para-postular` con rol humano → `403` (solo `Integracion`). |
| Área 4 · Desembolsos | `GET /api/desembolsos/becas-por-programar` sin JWT → `401 Unauthorized`. | Mismo endpoint con `Becario` o `Coordinador` → `403 Forbidden` (política `AdministradorFinanciero`); `GET /api/desembolsos/mi-beca/desembolsos` con `Postulante` → `403` (política `Becario`). | Con `AdministradorFinanciero` sin `amr=otp` → `403`; `POST /internos/eventos` sin token → `401` y con rol humano → `403` (política `Integracion`). |
| Área 5 · Gestión de Becas | `GET /api/seguimiento/renovaciones` sin JWT → `401 Unauthorized`. | Mismo endpoint con `Postulante` o `Becario` → `403 Forbidden` (`[Authorize(Roles = "Coordinador")]`); `GET /api/seguimiento/mi-beca/reportes/{periodo}` con `Coordinador` → `403` (política `Becario`). | Con `Coordinador` sin `amr=otp` en `GET /api/seguimiento/renovaciones` → `403` (verificación manual en la acción); `POST /internos/eventos` con rol humano → `403` (política `Integracion`). |
| Área 6 · Comunicaciones | `GET /api/comunicaciones/consultas/mias` sin JWT → `401 Unauthorized`. | `GET /api/comunicaciones/consultas/mias` con `Coordinador` → `403 Forbidden` (política `Solicitante`); `POST /api/comunicaciones/consultas` con `Coordinador` → `403`; `GET /api/comunicaciones/consultas/bandeja` con `Postulante` → `403` (política `Personal`). | Personal sin `amr=otp` en endpoint protegido → `401` con `WWW-Authenticate: Bearer error="insufficient_user_authentication"` y título `Sesion.SegundoFactorRequerido` (`SesionConDosPasosMiddleware`); `POST /internos/eventos` sin token → `401` y con rol humano → `403`. |
| Área 6 · Reportería | `GET /api/reporteria/panel-de-indicadores` sin JWT → `401 Unauthorized`. | Mismo endpoint con `Postulante` o con token M2M `Integracion` → `403 Forbidden` (política `Personal`; handlers deciden permiso D-A7-08). | Personal sin `amr=otp` → `401` (`Sesion.SegundoFactorRequerido`); `GET /api/reporteria/reportes-de-impacto/enlaces/{token}` es público por diseño (200 con enlace válido; 404/410 si inexistente/vencido, no 401). |
| Área 7 · Administración | `GET /api/identidad/usuarios` sin JWT → `401 Unauthorized`; `GET /internos/usuarios/{id}/permisos` sin JWT → `401`. | `GET /api/identidad/usuarios` con `Postulante` o `Integracion` → `403 Forbidden` (política `Personal`); `GET /internos/usuarios/{id}/permisos` con rol humano → `403` (política `ServicioInterno`). | Personal sin `amr=otp` → `401` (`Sesion.SegundoFactorRequerido`); `GET /api/calendario/periodo-actual` y el alta/recuperación de cuentas son públicos por diseño (`[AllowAnonymous]`). |

### 5.1 Escenario transversal de rutas internas/M2M

- Sin JWT en cualquier ruta interna (`/internos/*`, `/integracion/*`, `/api/identidad/otp/*`, `/api/conflictos-de-interes`, `/api/seguimiento/becas/{becaId}` de integración, etc.) → `401 Unauthorized`.
- JWT válido de persona (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`) en una ruta de política `ServicioInterno`/`Integracion` pura → `403 Forbidden`.
- JWT `client_credentials` con audiencia del servicio y rol `Integracion` o `ServicioInterno` → permitido sin 2FA; en políticas mixtas se admite además al rol humano con 2FA según la tabla de la sección 3.

---

**Verificación de cierre:** `0` endpoints internos anónimos, `0` endpoints solo `[Authorize]`, `0` referencias activas al rol `"Auditor"` en el código de producción de `src/Web` (las pruebas contienen únicamente aserciones negativas que verifican su ausencia).
