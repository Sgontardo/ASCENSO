## ADDED Requirements

### Requirement: Emisión de identificación normalizada en eventos de perfil del postulante

The system MUST include the normalized `Identificacion` value (`{Tipo}-{NumeroNormalizado}`) in both `PerfilDePostulanteRegistrado` and `PerfilDePostulanteActualizado` events without exposing contact or socioeconomic values (RD-25, contract §4.1).

#### Scenario: Alta de perfil emite PerfilDePostulanteRegistrado con identificacion normalizada
- **WHEN** un postulante registra su perfil con tipo y número de identificación válidos
- **THEN** el evento `PerfilDePostulanteRegistrado` en outbox y bitácora contiene `Identificacion` normalizada (p. ej. `V-12345678`) y omite valores de contacto y datos socioeconómicos

#### Scenario: Actualización de perfil emite PerfilDePostulanteActualizado con identificacion sin valores socioeconómicos
- **WHEN** un postulante actualiza su perfil
- **THEN** el evento `PerfilDePostulanteActualizado` contiene la `Identificacion` vigente normalizada y los nombres de `CamposCambiados`, sin incluir `correo`, `telefono`, `direccion`, `ingresoFamiliar` ni `integrantes`

### Requirement: Endpoints internos de contacto, búsqueda para conflicto y uso de periodo

The system MUST expose `GET /internos/personas/{personaId}/contacto` (`ServicioInterno`), `GET /internos/postulantes/buscar` (`ServicioInterno` or `DeclararConflictoDeInteres` + 2FA, max 20, RD-25), and `GET /internos/periodos/{codigo}/en-uso` (`ServicioInterno`, strict `AAAA-N`) in `Ascenso.Postulaciones`.

#### Scenario: GET /internos/personas/{personaId}/contacto devuelve contacto con nombre desde Área 7 o 503 si falla
- **WHEN** un cliente `ServicioInterno` consulta `/internos/personas/{personaId}/contacto`
- **THEN** responde `200` con `{ personaId, cuentaId, nombre, correo, telefono }` resolviendo `nombre` desde Área 7 (sin dirección ni datos socioeconómicos), `404` si no existe, `400` si el id es vacío y `503` si Área 7 no responde

#### Scenario: GET /internos/postulantes/buscar filtra por término y alcance sin exponer datos sensibles
- **WHEN** se consulta `/internos/postulantes/buscar?termino=&programaId=` con `ServicioInterno` o personal con 2FA y `DeclararConflictoDeInteres`
- **THEN** responde `200` con máximo 20 registros `{ personaId, postulacionId, nombre, identificacion, programaId, nombrePrograma }` dentro del alcance autorizado, `400` si `termino` tiene menos de 2 caracteres, `403` sin permiso o fuera de alcance, y nunca incluye datos socioeconómicos ni de contacto

#### Scenario: GET /internos/periodos/{codigo}/en-uso valida AAAA-N e informa si existen ciclos ligados
- **WHEN** `administracion-calendario` (`ServicioInterno`) consulta `/internos/periodos/{codigo}/en-uso`
- **THEN** responde `400` si `codigo` no cumple `AAAA-N` o `200 { codigo, enUso, motivo }` indicando `true` si existe algún ciclo en ese periodo (en cualquier estado)
