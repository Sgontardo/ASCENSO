# Design: Pulido institucional y resiliencia UX en el portal web

## Arquitectura y separación de responsabilidades

Todos los cambios viven exclusivamente en `src/Web` respetando la dirección de dependencias `shared/ui` ← `app/(portal)/layout.tsx` ← `features/*`:

1. **Período académico dinámico (`PeriodoActualDelPortal.tsx`):**
   - `ShellDelPortal` acepta `periodoAcademico?: ReactNode` manteniendo `"2026-2027"` como respaldo visual por defecto para pruebas aisladas.
   - `app/(portal)/layout.tsx` inyecta `<PeriodoActualDelPortal />`, que consulta `GET /api/calendario/periodo-actual` con `useClienteDeAdministracion()` (en `simulado` muestra `"2026-2"`) y escucha el evento `ascenso:calendario-actualizado` emitido por `CalendarioAcademico.tsx`.
2. **Buscador rápido del topbar (`ShellDelPortal.tsx`):**
   - Filtra `navegacionPorRol(usuario)` sin distinguir mayúsculas ni tildes.
   - Desplegable accesible (`role="listbox"` / `role="option"`), `Enter` navega al primer resultado con `router.push`, `Escape` limpia el filtro y muestra `"Sin secciones coincidentes"` cuando no hay resultados.
3. **Descargas seguras de Postulaciones (`DocumentosDeSoporte.tsx`, `BandejaDeVerificacion.tsx`):**
   - Reemplaza `window.location.assign(destino.href)` por `window.open(destino.href, "_blank", "noopener,noreferrer")` (con respaldo `<a target="_blank" rel="noopener noreferrer">` si el navegador bloquea la ventana), evitando perder la sesión en memoria.
4. **Sidebar adaptable (`ShellDelPortal.tsx`):**
   - `<aside>` usa `md:sticky md:top-0 md:h-screen` y `<nav>` usa `flex-1 overflow-y-auto px-3` para pantallas de 720–768 px de alto.
   - El badge de rol prioriza `Becario` si el usuario tiene `["Postulante", "Becario"]`.
   - `PieDeSesion` muestra `usuario.correo` cuando existe (o las etiquetas formateadas), evitando duplicar el texto del badge de rol.
5. **Campana sincronizada (`configuracion.ts`, `CentroDeNotificaciones.tsx`, `CampanaDeNotificaciones.tsx`):**
   - Constante `EVENTO_NOTIFICACIONES_ACTUALIZADAS = "ascenso:notificaciones-actualizadas"`.
   - `CentroDeNotificaciones` despacha el evento tras `marcarLeida` exitoso; `CampanaDeNotificaciones` escucha y vuelve a consultar `misNotificaciones(1, 1)`.
6. **Páginas de error y 404 en español:**
   - `src/Web/src/app/not-found.tsx`, `src/Web/src/app/error.tsx` y `src/Web/src/app/(portal)/error.tsx` con `LogoMarca`, explicación clara en español, botón *"Reintentar"* (`reset()`) y enlace *"Volver al inicio"*.
7. **Etiquetas humanas y guardia 2FA (`shared/auth/etiquetas.ts`, `inicio/page.tsx`, `GuardiaDeRuta.tsx`):**
   - `ETIQUETAS_ROL` y `ETIQUETAS_AREA` centralizan nombres legibles en español.
   - `MENSAJE_SIN_SEGUNDO_FACTOR` deja de mencionar exclusivamente *"Evaluación"* y `AccesoDenegado` ofrece enlace *"Volver al inicio"*.
8. **Modales resilientes (`shared/ui/Modal.tsx`):**
   - Diálogo con `max-h-[90vh] flex flex-col`, cuerpo `overflow-y-auto` y cierre al hacer clic directamente en el fondo (`evento.target === evento.currentTarget`).
9. **Ruta de retorno segura (`shared/auth/rutaDeRetorno.ts`, `GuardiaDeRuta.tsx`, `login/page.tsx`):**
   - `sessionStorage` almacena solo rutas internas relativas seguras (empiezan por `/`, no por `//`, distintas de `/login`).
   - Se consume una sola vez tras completar el inicio de sesión en `/login`.
10. **Formularios de Postulaciones (`BandejaDeVerificacion.tsx`, `RetiroDePostulacion.tsx`):**
    - Sustituye los últimos 2 `<select>` y 3 `<textarea>` crudos por `<Campo>` manteniendo exactamente las etiquetas y restricciones existentes.

## Seguridad

- No se almacenan tokens en `sessionStorage` ni `localStorage`; `rutaDeRetorno` solo guarda un path interno validado (sin *open redirect*).
- Los enlaces de descarga mantienen la validación de protocolo (`https:` o mismo origen) y usan `noopener,noreferrer`.
