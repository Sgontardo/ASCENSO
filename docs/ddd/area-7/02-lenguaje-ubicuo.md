# 02 · Lenguaje ubicuo

Regla de la clase: **una palabra, un significado, el mismo en la conversación, el documento y el código**.
Cada término indica su contexto (BC). La columna "En código" es el nombre que deben usar las clases, tablas y eventos (sin traducir al inglés, para no crear una segunda lengua).

Los términos de Comunicaciones, Reportería y Auditoría (notificación, plazo, consulta, bitácora, reporte de impacto…) están en [`docs/ddd/area-6/02-lenguaje-ubicuo.md`](../area-6/02-lenguaje-ubicuo.md).

## 1. Términos del PRD que reutilizamos tal cual

Postulante, Becario/a, Programa de beca, Comité evaluador, Ciclo de postulación, Renovación (ver Glosario del PRD). Estados de la postulación y de la beca según las Reglas Transversales del PRD y RD-15/RD-16 del equipo.

## 2. Contexto Identidad y Acceso

| Término | Definición | En código |
|---|---|---|
| Cuenta | Credenciales de acceso de una persona (correo y contraseña) en el proveedor de identidad | — (Keycloak) |
| Usuario | Persona con cuenta en la plataforma, con su clase, tipo de usuario o roles fijos, alcance y estado | `Usuario` |
| Usuario externo | Postulante o Becario. Roles **fijos**, no editables; solo actúa sobre sus propios datos | `ClaseDeUsuario.Externo` |
| Usuario interno | Personal de la Fundación (Coordinador, Administrador financiero, Dirección, Miembro del comité interno) | `ClaseDeUsuario.Interno` |
| Evaluador externo | Miembro del comité que no es personal de la Fundación; su alcance solo puede ser el comité de uno o más programas | `ClaseDeUsuario.EvaluadorExterno` |
| Tipo de usuario | Conjunto con nombre de permisos (por ejemplo, "Coordinador de programa"). Los tipos base vienen creados; la Dirección puede crear otros | `TipoDeUsuario` |
| Permiso | Operación de una **lista fija** que define el sistema (por ejemplo, "confirmar desembolsos"). Se verifica el permiso, nunca el nombre del tipo | `Permiso` (enum) |
| Permisos incompatibles | Pares de permisos que ningún tipo puede tener juntos (RD-24) | `ReglaDeIncompatibilidad` |
| Alcance | Sobre qué programas actúa un usuario interno: todos, o una lista. Para evaluadores externos, solo comités | `Alcance` (VO) |
| Dato propio | Dato que pertenece al Postulante o Becario que lo pide | — |
| Verificación en dos pasos (2FA) | Segundo factor (código de aplicación autenticadora) exigido al iniciar sesión a Coordinador, Comité, Administrador financiero y Dirección (RN-12) | — |
| Sesión verificada | Sesión que completó la verificación en dos pasos | — |
| Código de un solo uso (OTP) | Código enviado en el momento para confirmar una operación sensible (Área 4). **No** es el segundo factor de inicio de sesión | — |
| Bloqueo temporal | Estado de una cuenta tras 5 intentos fallidos (configurable): 15 minutos sin poder iniciar sesión | `Bloqueada` |
| Desactivar | Dejar a un usuario sin acceso conservando todo su historial. **No existe borrar** | `Desactivar` |
| Acceso denegado | Rechazo de una operación por falta de sesión, permiso, alcance o propiedad del dato | `AccesoDenegado` |
| Datos socioeconómicos | Ingreso familiar y composición familiar del postulante; solo los ven el propio postulante y quien evalúa o decide sobre su postulación (RD-25) | — |
| Conflicto de interés | Declaración permanente de que un usuario interno (o evaluador) tiene una relación con un **postulante (persona)** que le impide decidir sobre su caso, en este y en los siguientes ciclos | `ConflictoDeInteres` |
| Causa del conflicto | Parentesco, relación académica, relación laboral, relación personal u otra | `CausaDeConflicto` (enum) |
| Responsable alterno | Coordinador (o Dirección) que asume las decisiones sobre un postulante cuando el responsable declaró conflicto | `ResponsableAlterno` |

## 3. Contexto Calendario Académico

| Término | Definición | En código |
|---|---|---|
| Periodo académico | Lapso con código `AAAA-N` (por ejemplo, 2026-1), fecha de inicio y de fin, al que se ligan programas, ciclos, reportes y renovaciones | `PeriodoAcademico` |
| Código de periodo | Identificador legible y único con formato `AAAA-N` | `CodigoDePeriodo` (VO) |
| Estado del periodo | **Futuro** (aún no empieza), **Actual** (exactamente uno), **Anterior** (ya pasó; solo consulta) | `EstadoDePeriodo` |
| Calendario académico | Secuencia ordenada de periodos sin solapamiento, con un único periodo Actual | `CalendarioAcademico` |
| Cambio de periodo | Paso de un periodo Futuro a Actual (automático en su fecha de inicio, o anticipado con justificación); el Actual pasa a Anterior | `PeriodoActualCambiado` |
| Trabajo en curso | Renovaciones pendientes, reportes por evaluar y desembolsos programados del periodo anterior; el cambio de periodo no los interrumpe (RN-24) | — |

## 4. Panel de indicadores

| Término | Definición | En código |
|---|---|---|
| Panel de indicadores | Vista de Dirección con cuatro indicadores que se actualizan solos | — (modelo de lectura `ProyeccionDeIndicadores`) |
| Postulantes activos por ciclo | Postulaciones en Recibida, En verificación o En evaluación | — |
| Tasa de aprobación | Otorgadas ÷ postulaciones con decisión final (Otorgada, Rechazada, No elegible). Retiradas no cuentan | — |
| Presupuesto ejecutado vs. disponible | Por programa: desembolsado, comprometido y disponible | — |
| Becario en riesgo | Beca en estado activo (RD-15) con permanencia "No cumple", o con compromiso o reporte académico vencido | — |

## 5. Palabras que NO se usan (y por qué)

| No usar | Usar | Motivo |
|---|---|---|
| "Rol" para referirse a lo que configura Dirección | **Tipo de usuario** | "Rol" se reserva para los roles fijos externos (Postulante, Becario) y para el rol del actor en la bitácora |
| "Semestre" | **Periodo académico** | El PRD usa periodo y el formato `2026-1` |
| "Eliminar usuario" | **Desactivar usuario** | No existe borrado físico |
| "Admin" | **Dirección** o **Administrador financiero** | Son dos actores distintos del PRD |
| "OTP" para el segundo factor de inicio de sesión | **Verificación en dos pasos** | El OTP es el código de operaciones sensibles del Área 4 |
