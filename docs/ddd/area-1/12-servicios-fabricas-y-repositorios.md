# 12 – Servicios, fábricas y repositorios

En HU-06, `ValidadorArchivo` comprueba firma, extensión, MIME y tamaño. El límite inicial es 5 MB. `IAlmacenDeArchivos` abstrae la subida, descarga firmada y limpieza. PostgreSQL registra la ruta antes de subir a Firebase y conserva esa reserva hasta confirmar la versión. Hangfire limpia las rutas que siguen sin referencia pasadas 24 horas.

## Servicios de dominio
| Servicio | Responsabilidad |
|---|---|
| `PoliticaDobleBeneficio` | Reglas A y B (HU-02). |
| `PoliticaCompletitudDocumental` | Completitud al vencer la subsanación (HU-10). |
| `PoliticaVentanaSinSuperposicion` | Evita ciclos solapados del mismo programa (HU-03). |
| `ValidadorArchivo` | Formato y tamaño (RD-01). |
| `PoliticaAnulacionNoElegible` | Justificación, ranking no emitido, destino válido. |
| `PoliticaDeProximaAccion` | RD-135. Usa el estado, el plazo vigente y las reglas de carga para indicar qué documentos faltan o deben reemplazarse. En Otorgada, indica responder la oferta. |

## Servicios de aplicación (procesos)
`CerrarCicloYPasarAVerificacion`, `VencerSubsanacion`, `AbrirCiclosProgramados`.

## Fábricas
| Fábrica | Crea | Valida |
|---|---|---|
| `PostulanteFactory` | `Postulante` | Campos, convenio vigente, carrera, identificación única. |
| `CicloPostulacionFactory` | `CicloPostulacion` | Programa Vigente, fechas, cupo, documentos, solapamiento. |
| `PostulacionFactory` | `Postulacion` en preparación | Ciclo Abierto, perfil, elegibilidad de carrera, doble beneficio, RD-02. |

## Repositorios
| Repositorio | Métodos |
|---|---|
| `PostulanteRepository` | `guardar`, `porId`, `porCuenta`, `existeIdentificacion` |
| `CicloPostulacionRepository` | `guardar`, `porId`, `abiertos`, `programados`, `porProgramaSolapados(ventana)`, `paraAbrir(ahora)`, `paraCerrar(ahora)`, `conSubsanacionVencida(ahora)` |
| `PostulacionRepository` | `guardar`, `porId`, `porPostulanteYCiclo`, `delCiclo(estado)`, `delPostulante` |

## Puertos de salida
| Puerto | Uso |
|---|---|
| `AlmacenArchivos` | Firebase (RN-13): guardar, leer, conservar versiones. |
| `ProgramaPort` | Estado Vigente, cupo disponible, cobertura, acumulación, universidades y carreras, coordinador responsable. |
| `ConvenioPort` | Universidades con convenio vigente y carreras elegibles. |
| `BecasVigentesPort` | Becas vigentes por identificación. |
| `PeriodoAcademicoPort` | Período actual y registrado. |
| `IConflictosDeInteres` | Proyección local de `ConflictoDeInteresDeclarado`. Se actualiza por eventos idempotentes y se consulta en la bandeja, el expediente, la descarga del coordinador y la transacción de revisión. |
| `IRankingEmitido` | Consulta el estado definitivo en Evaluación cuando la proyección `rankings_emitidos` aún carece de confirmación. |
| `IEmisionDeRanking` | Serializa la reserva de emisión y la anulación en el ciclo, y registra `RankingEmitido` de forma idempotente. |
| `RelojPort` | Hora del servidor. |
| `PublicadorEventos` | Outbox hacia notificaciones y bitácora. |
