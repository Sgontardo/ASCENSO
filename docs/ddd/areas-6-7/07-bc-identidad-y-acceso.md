# 07 · BC-7.1 Identidad y Acceso (modelo táctico)

**RF:** RF-37, RF-39 + restricción técnica del cliente (verificación en dos pasos) · **HU:** HU-73, HU-74, HU-75, HU-76, HU-77, HU-79
**Propósito:** saber quién es cada persona y entregarle solo lo que su permiso, su alcance y sus conflictos de interés le permiten, aunque intente entrar por otra vía.

**Decisión clave:** la autenticación (contraseñas, verificación de correo, segundo factor, sesiones) es **genérica** y la hace el proveedor de identidad (Keycloak) detrás de una **capa anticorrupción**. La **autorización** (permisos, alcance por programa, propiedad del dato, conflictos, datos socioeconómicos) es **del negocio** y vive en nuestro modelo.

| Tipo | Elemento | HU |
|---|---|---|
| Agregado | `Usuario` | HU-73, HU-74, HU-75 |
| Agregado | `TipoDeUsuario` | HU-76 |
| Agregado | `CatalogoDeIncompatibilidades` | HU-76 (RD-24) |
| Agregado | `ConflictoDeInteres` | HU-79 (y HU-17 del Área 2) |
| Agregado | `ResponsableAlterno` | HU-79 |
| Servicio de dominio | `ServicioDeAutorizacion` | HU-77 |
| Servicio de dominio | `GuardianDeDireccion`, `DetectorDeAccesosDenegados` | HU-75 FA-5, HU-77 FA-4 |

---

## 1. Agregado `Usuario`

**Raíz:** `Usuario` · **Identidad:** `UsuarioId` (igual al id del proveedor de identidad) · **Única por** `Correo`.

| Atributo | Tipo | Notas |
|---|---|---|
| `Correo` | `Correo` (VO, normalizado en minúsculas) | Único en toda la plataforma |
| `Nombre` | texto | |
| `PersonaId` | `PersonaId?` | Postulante/Becario: enlace con el perfil (Área 1) |
| `Clase` | `ClaseDeUsuario` | `Externo` (Postulante/Becario), `Interno`, `EvaluadorExterno` |
| `RolesFijos` | conjunto `{Postulante, Becario}` | Solo clase Externo; no editables (HU-76 FA-5) |
| `TipoDeUsuarioId` | `TipoDeUsuarioId?` | Solo Interno y EvaluadorExterno |
| `Alcance` | `Alcance` (VO) | `Todos` \| `Programas[ids]` \| `ComitesDe[ids]` (evaluador externo) |
| `Institucion` | texto? | Evaluador externo |
| `Estado` | `EstadoDeUsuario` | `PendienteDeVerificacion`, `Activo`, `Bloqueado`, `Desactivado` |
| `BloqueadoHasta` | `DateTimeOffset?` | |
| `IntentosFallidos` | int | Se reinicia al entrar bien |
| `SegundoFactorConfigurado` | bool | |
| `AceptoTratamientoDeDatosEn` | `DateTimeOffset?` | Postulante (HU-73 paso 2) |

**Value objects:**

- `Correo` — formato válido; normalizado.
- `PoliticaDeContrasena` — mínimo 10 caracteres, con letras y números (la valida el proveedor; el dominio conoce la regla para mensajes).
- `Alcance` — `Incluye(programaId)`; un `EvaluadorExterno` solo admite `ComitesDe`; un `Interno` admite `Todos` o `Programas`.
- `PoliticaDeBloqueo` — `MaxIntentos = 5`, `Duracion = 15 min` (configurables).

**Comportamiento:**

