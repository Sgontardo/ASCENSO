# 07 · Agregados `TipoDeUsuario` y `CatalogoDeIncompatibilidades`

**BC:** Identidad y Acceso · **RF:** RF-37 · **HU:** HU-76 (RD-24)
**Propósito:** que la Dirección defina qué puede hacer cada tipo de personal, sin que ningún tipo combine permisos que el negocio prohíbe.

## 1. Agregado `TipoDeUsuario`

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `TipoDeUsuarioId` | |
| `Nombre` | texto único | |
| `EsBase` | bool | Coordinador de programa, Miembro del comité evaluador, Administrador financiero, Dirección |
| `RequiereSegundoFactor` | bool | **true** para todo tipo interno (RN-12); no editable |
| `Permisos` | conjunto de `Permiso` | Tomados de la lista fija |

**Comportamiento:** `Crear(nombre, permisos, catalogo)`, `CambiarPermisos(permisos, catalogo)` → `PermisosDeTipoCambiados` (lista anterior y nueva), `PuedeEliminarse(usuariosActivos)`.

**Invariantes:**

- **I-T1** Ningún tipo combina permisos incompatibles del `CatalogoDeIncompatibilidades`. (RD-24, CA-76.2)
- **I-T2** El tipo Dirección siempre tiene `GestionarUsuarios` y `GestionarTiposDeUsuario`. (HU-76 FA-4, CA-76.4)
- **I-T3** Un tipo con usuarios activos no se elimina. (CA-76.3)
- **I-T4** Un cambio de permisos aplica a todos los usuarios del tipo desde su siguiente operación. (CA-76.1)
- **I-T5** Postulante y Becario no son tipos editables. (HU-76 FA-5)

## 2. Lista fija de permisos (`Permiso`)

Los permisos de las Áreas 6 y 7 son definitivos. Los de las Áreas 1–5 son una **propuesta** que cada dueño de área debe confirmar (ver D-A7-08 en [19](19-decisiones-y-supuestos.md)).

| Grupo | Permiso | Base que lo tiene |
|---|---|---|
| Área 1 | `VerificarPostulaciones`, `AnularResultadoNoElegible`, `PublicarConvocatorias` | Coordinador |
| Área 2 | `ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite` | Coordinador |
| Área 2 | `EvaluarPostulaciones` | Miembro del comité |
| Área 3 | `RegistrarProgramas`, `AprobarProgramas`, `RegistrarDonantesYAportes`, `RegistrarConvenios` | Dirección |
| Área 3 | `ConfigurarProgramas`, `EmitirOfertas`, `RevisarCompromisos` | Coordinador |
| Área 4 | `ProgramarDesembolsos`, `ConfirmarDesembolsos`, `RegistrarIncidenciasDeDesembolso`, `ModificarDatosDePago` | Administrador financiero |
| Área 4 | `SuspenderBecas`, `RevocarBecas` | Coordinador |
| Área 5 | `EvaluarPermanencia`, `EvaluarRenovaciones`, `EvaluarPausas` | Coordinador |
| Área 6 | `ResponderConsultas` | Coordinador, Administrador financiero (solo derivadas) |
| Área 6 | `ConfigurarComunicacionesDelPrograma` | Coordinador, Dirección |
| Área 6 | `GenerarReporteDeImpacto`, `VerConsolidadoInstitucional` | Dirección |
| Área 6 | `ConsultarBitacora` | Dirección, Coordinador (con su alcance) |
| Área 6 | `ExportarParaAuditoria` | Administrador financiero, Dirección |
| Área 6 | `ExportarReportes` | Administrador financiero, Dirección |
| Área 7 | `GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario` | Dirección |
| Área 7 | `VerPanelDeIndicadores` | Dirección |
| Área 7 | `VerDatosSocioeconomicos` | Coordinador, Miembro del comité (solo asignadas) |
| Área 7 | `DeclararConflictoDeInteres` | Coordinador, Dirección |

## 3. Agregado `CatalogoDeIncompatibilidades` (RD-24)

Configuración con pares de permisos que no pueden convivir en un tipo. Valores iniciales:

| Permiso A | Permiso B | Fuente |
|---|---|---|
| `ConfigurarRubrica` | `ProgramarDesembolsos` | RF-37 ("finanzas no modifica rúbricas"), RD-24 |
| `ConfigurarRubrica` | `ConfirmarDesembolsos` | RF-37, RD-24 |
| `EvaluarPostulaciones` | `EmitirRanking` | HU-76 FA-1 (quien puntúa no consolida) |

Invariante: un par no puede repetirse ni ser de un permiso consigo mismo. Cambiarlo es una acción de Dirección registrada en la bitácora.
⚠️ La HU-76 FA-1 también menciona "registrar desembolsos + confirmar desembolsos", pero el Administrador financiero base hace ambas cosas (HU-42 y HU-43). Ver decisión D-A7-04 en [19](19-decisiones-y-supuestos.md).
