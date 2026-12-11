# Proposal: HU-79 Declarar un conflicto de interés como Coordinador o Dirección

## Why

Un Coordinador o un usuario de Dirección puede tener una relación con un postulante (parentesco, relación académica, laboral o personal) que le impide decidir con imparcialidad sobre su caso. RF-39 y la regla RN-02 piden que pueda declararlo, quede excluido de toda decisión sobre esa persona en este y en los siguientes ciclos, otra persona asuma esas decisiones y quede constancia permanente. La HU-17 cubre lo mismo para los miembros del comité.

## What Changes

- El Coordinador busca al postulante por nombre o cédula sin abrir su expediente, elige **Declarar conflicto de interés**, selecciona la causa (parentesco, relación académica, relación laboral, relación personal u otra) y escribe una explicación breve.
- El sistema advierte que no se puede deshacer; al confirmar registra `ConflictoDeInteresDeclarado` con persona, postulante, causa, explicación, fecha y hora (CA-79.4).
- Quita la postulación y la beca de ese postulante de las bandejas del declarante y le bloquea el expediente (HU-77 FA-5, CA-79.1).
- Avisa a la Dirección para que asigne otro responsable (`ResponsableReasignado`, CA-79.2); si el programa no tiene otro Coordinador, la Dirección asume esas decisiones (FA-3).
- Lo que el declarante tenía a medio hacer sobre ese postulante se descarta; lo confirmado se mantiene y queda marcado en la bitácora como anterior a la declaración (FA-1).
- Si declara un usuario de Dirección, otro usuario de Dirección toma sus decisiones; si no hay otro Activo, la decisión queda pendiente (FA-2).
- No se puede retirar (CA-79.3) y sigue vigente en ciclos siguientes (CA-79.5). Una declaración duplicada no se crea (FA-4). Un Miembro del comité declara por la HU-17 (FA-5).

## Capabilities

### New Capabilities

- `conflictos-de-interes`: declaración irreversible y permanente de conflictos de interés del personal con un postulante, con exclusión de decisiones y reasignación del responsable (Área 7, BC Identidad y Acceso).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-39 y regla transversal de conflicto de interés.
  - HU-79: CA-79.1 a CA-79.5 y FA-1 a FA-5.
  - Reglas RN-02 (quien declara no participa ni decide), RD-23 (verificación en el servidor) y RN-03 (bitácora).
  - Bitácora: `ConflictoDeInteresDeclarado`, `ResponsableReasignado`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso). Cambios en el dominio: agregados `ConflictoDeInteres` y `ResponsableAlterno`; el servicio de autorización (HU-77) trata al postulante como fuera de alcance del declarante.
  - Evaluación (Área 2): la HU-17 ya guarda los conflictos del comité en su propio contexto; hay que decidir si se unifica en un registro único (ver design.md).
  - Áreas 1, 3, 4 y 5: descartan las decisiones no confirmadas del declarante sobre ese postulante y dirigen sus bandejas al responsable alterno.
  - Comunicaciones (Área 6): aviso a la Dirección; las consultas del postulante van al responsable alterno (HU-66).
- **Documentación de referencia:** `docs/ddd/area-7/08-agregado-conflicto-de-interes.md`, `09-servicio-de-autorizacion.md`, `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
