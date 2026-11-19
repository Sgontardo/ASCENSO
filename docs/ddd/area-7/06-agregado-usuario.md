# 06 · Agregado `Usuario`

**BC:** Identidad y Acceso · **RF:** RF-37 (+RF-01) + restricción técnica del cliente (verificación en dos pasos) · **HU:** HU-73, HU-74, HU-75
**Propósito:** saber quién es cada persona, en qué estado está su cuenta y sobre qué puede actuar.

**Decisión clave:** la autenticación (contraseñas, verificación de correo, segundo factor, sesiones) es **genérica** y la hace el proveedor de identidad (Keycloak) detrás de una **capa anticorrupción**. La **autorización** (permisos, alcance por programa, propiedad del dato, conflictos, datos socioeconómicos) es **del negocio** y vive en nuestro modelo.

El contexto Identidad y Acceso tiene estos elementos:

| Tipo | Elemento | HU | Documento |
|---|---|---|---|
| Agregado | `Usuario` | HU-73, HU-74, HU-75 | este |
| Agregado | `TipoDeUsuario`, `CatalogoDeIncompatibilidades` | HU-76 | [07](07-agregado-tipo-de-usuario.md) |
| Agregado | `ConflictoDeInteres`, `ResponsableAlterno` | HU-79 (y HU-17 del Área 2) | [08](08-agregado-conflicto-de-interes.md) |
| Servicio de dominio | `ServicioDeAutorizacion`, `DetectorDeAccesosDenegados` | HU-77 | [09](09-servicio-de-autorizacion.md) |
| Servicio de dominio | `GuardianDeDireccion` | HU-75 FA-5 | este |

---

## 1. Estructura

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

**Value objects** (detalle en [12](12-value-objects.md)):

- `Correo` — formato válido; normalizado.
- `PoliticaDeContrasena` — mínimo 10 caracteres, con letras y números (la valida el proveedor; el dominio conoce la regla para mensajes).
- `Alcance` — `Incluye(programaId)`; un `EvaluadorExterno` solo admite `ComitesDe`; un `Interno` admite `Todos` o `Programas`.
- `PoliticaDeBloqueo` — `MaxIntentos = 5`, `Duracion = 15 min` (configurables).

## 2. Comportamiento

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

## 3. Invariantes

- **I-U1** El correo es único. Si ya pertenece a un Postulante o Becario, no se crea un usuario interno con él (la misma persona no es postulante y personal a la vez). (HU-75 FA-1, CA-75.2)
- **I-U2** Solo cuentas `Activo` (y no bloqueadas) inician sesión; una cuenta sin verificar recibe el pedido de verificar. (CA-73.2)
- **I-U3** Un usuario nunca se borra: solo se desactiva. (CA-75.6)
- **I-U4** Siempre existe al menos un usuario `Activo` del tipo Dirección: no se puede desactivar ni cambiar de tipo al último. (HU-75 FA-5, CA-75.7) — lo verifica `GuardianDeDireccion`.
- **I-U5** Un evaluador externo solo tiene alcance sobre comités; nunca ve datos financieros ni de otros programas. (HU-75 FA-2, CA-75.3)
- **I-U6** Un Postulante o Becario tiene una sola cuenta con ambos roles. (CA-73.5)
- **I-U7** El tipo de usuario asignado no puede tener permisos incompatibles (lo garantiza `TipoDeUsuario`).

## 4. Políticas

| Cuando | Entonces |
|---|---|
| `OfertaDeBecaAceptada` (Área 3) | `AsignarRolBecario` a la misma cuenta |
| `UsuarioDesactivado` | Cerrar sus sesiones; Evaluación anula sus evaluaciones Asignadas o En borrador y avisa al Coordinador (HU-75 FA-4); Comunicaciones anula sus plazos |
| `CuentaBloqueada`, `VerificacionEnDosPasosFallida` (bloqueo) | Avisar al titular por correo |
| `PermisosDeUsuarioCambiados`, `UsuarioDesactivado` | Avisar al usuario |
