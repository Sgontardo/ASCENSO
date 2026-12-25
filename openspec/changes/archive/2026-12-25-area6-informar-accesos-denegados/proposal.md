## Why

En las pruebas con Keycloak real (2026-12-23), Comunicaciones y Reportería respondían 403 a quien no tenía permiso, pero la bitácora solo mostraba los `AccesoDenegado` de Administración. Esos dos servicios deciden el acceso en su lado con el contexto que les da el Área 7 y nunca le informaban la denegación. La spec `control-de-acceso` (HU-77 FA-2/FA-3, CA-77.4) exige registrarla en datos sensibles y operaciones restringidas, y todo lo de Reportería y la configuración de Comunicaciones lo es.

## What Changes

- **Trazabilidad:** HU-77 (CA-77.4), HU-71 (la bitácora muestra las denegaciones).
- Puerto `IRegistroDeAccesosDenegados` en Reportería y en Comunicaciones.
- Aspecto `AccesoDenegadoBehavior`: cuando un caso de uso termina en `*.AccesoDenegado`, informa usuario, operación y motivo (`SinPermiso` o `DatoAjeno`) al Área 7.
- Adaptador HTTP a `POST /internos/autorizacion/accesos-denegados`, con el mismo cliente M2M que ya consulta el contexto. En modo simulado o sin URL, la denegación queda solo en el log técnico.
- Informar nunca cambia la respuesta: si el Área 7 no contesta, el usuario sigue recibiendo su 403.

## Capabilities

### Modified Capabilities

- `control-de-acceso`

## Impact

- Reportería y Comunicaciones: Application (puerto y behavior) e Infrastructure (adaptador y DI). No hay endpoints, eventos, variables ni migraciones nuevas.
- Administración: sin cambios, porque el endpoint ya existía.
