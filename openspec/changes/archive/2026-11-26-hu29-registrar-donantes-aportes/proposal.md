# Proposal: HU-29 Registrar donantes y sus aportes

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-13 · **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero · **Secundario:** Dirección de la Fundación (también registra)
- **Reglas:** RN-12, RD-09, RD-10, RN-03
- **Depende de:** HU-26 (programa con aportes iniciales), HU-28 (token de concurrencia `VersionDeRevision`)
- **Habilita:** HU-26 con donantes reales, HU-32 (presupuesto y disponible), HU-33 (reserva sobre el disponible) y el reporte de impacto al donante (Área 6)
- **Microservicio:** programas (hoy `src/Becas.*`)

## Why

Las becas se pagan con fondos de donantes, pero hoy la plataforma no tiene un registro de **quién aportó, cuánto, a qué programa y para qué periodo**:

1. **No hay historial confiable de fondos.** No se puede responder a un donante cuánto aportó ni preparar el reporte financiero (Área 4) o de impacto (Área 6).
2. **El presupuesto no se mantiene al día.** El presupuesto total es la suma de los aportes (RD-09). Hoy los aportes solo nacen al registrar el programa y el lector de donantes es simulado: acepta cualquier identificador como donante activo.
3. **Corregir un error reescribiría la historia.** RD-10 prohíbe editar o borrar aportes; hace falta un mecanismo de corrección que deje rastro.

## What Changes

- **Donantes (nuevo agregado `Donante`):** el Administrador financiero o la Dirección registra donantes (empresa, egresado o persona) con identificación fiscal única (RIF o cédula, normalizada), nombre y contacto. Puede actualizar el contacto (nunca la identificación) y desactivarlo. Un donante Inactivo conserva sus aportes y no recibe nuevos (CA-29.1, FA-1, FA-5, FA-6).
- **Aportes:** se registran sobre el programa (`ProgramaDeBeca.RegistrarAporte`) con donante activo, periodo académico, monto mayor que cero, fecha del aporte (no futura) y referencia del acuerdo. El presupuesto total se recalcula (CA-29.2, FA-2, FA-3). Los aportes iniciales de la HU-26 se registran igual, con el periodo de inicio y una referencia estándar.
- **Ajustes:** un aporte nunca se edita ni se borra; se corrige con un **ajuste** positivo o negativo, distinto de cero, con justificación y referencia al aporte original (FA-4, CA-29.4).
  - Un ajuste no puede dejar el disponible del programa por debajo de cero (CA-29.5).
  - Tampoco puede dejar negativo el neto del aporte que corrige (regla implícita, ver design).
- **Consultas:**
  - Aportes por donante, por programa y por periodo, con sus ajustes al lado (CA-29.3).
  - Búsqueda y detalle de donantes, incluidas las respuestas de identificación duplicada que ofrecen abrir el existente.
- **Seguridad:** solo el Administrador financiero o la Dirección con verificación en dos pasos registran y consultan; un Coordinador recibe acceso denegado (CA-29.6, RN-12).
- **Inmutabilidad en tres niveles:**
  - Dominio: no hay operaciones de modificación.
  - API: no hay endpoints de edición ni borrado.
  - Persistencia: un interceptor rechaza cualquier `UPDATE` o `DELETE` de aportes y ajustes.
- **Concurrencia:** la identificación única la protege un índice único; aportes y ajustes simultáneos sobre el mismo programa, el token `VersionDeRevision` (HU-28).
- **Lector de donantes real:** `IDonanteReader` pasa a leer el agregado `Donante`. Desde ahora un programa (HU-26) solo acepta aportes de donantes **registrados y activos**, como dice su spec.
- Toda operación queda en la bitácora (RN-03). **No hay notificaciones.**

**Fuera de alcance:**
- Pantalla de presupuesto en vivo (HU-32) y reserva de presupuesto (HU-33).
- Reporte financiero para donantes (RF-23) y reactivación de donantes (no está definida).
- La deuda técnica de infraestructura que el DDD asignaba a esta HU (PostgreSQL con migraciones, outbox, Keycloak real y mover el código a `src/Programas/`, carpeta prevista que todavía no existe). Se propone como un cambio técnico propio, porque mezclarla con la HU-29 haría el commit inauditable (design, decisión 9).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `programas-y-fondos`: agrega donantes, aportes con periodo y referencia, ajustes y sus consultas.

## Impact

- **Dominio:**
  - Agregado nuevo `Donante` con los VO `IdentificacionFiscal` (estrategias `Rif` y `Cedula`), `NombreODenominacion` y `ContactoDelDonante`, y los enums `TipoDeDonante` y `EstadoDonante`.
  - `ProgramaDeBeca` gana `RegistrarAporte`, `RegistrarAjuste`, `Disponible` y `AjustesDeAporte`.
  - `Aporte` gana periodo, fecha del aporte, referencia y quién lo registró.
  - Entidad `AjusteDeAporte` y VO `MontoDeAjuste` y `Justificacion`.
  - Eventos `DonanteRegistrado`, `DonanteActualizado`, `DonanteDesactivado`, `AporteRegistrado` y `AporteAjustado`; errores `DonanteErrors` y `AporteErrors`.
- **Aplicación:** comandos y consultas de donantes, aportes y ajustes, puertos `IDonanteRepository` e `IAportesReader`, y manejadores de bitácora.
- **Infraestructura:**
  - Tabla `Donantes` con índice único sobre la identificación normalizada.
  - Columnas nuevas en `Aportes` y tabla `AjustesDeAporte`.
  - Interceptor de inmutabilidad, `DonanteRepository` y lector real de donantes (se retira el simulado).
- **API:** `DonantesController` y `AportesController`; política `RequiereFinanzasODireccion2FA`.
- **Pruebas de la HU-26, HU-27 y HU-28:** sus pruebas de API registran primero los donantes que usan.
- **Modelo de dominio:** `docs/ddd/area-3/07-agregado-donante.md`, `06-agregado-programa-de-beca.md` (aportes y ajustes), `12-value-objects.md`, `14-eventos-de-dominio.md` y `19-decisiones-y-supuestos.md` (deuda técnica).
