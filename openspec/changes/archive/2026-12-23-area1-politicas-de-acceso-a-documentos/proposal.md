## Why

La auditoría del Área 1 identificó que el listado de documentos y la generación de enlaces de descarga solo declaran autenticación en sus rutas. Se necesitan políticas explícitas para comprobar los permisos antes de consultar el expediente.

## What Changes

- Aplicar una política de listado y una política de enlace firmado en la API de Postulaciones.
- Verificar `401` sin autenticación y `403` cuando la identidad autenticada carece de los permisos de la ruta. Conservar `404` cuando la postulación está fuera del alcance de una identidad habilitada.

## Capabilities

### Modified Capabilities

- `postulaciones`: acceso a documentos de soporte del RF-03 (HU-06, CA-06.6 y RD-123).

## Impact

- Microservicio de Postulaciones y sus pruebas de integración. Evaluación mantiene el acceso al enlace firmado para expedientes En evaluación.