| Método | Efecto | Evento |
|---|---|---|
| `RegistrarPostulante(correo, nombre, aceptaDatos)` (fábrica) | Clase Externo, rol Postulante, `PendienteDeVerificacion` | `CuentaCreada` |
| `VerificarCorreo()` | → `Activo` | `CorreoVerificado` |
| `RegistrarIntentoFallido(ahora, politica)` | Suma; al llegar a 5 → `Bloqueado` 15 min | `CuentaBloqueada` |
| `RegistrarIngresoExitoso()` | Reinicia intentos | — |
| `AgregarRolBecario()` | Agrega `Becario` a `RolesFijos` (misma cuenta, HU-73 FA-6) | `RolBecarioAsignado` |
| `CrearInterno(correo, nombre, tipo, alcance)` (fábrica) | Clase Interno, `Activo`, invitación pendiente | `UsuarioInternoCreado` |
| `CrearEvaluadorExterno(correo, nombre, institucion, comites)` (fábrica) | Clase EvaluadorExterno | `UsuarioInternoCreado` |
| `CambiarTipoYAlcance(tipo, alcance)` | Aplica desde la siguiente operación | `PermisosDeUsuarioCambiados` (anterior y nuevo) |
| `Desactivar(motivo)` | → `Desactivado`; cierra sesiones (vía puerto) | `UsuarioDesactivado` |
| `Reactivar()` | → `Activo`; conserva historial | `UsuarioReactivado` |
| `RegistrarSegundoFactorConfigurado()` | | `SegundoFactorConfigurado` |
| `RestablecerSegundoFactor()` | `SegundoFactorConfigurado = false` | `SegundoFactorRestablecido` |

```mermaid
stateDiagram-v2
    [*] --> PendienteDeVerificacion: RegistrarPostulante
    [*] --> Activo: CrearInterno / CrearEvaluadorExterno
    PendienteDeVerificacion --> Activo: VerificarCorreo
    Activo --> Bloqueado: 5 intentos fallidos
    Bloqueado --> Activo: pasan 15 minutos
    Activo --> Desactivado: Desactivar
    Bloqueado --> Desactivado: Desactivar
    Desactivado --> Activo: Reactivar
```

**Invariantes:**

- **I-U1** El correo es único. Si ya pertenece a un Postulante o Becario, no se crea un usuario interno con él (la misma persona no es postulante y personal a la vez). (HU-75 FA-1, CA-75.2)
- **I-U2** Solo cuentas `Activo` (y no bloqueadas) inician sesión; una cuenta sin verificar recibe el pedido de verificar. (CA-73.2)
- **I-U3** Un usuario nunca se borra: solo se desactiva. (CA-75.6)
- **I-U4** Siempre existe al menos un usuario `Activo` del tipo Dirección: no se puede desactivar ni cambiar de tipo al último. (HU-75 FA-5, CA-75.7) — lo verifica `GuardianDeDireccion`.
- **I-U5** Un evaluador externo solo tiene alcance sobre comités; nunca ve datos financieros ni de otros programas. (HU-75 FA-2, CA-75.3)
- **I-U6** Un Postulante o Becario tiene una sola cuenta con ambos roles. (CA-73.5)
- **I-U7** El tipo de usuario asignado no puede tener permisos incompatibles (lo garantiza `TipoDeUsuario`).

## 2. Agregado `TipoDeUsuario`

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `TipoDeUsuarioId` | |
| `Nombre` | texto único | |
| `EsBase` | bool | Coordinador de programa, Miembro del comité evaluador, Administrador financiero, Dirección |
| `RequiereSegundoFactor` | bool | **true** para todo tipo interno (RN-12); no editable |
| `Permisos` | conjunto de `Permiso` | Tomados de la lista fija |

**Comportamiento:** `Crear(nombre, permisos, catalogo)`, `CambiarPermisos(permisos, catalogo)` → `PermisosDeTipoCambiados` (lista anterior y nueva), `PuedeEliminarse(usuariosActivos)`.

**Invariantes:**

