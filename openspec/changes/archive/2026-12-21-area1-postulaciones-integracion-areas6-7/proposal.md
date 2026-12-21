## Why

Iniciar el **Bloque B** cerrando todos los contratos pendientes entre el **Área 1 (`Ascenso.Postulaciones`)** y las Áreas 4, 6 y 7 según `docs/acuerdos/contratos-interareas-areas6-7.md` (§3.1, §4.1, §5.1, §5.3, §6.1, §8.1, §8.2, §10) y `src/Desembolsos/CONTRATOS-PENDIENTES.md` §5.1: corregir `ValidIssuers` (interno + público) y audiencia por defecto `postulaciones-api`, emitir `identificacion` real en los eventos de perfil hacia Administración/Keycloak, exponer los 3 endpoints internos faltantes (`/internos/personas/{personaId}/contacto`, `/internos/postulantes/buscar`, `/internos/periodos/{codigo}/en-uso`), integrar la autorización dinámica (`IAutorizacion`) con proyección socioeconómica (`VerDatosSocioeconomicos`, CA-77.3) y 2FA, y habilitar multidestino `EVENTOS_DESTINOS` + publicación de `RegistroDeBitacora` hacia Reportería.

## What Changes

- **Seguridad JWT (`ValidIssuers` y audiencia):** aceptar emisor interno (`KEYCLOAK_AUTHORITY`) + emisor público (`POSTULACIONES_KEYCLOAK_ISSUER`) en `ValidIssuers`, cambiar audiencia por defecto a `postulaciones-api`, reconocer rol `"Coordinador"` junto a `"Coordinador de programa"` en `ContextoDeUsuarioMiddleware` y `LecturaDeCiclos`, y añadir las políticas `PersonalConSegundoFactor` y `BusquedaDePostulantes`.
- **Emisión de `identificacion` (§4.1):** agregar `Identificacion` normalizada (`"V-12345678"`) a `PerfilDePostulanteRegistrado` y `PerfilDePostulanteActualizado` sin exponer datos socioeconómicos ni de contacto.
- **Contacto de persona (Tarea `2.2`, §3.1):** `GET /internos/personas/{personaId}/contacto` (`ServicioInterno`) devolviendo `{ personaId, cuentaId, nombre, correo, telefono }` con `nombre` resuelto desde Área 7 (`503` si Área 7 no responde, sin datos socioeconómicos ni dirección).
- **Búsqueda para conflicto de interés (Tarea `6.5`, HU-79, §8.2):** `GET /internos/postulantes/buscar?termino=&programaId=` (`ServicioInterno` o personal con 2FA + permiso `DeclararConflictoDeInteres` y alcance del programa), máximo 20 resultados `{ personaId, postulacionId, nombre, identificacion, programaId, nombrePrograma }` sin datos sensibles (RD-25).
- **Uso de periodo académico (Tarea `6.3`, CA-78.6, §8.1):** `GET /internos/periodos/{codigo}/en-uso` (`ServicioInterno`) validando formato `AAAA-N` y consultando ciclos/postulaciones ligadas al periodo.
- **Autorización dinámica y proyección CA-77.3 (Tareas `4.1` y `4.2`):** puerto `IAutorizacion` (`AutorizacionHttp` sin caché contra `AREA7_AUTORIZACION_URL`, `AutorizacionSimulada` en `Testing`/`Development` con adaptadores simulados, `AutorizacionNoDisponible` fail-closed `503`), aplicado a `GET /postulantes/{id}` (CA-77.3: solo incluye `ingresoFamiliar`/`integrantes` con permiso `VerDatosSocioeconomicos` y alcance), `PublicarCiclo`/`ModificarCiclo` (`PublicarConvocatorias`), `VerificarDocumentos` (`VerificarPostulaciones`), `AnularResultado` (`AnularResultadoNoElegible`) y `BuscarPostulantesParaConflicto` (`DeclararConflictoDeInteres`).
- **Bitácora consolidada y multidestino (Tarea `4.3`, §10):** `PublicadorDeIntegracionHttp` multi-destino (`EVENTOS_DESTINOS` + respaldo `POSTULACIONES_EVENTOS_DESTINO_URL`), emitiendo además `RegistroDeBitacora` en sobre común con `eventoId` determinista y datos saneados al entregar a Reportería (sin duplicar filas en `postulaciones.outbox`); actualizar servicio `postulacion` en `docker-compose.yml` y variables vacías en `.env.example` (0 secretos).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `postulaciones`: emisión de `identificacion` normalizada en eventos de perfil y 3 endpoints internos (`/contacto`, `/buscar`, `/en-uso`).
- `control-de-acceso`: `ValidIssuers` interno + público, audiencia `postulaciones-api`, autorización dinámica `IAutorizacion` y proyección CA-77.3 en `GET /postulantes/{id}`.
- `bitacora-de-auditoria`: multidestino `EVENTOS_DESTINOS` y publicación de `RegistroDeBitacora` determinista y saneado desde Postulaciones hacia Reportería.

## Impact

- `src/Postulaciones/**`: Domain, Application, Infrastructure, Api y pruebas con `xUnit + NSubstitute + FluentAssertions` (sin `Moq`; **no requiere migración EF Core**).
- `docker-compose.yml`: solo bloque `postulacion`.
- `.env.example`: solo variables vacías `POSTULACIONES_ADMINISTRACION_CLIENT_ID=` y `POSTULACIONES_ADMINISTRACION_CLIENT_SECRET=` (0 secretos).
- **Fuera de alcance:** `src/Evaluacion`, `src/Programas`, `src/Desembolsos`, `src/GestionDeBecas`, `src/Comunicaciones`, `src/Reporteria`, `src/Administracion`.
