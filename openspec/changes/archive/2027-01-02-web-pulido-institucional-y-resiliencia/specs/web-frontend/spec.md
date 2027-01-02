# Spec Delta

## ADDED Requirements

### Requirement: Período académico dinámico y buscador rápido en el shell del portal

El shell autenticado del portal MUST mostrar el período académico actual consultado desde `/api/calendario/periodo-actual` (actualizado al avanzar el calendario) y ofrecer en la barra superior un buscador que filtre y navegue a las secciones permitidas para el rol. El menú lateral MUST ser fijo con scroll vertical en escritorio y priorizar el distintivo `Becario`.

#### Scenario: Período académico refleja el backend y se actualiza en vivo

- **WHEN** `PeriodoActualDelPortal` monta o recibe el evento `ascenso:calendario-actualizado`
- **THEN** consulta `/api/calendario/periodo-actual` y muestra el código vigente devuelto por Administración

#### Scenario: Buscador del topbar filtra secciones permitidas y navega con Enter

- **WHEN** el usuario escribe `"ranking"` en el buscador y pulsa `Enter`
- **THEN** muestra `"Ranking y casos límite"` en la lista de resultados y navega a su ruta; si no hay coincidencias muestra `"Sin secciones coincidentes"` y `Escape` limpia la búsqueda

#### Scenario: Sidebar fijo con scroll y prioridad de rol Becario

- **WHEN** un usuario con roles `["Postulante", "Becario"]` renderiza el portal
- **THEN** el distintivo muestra `Becario`, el contenedor del menú lateral tiene `overflow-y-auto` y el `<aside>` aplica posicionamiento fijo en escritorio

### Requirement: Descargas de postulaciones sin pérdida de sesión y campana sincronizada

Las descargas de documentos en `DocumentosDeSoporte` y `BandejaDeVerificacion` MUST abrirse en una nueva pestaña con `noopener,noreferrer` sin navegar fuera del portal. `CampanaDeNotificaciones` MUST refrescar el contador de no leídas cuando `CentroDeNotificaciones` marca una notificación como leída.

#### Scenario: Descarga documental preserva la sesión en memoria

- **WHEN** el usuario descarga un archivo desde `DocumentosDeSoporte` o `BandejaDeVerificacion`
- **THEN** se invoca `window.open` con `"_blank"` y `"noopener,noreferrer"` sin llamar a `window.location.assign`

#### Scenario: Marcar notificación como leída actualiza la campana

- **WHEN** `CentroDeNotificaciones` completa `marcarLeida` o se despacha `ascenso:notificaciones-actualizadas`
- **THEN** `CampanaDeNotificaciones` vuelve a consultar `misNotificaciones(1, 1)` y actualiza o oculta el contador rojo

### Requirement: Páginas de error y ruta no encontrada en español y retorno post-login

El portal MUST ofrecer páginas personalizadas en español para rutas no encontradas (`not-found.tsx`) y errores de ejecución (`error.tsx`). `GuardiaDeRuta` MUST guardar la ruta interna segura antes de redirigir a `/login`, y `/login` MUST redirigir allí una sola vez tras autenticarse.

#### Scenario: Ruta de retorno segura valida destino y se consume una sola vez

- **WHEN** se guarda `/evaluacion/ranking` y luego se consume tras el login
- **THEN** devuelve `/evaluacion/ranking` la primera vez y `null` en lecturas siguientes, mientras que `//evil.com`, `https://evil.com` o `/login` se descartan

#### Scenario: Páginas 404 y error muestran mensajes en español

- **WHEN** se renderiza `not-found.tsx` o `error.tsx`
- **THEN** muestran la marca ASCENSO, un mensaje claro en español y acciones para volver al inicio o reintentar

### Requirement: Consistencia visual de inicio, guardia 2FA, modales con scroll y formularios de postulación

La pantalla `/inicio` MUST mostrar etiquetas legibles de roles y áreas en lugar de identificadores técnicos o URLs. `GuardiaDeRuta` MUST usar un mensaje de 2FA general con enlace a `/inicio`. `Modal` MUST soportar scroll interno y cierre por clic en el fondo, y `BandejaDeVerificacion`/`RetiroDePostulacion` MUST usar `<Campo>`.

#### Scenario: Modal largo permite scroll y cierra al hacer clic en el fondo

- **WHEN** se abre un `<Modal>` y el usuario pulsa sobre el fondo semitransparente
- **THEN** el diálogo tiene altura máxima con scroll interno en el cuerpo y se ejecuta `onCerrar` sin cerrarse al pulsar dentro del contenido

#### Scenario: Guardia 2FA y pantalla de inicio usan textos humanos

- **WHEN** se muestra `AccesoDenegado` por falta de 2FA o se abre `/inicio`
- **THEN** el aviso de 2FA no queda restringido al módulo de Evaluación, incluye el enlace *"Volver al inicio"*, y `/inicio` muestra etiquetas legibles de rol y área
