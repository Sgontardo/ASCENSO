# Design: HU-01 Registrar el perfil de postulante

## Context

Ver `proposal.md` (Why) y `specs/postulaciones/spec.md` (requisitos). Es la primera HU del Área 1: además del perfil, crea el microservicio `Ascenso.Postulaciones` y fija las decisiones técnicas que reutilizan las HU-02 a HU-13.

Modelo de referencia:
- `docs/ddd/area-1/06-agregado-postulante.md` (agregado `Postulante`, invariantes de identificación única y de perfil completo).
- `11-value-objects.md` (`Identificacion`, `DatosDeContacto`, `DatosSocioeconomicos`, `CondicionAcademica`), `12-servicios-fabricas-y-repositorios.md` (`IRepositorioDePostulantes`, puertos `ConvenioPort` y `PeriodoAcademicoPort`), `13-eventos-de-dominio.md` y `17-arquitectura-hexagonal-y-antipatrones.md`.
- Implementación de referencia del repositorio: `src/Evaluacion` (Área 2) y sus decisiones D-A2-01 a D-A2-10. El Área 1 sigue el mismo estilo para que el equipo trabaje igual en todos los servicios.

## Goals / Non-Goals

**Goals:**
- Microservicio `Ascenso.Postulaciones` con Dominio, Aplicación, Infraestructura y Api, sus proyectos de prueba y pruebas de arquitectura.
- Agregado `Postulante` con registro, actualización, identificación única y confidencialidad de los datos socioeconómicos.
- Puertos hacia el Área 3 (convenios) y el Área 7 (calendario), con adaptadores HTTP y simulados para desarrollo.
- Decisiones transversales D-A1-01 a D-A1-10 documentadas en `docs/ddd/area-1/18-decisiones-y-supuestos.md`.

**Non-Goals:**
- Crear la cuenta, verificar el correo o asignar roles (Área 7, HU-73).
- Verificar la condición académica: se declara aquí y la respalda un documento obligatorio de la convocatoria que revisa el Coordinador (HU-08).
- La copia del perfil en la postulación (se toma al enviar, HU-05).

## Decisions

### D-A1 Decisiones transversales del Área 1

| ID | Decisión |
|---|---|
| D-A1-01 | Un microservicio `Ascenso.Postulaciones` para todo el contexto Postulaciones, en `src/Postulaciones/Ascenso.Postulaciones.sln`, con la misma estructura de `src/Evaluacion` (Domain, Application, Infrastructure, Api; Domain.Tests, Application.Tests, Integration.Tests con Testcontainers, ArchitectureTests con NetArchTest). |
| D-A1-02 | CQRS con MediatR: `IComando<T>` e `IConsulta<T>` devuelven `Result<T>`. Comportamientos en orden: RegistroTecnico → AlcanceDelPrograma → Validacion (FluentValidation) → Transaccion. Las consultas no pasan por Transaccion. |
| D-A1-03 | Errores con código estable (`Perfil.IdentificacionDuplicada`, `Ciclo.FechasIncoherentes`, `Postulacion.FueraDeVentana`, `Documento.FormatoNoPermitido`…). `ResultadoHttp` traduce: 400 validación, 401 sin token, 403 acceso denegado, 404 no encontrado, 409 concurrencia, 422 regla de negocio. |
| D-A1-04 | PostgreSQL con EF Core, esquema `postulaciones`. Concurrencia optimista con `xmin` en todos los agregados; bloqueo pesimista `SELECT … FOR UPDATE` sobre la postulación cuando un comando del usuario compite con un proceso programado (envío, retiro, cierre, completitud). Índices únicos para las invariantes entre agregados (identificación, una postulación vigente por ciclo). |
| D-A1-05 | Bitácora local `bitacora` de solo inserción (trigger que impide UPDATE y DELETE), escrita en la misma transacción que el cambio mediante `IUnidadDeTrabajo`. Outbox transaccional con el sobre común de eventos (`eventoId`, `nombre`, `version`, `ocurridoEn`, `actor`, `programaId`, `personaId`, `datos`); los datos nunca llevan ingreso, composición familiar ni archivos. Despachador del outbox con Hangfire; consumidores idempotentes con `eventos_procesados`. |
| D-A1-06 | Autenticación con JWT de Keycloak. Políticas: `Postulante` (rol Postulante y `email_verified`), `CoordinadorDelPrograma` (rol Coordinador de programa, `amr` con `otp` y alcance sobre el programa del recurso) y `ServicioInterno` (token de cliente de otra área). `ClaimsDeAscenso` centraliza la lectura de claims. |
| D-A1-07 | Puertos de salida (ACL) hacia otras áreas con adaptador HTTP y adaptador simulado solo en `Development` y en pruebas; las URL van en `.env.example` (`AREA3_PROGRAMAS_URL`, `AREA7_CALENDARIO_URL`, `AREA5_BECAS_URL`…). Si el otro servicio no responde, el caso de uso falla cerrado con 503 y no guarda nada. |
| D-A1-08 | Reloj único `IReloj` (UTC, recortado a microsegundos). Toda ventana (apertura, cierre, subsanación) se evalúa con la hora del servidor; nunca con la del dispositivo. |
| D-A1-09 | Procesos programados con Hangfire (apertura y cierre de ciclos, completitud) que solo invocan casos de uso; una transacción por postulación e idempotencia por estado. |
| D-A1-10 | Datos de otras áreas que se consultan con frecuencia y cambian por eventos (ranking emitido, conflictos de interés, resultado de la oferta) se guardan como proyecciones locales de solo lectura alimentadas por eventos, nunca como copia editable. |

