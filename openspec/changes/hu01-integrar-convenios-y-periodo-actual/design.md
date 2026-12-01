## Context

El agregado `Postulante` ya guarda el periodo y registra el nombre del campo si cambia. El cambio se implementa en los comandos de registro y actualización y en los adaptadores HTTP.

## Decisions

- `IConvenios` llama a `GET /api/programas/convenios/universidades-vigentes` y `GET /api/programas/convenios/universidades/{id}/carreras`. Usa una cuenta de servicio de Keycloak con el rol `Integracion` y la audiencia que valida Programas. La configuración de las credenciales figura en `.env.example`.
- `ICalendarioAcademico` consulta `GET /api/calendario/periodo-actual` y espera un objeto con `codigo`. Se refresca el periodo al guardar explícitamente el perfil. Las consultas de lectura usan el periodo guardado.
- Si Calendario no está disponible o no devuelve un periodo, el registro y la actualización responden 503 con `Area7.NoDisponible` antes de modificar el agregado.
- Los endpoints de perfil y catálogos requieren un JWT de postulante con correo verificado. El JWT de servicio se usa en la llamada interna a Programas.

## Dependencies

- La rama de HU-01 requiere el contrato de convenios de HU-30 para una prueba con Programas real.
- La prueba con Calendario real requiere que el Área 7 publique el endpoint de periodo actual.
