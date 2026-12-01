# 12 – Servicios, fábricas y repositorios

## Servicios de dominio
| Servicio | Responsabilidad |
|---|---|
| `PoliticaDobleBeneficio` | Reglas A y B (HU-02). |
| `PoliticaCompletitudDocumental` | Completitud al vencer la subsanación (HU-10). |
| `PoliticaVentanaSinSuperposicion` | Evita ciclos solapados del mismo programa (HU-03). |
| `ValidadorArchivo` | Formato y tamaño (RD-01). |
| `PoliticaAnulacionNoElegible` | Justificación, ranking no emitido, destino válido. |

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
| `ConflictoInteresPort` | Conflicto declarado del coordinador con un postulante. |
| `RankingPort` | ¿Ranking del ciclo emitido? |
| `RelojPort` | Hora del servidor. |
| `PublicadorEventos` | Outbox hacia notificaciones y bitácora. |