**Patrones:** Hexagonal (puertos y adaptadores), CQRS, Unit of Work, Transactional Outbox, Anti-Corruption Layer.

### 1. Agregado `Postulante`

- Identidad `PostulanteId` (Guid) y `CuentaId` (el `sub` del JWT), con índice único por cuenta (RD-101).
- Value objects que se validan al nacer y devuelven `Result`:
  - `Identificacion { Tipo (V, E, P), Numero }`, normalizada (RD-102).
  - `DatosDeContacto { Correo, Telefono, Direccion }`.
  - `DatosAcademicos { UniversidadId, CarreraId, PeriodoAcademico, CondicionAcademica }`.
  - `DatosSocioeconomicos { IngresoFamiliar (decimal ≥ 0), Integrantes (≥ 1) }`.
- Fábrica `Postulante.Registrar(cuenta, datos, ahora)` y método `Actualizar(datos, ahora)`, que devuelve la lista de campos cambiados y no emite evento si está vacía (RD-104).
- Eventos de dominio `PerfilDePostulanteRegistrado(postulanteId)` y `PerfilDePostulanteActualizado(postulanteId, campos)`.

**Patrones:** Aggregate, Value Object, Factory Method.
**Alternativa descartada:** guardar el perfil en el servicio de identidad (Área 7). Se descarta porque el perfil es del negocio de postulaciones y necesita sus propias invariantes y su copia al enviar.

### 2. Elegibilidad de universidad y carrera

- Puerto `IConvenios` (Área 3): `UniversidadesConConvenioVigente()` y `CarrerasElegibles(universidadId)`.
- Servicio de dominio `ValidadorDeElegibilidadAcademica` usado por los comandos de registro y actualización (RD-105).
- Puerto `ICalendarioAcademico` (Área 7, HU-78): `PeriodoActual()`. El periodo del perfil lo propone el sistema y no se edita a mano.

### 3. Identificación única y concurrencia

- Índice único `ux_postulantes_identificacion (tipo, numero_normalizado)`; el repositorio traduce la violación del índice a `Perfil.IdentificacionDuplicada`, así dos registros simultáneos no pasan ambos (CA-01.4).
- El mensaje de error no incluye datos del perfil existente (FA-3).
- El repositorio entrega el agregado **con seguimiento** y `Actualizar` reutiliza esa instancia de la unidad de trabajo: el `xmin` original llega al `UPDATE` y un cambio concurrente entre la lectura y el guardado se traduce en `409` (D-A1-04).

### 4. Confidencialidad (RD-103)

- La consulta `ObtenerPerfil(postulanteId)` devuelve `PerfilDto` con `DatosSocioeconomicos` nulos salvo que el solicitante sea el dueño o el Coordinador responsable de un programa con una postulación enviada del postulante.
- El comité evaluador no consulta el perfil: recibe los datos en el expediente de la postulación En evaluación (HU-10).
- Columnas de ingreso y composición familiar cifradas en reposo (pgcrypto o cifrado de columna de EF Core); los registros de log no las incluyen.

### 5. Endpoints

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /universidades` | `Postulante` | 200 lista de universidades con convenio Vigente |
| `GET /universidades/{id}/carreras` | `Postulante` | 200, 404 |
| `GET /perfil` | `Postulante` | 200 perfil propio, 404 si no tiene |
| `POST /perfil` | `Postulante` | 201, 400 campos faltantes o inválidos, 409 cuenta con perfil, 422 identificación duplicada o universidad/carrera no elegible, 503 Área 3 no disponible |
| `PUT /perfil` | `Postulante` | 200, 400, 409 concurrencia, 422 |
| `GET /postulantes/{id}` | `CoordinadorDelPrograma` | 200 sin o con datos socioeconómicos según RD-103, 404 |

Las rutas son relativas a la base de `Ascenso.Postulaciones`. La respuesta 400 lista todos los campos con error para que el formulario los señale y conserve lo escrito (FA-1).

## Risks / Trade-offs

- [El Área 3 todavía no publica la API de convenios] → Mitigación: adaptador simulado en desarrollo y contrato acordado en `03-bounded-context-y-context-map.md`.
- [Un convenio vence después de registrado el perfil] → Mitigación: el perfil sigue existiendo; la elegibilidad se vuelve a comprobar al postular (HU-04 y HU-05).
- [Datos socioeconómicos expuestos por error en logs o eventos] → Mitigación: `DatosSocioeconomicos` no se serializa en eventos ni logs; prueba de arquitectura que lo verifica.

## Migration Plan

- Migración inicial del esquema `postulaciones`: tablas `postulantes`, `bitacora` (con trigger de solo inserción), `outbox` y `eventos_procesados`.
- Sin datos previos que migrar.

## Open Questions

- Si el número de identificación de extranjeros (E) y pasaportes (P) admite letras; se asume que sí para P.
- Si el periodo académico del perfil debe actualizarse solo al cambiar el periodo actual (`PeriodoActualCambiado`, HU-78) o lo actualiza el postulante.
