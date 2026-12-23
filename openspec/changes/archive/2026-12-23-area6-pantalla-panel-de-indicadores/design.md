## Decisions

- **Un solo puerto de canal.** Se reusa `CanalEnVivo` y `canalSignalR` de Comunicaciones (misma Área 6) en lugar de duplicar el adaptador. En modo simulado o sin sesión el canal es inactivo.
- **El hub solo avisa.** `indicadoresActualizados` trae la hora de los datos; la pantalla vuelve a pedir el panel con los filtros aplicados, así el servidor sigue aplicando el alcance del usuario.
- **Detalle bajo demanda.** Cada tarjeta ofrece su detalle (`/panel-de-indicadores/{indicador}`); nunca muestra datos socioeconómicos porque Reportería no los guarda.
- **Permiso del servidor.** La guardia de ruta deja pasar a la Dirección; un 403 (por ejemplo, un Coordinador) se muestra como «No tiene permiso».
