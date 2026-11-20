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
| D-07 | Estado del ciclo derivado por el planificador y persistido. | Eventos y bitácora de apertura/cierre. |
| D-08 | Subsanación reabierta con fecha propia por postulación. | HU-11 FA-1. |
| D-09 | El conflicto de interés es un puerto externo. | RN-02, RF-39 (otra área). |
| D-10 | El historial de becas se consulta por puerto, sin copia local. | Evita duplicar propiedad. |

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
4. ¿Cuál es el máximo de tamaño de archivo por defecto?
5. ¿Se permite editar el cupo de un ciclo Programado si el cupo disponible del programa disminuyó?
