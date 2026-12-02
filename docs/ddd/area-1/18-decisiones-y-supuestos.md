# 18 – Decisiones y supuestos

## Decisiones
| ID | Decisión | Razón |
|---|---|---|
| D-01 | «En preparación» y «Sin efecto» son etapas internas, no estados PRD. | HU-05 y HU-07; RN-26 usa los 7 estados. |
| D-02 | La verificación de RF-04 es **completitud documental** al vencer la subsanación; promedio e ingreso solo se publican. | HU-03 (nota) y HU-10. |
| D-03 | Recibida se asigna al enviar; En verificación, al cerrar el ciclo. | HU-05, HU-07. |
| D-04 | No existe agregado de verificación separado; es un proceso con política pura. | HU-10. |
| D-05 | Los documentos forman parte del agregado `Postulacion`. | Consistencia entre estados y documentos. |
| D-06 | Las versiones de documento nunca se borran. | HU-06 FA-3, HU-09. |
| D-07 | El planificador persiste el estado del ciclo. La admisión de envíos se decide por la ventana y el reloj del servidor. | El planificador registra apertura y cierre en bitácora. Un retraso del trabajo no altera las horas de admisión. |
| D-08 | Subsanación reabierta con fecha propia por postulación. | HU-11 FA-1. |
| D-09 | El conflicto de interés es un puerto externo. | RN-02, RF-39 (otra área). |
| D-10 | El historial de becas se consulta por puerto, sin copia local. | Evita duplicar propiedad. |

## Decisiones técnicas transversales (D-A1-01 a D-A1-10)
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

## Reglas de dominio de perfil (RD-101 a RD-105)
| ID | Regla |
|---|---|
| RD-101 | Un perfil por cuenta (`CuentaId` = `sub` del JWT); solo cuentas con correo verificado pueden registrar o actualizar perfil. |
| RD-102 | Identificación única normalizada: tipo (`V`, `E`, `P`) y número en mayúsculas sin puntos, guiones ni espacios. |
| RD-103 | Confidencialidad de datos socioeconómicos: visibles solo para el propio postulante, el Coordinador responsable de un programa con postulación enviada y el comité evaluador en expediente En evaluación. |
| RD-104 | Al actualizar perfil, `PerfilDePostulanteActualizado` registra quién, cuándo y nombres de campos cambiados sin valores socioeconómicos; si no hay cambios, no emite evento. |
| RD-105 | El servidor valida en cada registro/actualización que la universidad tenga convenio Vigente y la carrera sea elegible en ese convenio. |

## Cambios respecto a la versión 1
- La verificación automática de promedio, ingreso y matrícula se reemplazó por completitud documental; el agregado `VerificacionElegibilidad` se eliminó.
- «Recibida» pasa a ser el estado tras el envío; se añade la etapa en preparación.
- El paso a En verificación ocurre al cierre del ciclo, no al enviar.
- El rechazo de documentos pasa a ser parte de la verificación del coordinador, con documentos Cargado/Aprobado/Rechazado y versiones.
- Se añaden el snapshot del perfil, la unicidad de identificación, el número de postulación, los estados del ciclo, la herencia desde el programa, la no superposición de ventanas, las Reglas A y B del doble beneficio, la anulación con reapertura, la consulta de estado y el retiro con sus reglas de concurrencia.
- El agregado Convocatoria pasa a llamarse `CicloPostulacion`.

## Supuestos
- Un coordinador responsable por programa en el momento de verificar.
- El máximo de tamaño de archivo es configuración global.
- El motivo de retiro es opcional.
- Una postulación en preparación se puede continuar mientras el ciclo esté Abierto.

## Puntos abiertos
1. RF-04 del PRD menciona reglas básicas; las HU lo limitan a documentos. ¿Se confirma con el cliente?
2. HU-05 FA-7 permite reemplazar documentos estando Recibida con ciclo Abierto; el PRD solo habla de reemplazo tras rechazo. ¿Se mantiene?
3. ¿Quién sustituye al coordinador cuando tiene conflicto de interés (HU-08 FA-4)?
4. HU-06 usa 5 MB por defecto, configurable con `POSTULACIONES_ARCHIVO_MAX_MB`. Queda por confirmar el valor operativo con la Fundación.
5. ¿Se permite editar el cupo de un ciclo Programado si el cupo disponible del programa disminuyó?
