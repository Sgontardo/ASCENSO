## Context

El adaptador de HU-20 envía `postulacionIds` a `POST /programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento` relativo a la base de Evaluación. La base de Programas para ese cliente termina en `/api`. El mapa de contextos del Área 3 identifica el contrato como D-A3-07.

## Decisions

- La consulta toma el menor valor entre el cupo configurado para el ciclo y el cupo disponible del programa. Reutiliza el presupuesto disponible del agregado y la calculadora de ofertas para estimar el primer periodo.
- Programas pide al Área 1 `GET /ciclos/{id}` para obtener programa, periodo académico y cupo, y `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion` para obtener id, ciclo, programa, universidad y carrera. Se validan las relaciones antes de devolver montos. Postulaciones mantiene la propiedad de esos datos.
- El cliente de Programas solicita un JWT con credenciales de servicio. La consulta devuelve 503 si faltan las credenciales o si no puede obtener los datos de Postulaciones. La prueba de integración sustituye las respuestas HTTP de Keycloak y Postulaciones.
- La consulta conserva las reservas existentes y no emite eventos ni registra uso de matrícula. La oferta sigue reservando con los datos vigentes al emitirse.
