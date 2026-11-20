# 12 · Value Objects

Inmutables, con igualdad por atributos y validación en el constructor. En EF Core se mapean con `OwnsOne` / conversores de valor; no son entidades.

## Shared Kernel (compartidos con todas las áreas)

| VO | Atributos y reglas |
|---|---|
| `CodigoDePeriodo` | Formato `AAAA-N` (N = 1, 2 o 3 si hay intensivo); comparable y ordenable. Es el **lenguaje publicado** del Calendario. |
| `Actor` | Contrato de la bitácora (ver [`area-6/13`](../area-6/13-value-objects.md)). El Área 7 aporta `UsuarioId` y el rol vigente. |
| Ids tipados | `UsuarioId`, `PersonaId`, `ProgramaId`, `TipoDeUsuarioId`, `ConflictoId` (envuelven `Guid`). |

## Identidad y Acceso

| VO | Atributos y reglas |
|---|---|
| `Correo` | Formato válido; normalizado en minúsculas; único en la plataforma (lo garantiza el repositorio). |
| `ClaseDeUsuario` | `Externo`, `Interno`, `EvaluadorExterno`. |
| `RolFijo` | `Postulante`, `Becario`. Solo clase Externo; no editables. |
| `EstadoDeUsuario` | `PendienteDeVerificacion`, `Activo`, `Bloqueado`, `Desactivado`. |
| `Alcance` | `Todos` \| `Programas[ids]` \| `ComitesDe[ids]`. `Incluye(programaId)`. Un `EvaluadorExterno` solo admite `ComitesDe`; un `Interno`, `Todos` o `Programas`. |
| `PoliticaDeContrasena` | Mínimo 10 caracteres, con letras y números (la aplica el proveedor; el dominio la conoce para los mensajes). |
| `PoliticaDeBloqueo` | `MaxIntentos = 5`, `Duracion = 15 min` (configurables). |
| `Permiso` | Enum de la lista fija ([07](07-agregado-tipo-de-usuario.md) §2). Se verifica el permiso, nunca el nombre del tipo. |
| `ReglaDeIncompatibilidad` | Par `(PermisoA, PermisoB)`; distinto de sí mismo; sin repetir (orden indiferente). |
| `CausaDeConflicto` | `Parentesco`, `RelacionAcademica`, `RelacionLaboral`, `RelacionPersonal`, `Otra`. |
| `ExplicacionDeConflicto` | Texto no vacío, hasta 500 caracteres. |
| `ReferenciaDeExpediente` | Tipo (Postulación, Beca), `Id`. Origen de un conflicto. |
| `EstadoDeResponsableAlterno` | `PendienteDeAsignacion`, `Asignado`. |
| `Decision` | `Permitido(camposVisibles)` \| `Denegado(motivo)`. El motivo solo va a la bitácora; hacia afuera la respuesta es uniforme. |
| `MotivoDeDenegacion` | `SesionInvalida`, `SegundoFactorRequerido`, `SinPermiso`. |

## Calendario Académico

| VO | Atributos y reglas |
|---|---|
| `RangoDeFechas` | `Inicio < Fin`; `SeSolapaCon(otro)`. |
| `EstadoDePeriodo` | `Futuro`, `Actual`, `Anterior`. |