- **I-T1** Ningún tipo combina permisos incompatibles del `CatalogoDeIncompatibilidades`. (RD-24, CA-76.2)
- **I-T2** El tipo Dirección siempre tiene `GestionarUsuarios` y `GestionarTiposDeUsuario`. (HU-76 FA-4, CA-76.4)
- **I-T3** Un tipo con usuarios activos no se elimina. (CA-76.3)
- **I-T4** Un cambio de permisos aplica a todos los usuarios del tipo desde su siguiente operación. (CA-76.1)
- **I-T5** Postulante y Becario no son tipos editables. (HU-76 FA-5)

### Lista fija de permisos (`Permiso`)

Los permisos de las Áreas 6 y 7 son definitivos. Los de las Áreas 1–5 son una **propuesta** que cada dueño de área debe confirmar (ver `13-decisiones-y-pendientes.md`).

| Grupo | Permiso | Base que lo tiene |
|---|---|---|
| Área 1 | `VerificarPostulaciones`, `AnularResultadoNoElegible`, `PublicarConvocatorias` | Coordinador |
| Área 2 | `ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite` | Coordinador |
| Área 2 | `EvaluarPostulaciones` | Miembro del comité |
| Área 3 | `RegistrarProgramas`, `AprobarProgramas`, `RegistrarDonantesYAportes`, `RegistrarConvenios` | Dirección |
| Área 3 | `ConfigurarProgramas`, `EmitirOfertas`, `RevisarCompromisos` | Coordinador |
| Área 4 | `ProgramarDesembolsos`, `ConfirmarDesembolsos`, `RegistrarIncidenciasDeDesembolso`, `ModificarDatosDePago` | Administrador financiero |
| Área 4 | `SuspenderBecas`, `RevocarBecas` | Coordinador |
| Área 5 | `EvaluarPermanencia`, `EvaluarRenovaciones`, `EvaluarPausas` | Coordinador |
| Área 6 | `ResponderConsultas` | Coordinador, Administrador financiero (solo derivadas) |
| Área 6 | `ConfigurarComunicacionesDelPrograma` | Coordinador, Dirección |
| Área 6 | `GenerarReporteDeImpacto`, `VerConsolidadoInstitucional` | Dirección |
| Área 6 | `ConsultarBitacora` | Dirección, Coordinador (con su alcance) |
| Área 6 | `ExportarParaAuditoria` | Administrador financiero, Dirección |
| Área 6 | `ExportarReportes` | Administrador financiero, Dirección |
| Área 7 | `GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario` | Dirección |
| Área 7 | `VerPanelDeIndicadores` | Dirección |
| Área 7 | `VerDatosSocioeconomicos` | Coordinador, Miembro del comité (solo asignadas) |
| Área 7 | `DeclararConflictoDeInteres` | Coordinador, Dirección |

## 3. Agregado `CatalogoDeIncompatibilidades` (RD-24)

Configuración con pares de permisos que no pueden convivir en un tipo. Valores iniciales:

| Permiso A | Permiso B | Fuente |
|---|---|---|
| `ConfigurarRubrica` | `ProgramarDesembolsos` | RF-37 ("finanzas no modifica rúbricas"), RD-24 |
| `ConfigurarRubrica` | `ConfirmarDesembolsos` | RF-37, RD-24 |
| `EvaluarPostulaciones` | `EmitirRanking` | HU-76 FA-1 (quien puntúa no consolida) |

Invariante: un par no puede repetirse ni ser de un permiso consigo mismo. Cambiarlo es una acción de Dirección registrada en la bitácora.
⚠️ La HU-76 FA-1 también menciona "registrar desembolsos + confirmar desembolsos", pero el Administrador financiero base hace ambas cosas (HU-42 y HU-43). Ver decisión D67-6 en `13-decisiones-y-pendientes.md`.

## 4. Agregado `ConflictoDeInteres`

