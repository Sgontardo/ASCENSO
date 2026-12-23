## Decisions

- El listado admite a postulantes con correo verificado y a coordinadores con segundo factor. La solicitud del enlace admite también al rol `ServicioInterno` en la política de la ruta.
- El permiso efectivo del servicio interno se limita al cliente de Evaluación configurado y a expedientes En evaluación. Un cliente distinto recibe `404` sin consultar el expediente. El caso de uso sigue comprobando la titularidad, el programa, los conflictos de interés y el estado.
- La autorización de las rutas y la identificación de capacidades del actor comparten los criterios de correo verificado y segundo factor. La generación del enlace firmado mantiene el tiempo de vigencia de cinco minutos.
