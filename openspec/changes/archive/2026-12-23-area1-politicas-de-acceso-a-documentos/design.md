## Context

Postulaciones valida el JWT de Keycloak. El handler de lectura comprueba titularidad, programa, conflictos y estado antes de devolver documentos o firmar una descarga.

## Decisions

- El listado exige Postulante con correo verificado o Coordinador con segundo factor. El enlace admite también al cliente configurado de Evaluación con rol `ServicioInterno`.
- Las políticas y la identificación de capacidades del actor usan los mismos criterios de seguridad. La comprobación del expediente sigue en el caso de uso de lectura y devuelve `404` para recursos fuera del alcance del actor, o `403` para un conflicto de interés.
- El cambio no agrega escrituras ni eventos de bitácora. La firma del enlace conserva su vencimiento y solo ocurre después de comprobar el acceso al expediente.