Registro **único** de conflictos para toda la plataforma (Partnership con Evaluación).

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `ConflictoId` | |
| `Declarante` | `UsuarioId` + rol en ese momento | Coordinador, Dirección o Miembro del comité (HU-17) |
| `Postulante` | `PersonaId` | La **persona**, no la postulación (HU-79 nota) |
| `Causa` | `CausaDeConflicto` | Parentesco, RelacionAcademica, RelacionLaboral, RelacionPersonal, Otra |
| `Explicacion` | texto no vacío (hasta 500) | |
| `DeclaradoEn` | `DateTimeOffset` | |
| `Origen` | `ReferenciaDeExpediente?` | Postulación o beca desde la que se declaró |

**Comportamiento:** solo la fábrica `Declarar(...)`. No hay `Retirar` ni `Editar`.

**Invariantes:**

- **I-CI1** Irreversible: no se retira ni se edita. (CA-79.3, CA-17.6)
- **I-CI2** Uno por `(declarante, postulante)`; un segundo intento informa que ya existe. (HU-79 FA-4)
- **I-CI3** Vigente en el ciclo actual y en todos los siguientes. (CA-79.5)
- **I-CI4** Causa y explicación obligatorias; se pide confirmación explícita antes de crear.

## 5. Agregado `ResponsableAlterno`

Quién decide sobre un postulante cuando el responsable declaró conflicto.

| Atributo | Notas |
|---|---|
| `Postulante` (`PersonaId`), `ProgramaId` | |
| `ResponsableOriginal` | Usuario con conflicto |
| `Alterno` | Otro Coordinador, o un usuario de Dirección |
| `ConflictoId` | Causa de la reasignación |
| `Estado` | `PendienteDeAsignacion`, `Asignado` |

Invariantes: el alterno no puede tener conflicto con ese postulante; si quien declaró es Dirección, el alterno es otro usuario de Dirección (HU-79 FA-2); si no hay ninguno disponible, queda `PendienteDeAsignacion` y la decisión espera. Evento: `ResponsableReasignado`.

## 6. Servicio de dominio `ServicioDeAutorizacion` (HU-77)

Punto único de decisión de acceso. Lo llama **cada** caso de uso de **cada** contexto, en el servidor (RD-23).

```text
Autorizar(contexto, permiso, recurso) → Decision
  1. Sesión válida y vigente                          → si no: Denegado(SesionInvalida)
  2. Si la clase exige 2FA: sesión verificada         → si no: Denegado(SegundoFactorRequerido)
  3. Usuario Activo                                    → si no: Denegado(SinPermiso)
  4. Externo: el recurso es propio                     → si no: Denegado(SinPermiso)
     Interno: TipoDeUsuario tiene el permiso           → si no: Denegado(SinPermiso)
  5. Interno: recurso.ProgramaId ∈ Alcance,
     o es ResponsableAlterno de ese postulante         → si no: Denegado(SinPermiso)
  6. Sin ConflictoDeInteres(usuario, recurso.Persona)   → si no: Denegado(SinPermiso)
  7. Permitido + CamposVisibles(permiso, recurso)
```

- **Respuesta uniforme:** todo `Denegado` se presenta igual ("No tiene permiso para esta operación"), exista o no el recurso (CA-77.4). El motivo interno solo va a la bitácora.
- **Campos visibles (`PoliticaDeCamposSensibles`, RD-25):** datos socioeconómicos y documentos del expediente solo si el usuario tiene `VerDatosSocioeconomicos`, alcance en el programa y, si es evaluador, la postulación asignada. Un evaluador solo recibe **su** evaluación (CA-77.7, RN-25).
- **Registro:** cada `Denegado` sobre datos sensibles u operaciones restringidas → `AccesoDenegado` en la bitácora.
- **Permisos frescos:** tipo, permisos y alcance se leen del modelo en cada operación (con caché de pocos segundos invalidada por evento), nunca solo del token; así un cambio aplica sin cerrar sesión (CA-75.4).

