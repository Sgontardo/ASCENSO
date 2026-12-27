# Spec Delta

## ADDED Requirements

### Requirement: Ruta pública autenticada de búsqueda de postulantes para conflictos de interés (HU-79)

`PostulantesController` MUST exponer `GET /postulantes/buscar` protegida con `PoliticasDeAutorizacion.PersonalConSegundoFactor`, ejecutando `BuscarPostulantesParaConflictoQuery` con `esServicioInterno: false` para devolver solo datos mínimos de identificación sin expediente ni datos socioeconómicos, y MUST conservar `GET /internos/postulantes/buscar` para integración interna.

#### Scenario: Personal con segundo factor consulta candidatos por término

- **WHEN** un usuario de personal autenticado con segundo factor (`amr=otp`) invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `200 OK` con la proyección mínima autorizada (sin expediente, correo, teléfono, dirección ni datos socioeconómicos)

#### Scenario: Postulante o personal sin segundo factor recibe 403

- **WHEN** un usuario con rol `Postulante` o un usuario de personal sin `amr=otp` invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `403 Forbidden`

#### Scenario: Solicitud sin token recibe 401

- **WHEN** un cliente sin cabecera `Authorization` invoca `GET /postulantes/buscar?termino=V-123`
- **THEN** Postulaciones responde `401 Unauthorized`

#### Scenario: Ruta interna de búsqueda permanece disponible para M2M

- **WHEN** un servicio con rol `ServicioInterno` invoca `GET /internos/postulantes/buscar?termino=V-123` directamente contra Postulaciones
- **THEN** el endpoint interno conserva su comportamiento y política `BusquedaDePostulantes`
