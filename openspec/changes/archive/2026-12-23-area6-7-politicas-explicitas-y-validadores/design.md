## Diseño técnico (`area6-7-politicas-explicitas-y-validadores`)

DDD + Hexagonal + CQRS + AOP. La autorización por rol se declara en el adaptador de entrada (controlador) con políticas de ASP.NET Core; la regla de propietario y la de alcance siguen en Application, donde ya están probadas.

### 1. Políticas nuevas

| Servicio | Política (`ClaimsDeAscenso`) | Roles del realm |
|---|---|---|
| Comunicaciones | `PoliticaSolicitante` | `Postulante`, `Becario`, `BecarioA` |
| Comunicaciones, Administración | `PoliticaUsuarioDelPortal` | `Postulante`, `Becario`, `BecarioA`, `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno` |
| Reportería | `PoliticaBecario` | `Becario`, `BecarioA` |

- `PersonalInterno` es el rol que Administración asigna a los tipos de usuario que no son base (`TipoDeUsuario.RolDelRealmPara`), por eso entra en la lista.
- `BecarioA` es el alias del becario que Administración conserva por compatibilidad (`RolesExternos`); ya lo reconocen los casos de uso de consultas.
- `Universidad` no entra: la universidad aliada es una API externa, no una persona del portal.
- El segundo factor del personal lo sigue exigiendo `SesionConDosPasosMiddleware`; las políticas nuevas no lo duplican.
- Un postulante recibe el rol `Becario` al otorgársele la beca (`CasosDeCuentas`), así que `PoliticaBecario` no deja fuera a nadie que hoy pueda decidir su consentimiento.

### 2. Asignación por endpoint

| Endpoint | Antes | Después |
|---|---|---|
| `POST /api/comunicaciones/consultas` (`Abrir`) | `[Authorize]` | `PoliticaSolicitante` |
| `GET /api/comunicaciones/consultas/mias` | `[Authorize]` | `PoliticaSolicitante` |
| `POST /api/comunicaciones/consultas/{id}/mensajes` (`Escribir`) | `[Authorize]` | `PoliticaSolicitante` |
| `GET /api/comunicaciones/consultas/{id}` (`Obtener`) | `[Authorize]` | `PoliticaUsuarioDelPortal` |
| `POST /api/comunicaciones/consultas/{id}/cierre` | `[Authorize]` | `PoliticaUsuarioDelPortal` |
| `GET /api/comunicaciones/consultas/{id}/mensajes/{mensajeId}/adjunto` | `[Authorize]` | `PoliticaUsuarioDelPortal` |
| `GET /api/comunicaciones/notificaciones` | `[Authorize]` | `PoliticaUsuarioDelPortal` |
| `POST /api/comunicaciones/notificaciones/{id}/leida` | `[Authorize]` | `PoliticaUsuarioDelPortal` |
| `GET /api/reporteria/mis-becas/privacidad` | `[Authorize]` | `PoliticaBecario` |
| `GET /api/reporteria/becas/{becaId}/consentimiento` | `[Authorize]` | `PoliticaBecario` |
| `POST /api/reporteria/becas/{becaId}/consentimiento/otorgamiento` | `[Authorize]` | `PoliticaBecario` |
| `POST /api/reporteria/becas/{becaId}/consentimiento/retiro` | `[Authorize]` | `PoliticaBecario` |
| `GET /api/identidad/mis-permisos` | `[Authorize]` | `PoliticaUsuarioDelPortal` |

El `[Authorize]` de clase se conserva (exige token); la política se declara en cada acción.

### 3. Validadores

- Un validador por comando o consulta con entrada del usuario, en la carpeta del caso de uso (`Validadores*.cs`), o en el mismo archivo cuando ya hay uno (`ComandosDeRecordatorios.cs`).
- Solo reglas de forma: ids no vacíos, longitudes, formato (`csv`/`pdf`), rango `Desde <= Hasta`, paginación (`Pagina >= 1`, `1 <= Tamano <= 100`), enumerados válidos. Las reglas de negocio (propietario, alcance, programa financiado, estado del agregado, tipo y tamaño de adjunto) se quedan en el agregado o el handler.
- - El rango invertido o demasiado largo de la auditoría externa lo sigue decidiendo `FiltrosDeAuditoria` (dominio) con su propio código.
- Cada regla usa `.WithErrorCode(<Error>.Codigo).WithMessage(<Error>.Descripcion)` del error que ya existía, para que el portal y las pruebas vean la misma respuesta.
- `ValidacionBehavior`: si la primera falla trae un código que empieza por `Validacion.`, se usa ese código; si no, `Validacion.Datos` como hasta hoy.
- Efecto colateral aceptado: una entrada mal formada ahora responde `400` antes de evaluar el permiso (como en Evaluación y Programas). No expone datos.

### 4. Pruebas (TDD)

- Integración (`Seguridad/PoliticasExplicitasApiTests.cs` en cada servicio): por endpoint, `401` sin token, `403` con token de servicio (`ClienteDeServicio`) y `403` con un rol humano fuera de la política; el caso feliz ya está cubierto por las pruebas funcionales existentes.
- Propietario: prueba de que otro postulante recibe `404` al leer una consulta ajena y otro becario `403` al decidir un consentimiento ajeno (se reutilizan si ya existen).
- Unitarias de cada validador (`Application.Tests/Validacion/*`), con nombres `Metodo_Escenario_ResultadoEsperado`.