**`DetectorDeAccesosDenegados`:** 10 `AccesoDenegado` de un mismo usuario en 10 minutos → `AccesosDenegadosRepetidos` → aviso a Dirección (CA-77.5).

## 7. Comandos

| Comando | Actor | Agregado | Eventos |
|---|---|---|---|
| `CrearCuentaDePostulante` | Postulante | Usuario | `CuentaCreada` |
| `VerificarCorreo` | Postulante (enlace, vence en 24 h) | Usuario | `CorreoVerificado` |
| `IniciarSesion` / `RegistrarIntentoFallido` | Cualquiera (vía proveedor) | Usuario | `CuentaBloqueada` |
| `RestablecerContrasena` | Titular (enlace al correo) | Usuario (proveedor) | `ContrasenaRestablecida` |
| `CompletarSegundoFactor` / `ConfigurarSegundoFactor` | Interno | Usuario (proveedor) | `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida` |
| `AsignarRolBecario` | Sistema (al `OfertaDeBecaAceptada`) | Usuario | `RolBecarioAsignado` |
| `CrearUsuarioInterno` | Dirección | Usuario | `UsuarioInternoCreado` |
| `CambiarTipoYAlcance` | Dirección | Usuario | `PermisosDeUsuarioCambiados` |
| `DesactivarUsuario` / `ReactivarUsuario` | Dirección | Usuario | `UsuarioDesactivado`, `UsuarioReactivado` |
| `RestablecerSegundoFactor` | Dirección | Usuario | `SegundoFactorRestablecido` |
| `CrearTipoDeUsuario` / `CambiarPermisosDeTipo` / `EliminarTipoDeUsuario` | Dirección | TipoDeUsuario | `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados`, `TipoDeUsuarioEliminado` |
| `DeclararConflictoDeInteres` | Coordinador, Dirección, Comité (HU-17) | ConflictoDeInteres | `ConflictoDeInteresDeclarado` |
| `AsignarResponsableAlterno` | Dirección | ResponsableAlterno | `ResponsableReasignado` |

## 8. Políticas

| Cuando | Entonces |
|---|---|
| `OfertaDeBecaAceptada` (Área 3) | `AsignarRolBecario` a la misma cuenta |
| `UsuarioDesactivado` | Cerrar sus sesiones; Evaluación anula sus evaluaciones Asignadas o En borrador y avisa al Coordinador (HU-75 FA-4); Comunicaciones anula sus plazos |
| `ConflictoDeInteresDeclarado` por Coordinador | Quitar el caso de sus bandejas; crear `ResponsableAlterno` Pendiente; avisar a Dirección; descartar lo no confirmado de ese postulante (HU-79 FA-1) |
| `ConflictoDeInteresDeclarado` por evaluador | Evaluación anula la evaluación y pide reasignar (HU-17) |
| `AccesosDenegadosRepetidos` | Avisar a Dirección |
| `CuentaBloqueada`, `VerificacionEnDosPasosFallida` (bloqueo) | Avisar al titular por correo |
| `PermisosDeUsuarioCambiados`, `UsuarioDesactivado` | Avisar al usuario |

## 9. Puertos de salida

| Puerto | Implementación prevista |
|---|---|
| `IUsuarioRepository`, `ITipoDeUsuarioRepository`, `IConflictoRepository`, `IResponsableAlternoRepository`, `ICatalogoDeIncompatibilidadesRepository` | PostgreSQL, esquema `acceso` |
| `IProveedorDeIdentidad` (ACL) | Keycloak: crear cuenta, enviar verificación, política de contraseña, bloqueo por fuerza bruta, TOTP obligatorio por grupo, cerrar sesiones, restablecer TOTP, invitar |
| `IConsultaDeProgramas` | Área 3: programa de un recurso, responsable |
| `INotificador` | Comunicaciones |
| `IBitacora` | Auditoría |
| `IReloj` | |
