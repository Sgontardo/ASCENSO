# 08 · Agregados `ConflictoDeInteres` y `ResponsableAlterno`

**BC:** Identidad y Acceso · **RF:** RF-39 · **HU:** HU-79 (y HU-17 del Área 2)
**Propósito:** que quien tiene una relación con un postulante no decida sobre su caso, en este ciclo ni en los siguientes, y que otra persona asuma esas decisiones.

## 1. Agregado `ConflictoDeInteres`

Registro **único** de conflictos para toda la plataforma (Partnership con Evaluación, D-A7-03).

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

## 2. Agregado `ResponsableAlterno`

Quién decide sobre un postulante cuando el responsable declaró conflicto.

| Atributo | Notas |
|---|---|
| `Postulante` (`PersonaId`), `ProgramaId` | |
| `ResponsableOriginal` | Usuario con conflicto |
| `Alterno` | Otro Coordinador, o un usuario de Dirección |
| `ConflictoId` | Causa de la reasignación |
| `Estado` | `PendienteDeAsignacion`, `Asignado` |

```mermaid
stateDiagram-v2
    [*] --> PendienteDeAsignacion: ConflictoDeInteresDeclarado (Coordinador o Dirección)
    PendienteDeAsignacion --> Asignado: AsignarResponsableAlterno
```

Invariantes: el alterno no puede tener conflicto con ese postulante; si quien declaró es Dirección, el alterno es otro usuario de Dirección (HU-79 FA-2); si no hay ninguno disponible, queda `PendienteDeAsignacion` y la decisión espera. Evento: `ResponsableReasignado`.

## 3. Cómo lo usa la autorización

El `ServicioDeAutorizacion` ([09](09-servicio-de-autorizacion.md)) consulta el registro en su paso 6: si existe un `ConflictoDeInteres(usuario, recurso.Persona)`, la operación se deniega. En el paso 5, un `ResponsableAlterno` asignado da alcance sobre ese postulante aunque el programa no esté en su `Alcance`.

## 4. Comandos y políticas

| Comando | Actor | Evento |
|---|---|---|
| `DeclararConflictoDeInteres` | Coordinador, Dirección, Comité (HU-17) | `ConflictoDeInteresDeclarado` |
| `AsignarResponsableAlterno` | Dirección | `ResponsableReasignado` |

| Cuando | Entonces |
|---|---|
| `ConflictoDeInteresDeclarado` por Coordinador | Quitar el caso de sus bandejas; crear `ResponsableAlterno` Pendiente; avisar a Dirección; descartar lo no confirmado de ese postulante (HU-79 FA-1) |
| `ConflictoDeInteresDeclarado` por evaluador | Evaluación anula la evaluación y pide reasignar (HU-17) |
| `ResponsableReasignado` | Comunicaciones avisa al alterno |
