## Context

Administración expone `api/calendario/periodos` (lectura anónima; escritura con política `Personal` más el permiso `GestionarCalendario`) y `api/conflictos-de-interes` (declarar y `mios` con `DeclararConflictoDeInteres`; `reasignaciones` y `alterno` con `GestionarUsuarios`). Postulaciones ofrece `internos/postulantes/buscar`, que devuelve solo nombre, identificación y programa y ya admite al personal con 2FA. Las pantallas del Área 7 siguen un patrón: API enlazada a la sesión por hook, componente que acepta la API por prop para las pruebas, y `GuardiaDeIdentidad` que exige el rol y el segundo factor.

## Goals / Non-Goals

**Goals:** cubrir el flujo de HU-78 y HU-79 desde el portal con las mismas piezas del Área 7.

**Non-Goals:** cambiar reglas del backend; el aviso por correo de la Dirección (ya lo emite el servicio).

## Decisions

- **Dos APIs nuevas junto a `identidadApi`.** `calendarioApi` y `conflictosApi` usan `crearClienteDeAdministracion`, así un 401 por falta de segundo factor lleva a la verificación y no cierra la sesión. La búsqueda de postulantes usa un `ClienteHttp` contra el proxy `/api/postulaciones`.
- **El estado del periodo decide las acciones.** Futuro: editar ambas fechas, eliminar y adelantar. Actual: editar solo el fin. Anterior: solo lectura. El servidor vuelve a validarlo.
- **Confirmación explícita en lo irreversible.** Declarar un conflicto y adelantar un periodo exigen marcar una casilla de confirmación; el botón queda deshabilitado mientras no se marque.
- **Búsqueda sin expediente.** La lista de resultados muestra solo nombre, cédula y programa, aunque la respuesta traiga el id de la postulación (se usa solo como `origenId`).
- **Alternos elegibles en el cliente como ayuda.** Se ofrecen usuarios activos de tipo Coordinador o Dirección distintos del declarante; si declaró la Dirección, solo Dirección. La regla final (y el conflicto del alterno) la decide el servidor.

## Risks / Trade-offs

- [Cambiar `next.config.ts`, compartido] → solo se agrega una ruta a la lista existente de Postulaciones; no cambia ninguna otra.
- [Coordinador sin acceso al panel de Identidad] → se agrega una entrada de menú directa a Conflictos; el Miembro del Comité no recibe entrada nueva (su menú se limita a evaluación) y declara desde la ruta.
