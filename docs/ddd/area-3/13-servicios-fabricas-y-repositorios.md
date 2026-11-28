# 13 · Servicios de dominio, fábricas y repositorios

## Servicios de dominio

*Lógica sin dueño. Reciben los agregados o datos ya cargados; no usan repositorios ni base de datos.*

| Servicio | Responsabilidad | Recibe | Devuelve |
|---|---|---|---|
| `CalculadoraDeMontoDeOferta` | Monto del primer periodo según la cobertura y el costo de matrícula de referencia del periodo (HU-34 paso 3). Si la cobertura es total o parcial y no hay costo, no calcula (HU-31 FA-3). | `Cobertura`, `CostoDeMatriculaDeReferencia?` | `Result<MontoDeOferta>` (`Costo.FaltanteParaElPeriodo`) |
| `ServicioDeNoDobleBeneficio` | Reglas A (beca vigente en el mismo periodo y programa sin acumulación) y B (cobertura completa vigente + destino de cobertura completa), igual que HU-02 del Área 1. | becas vigentes del postulante (`BecaVigenteResumen[]`), programa destino (cobertura, acumulación), periodo | `VerificacionDeDobleBeneficio` |
| `VerificadorDeCompletitud` | Reglas de completitud de la configuración (HU-27 paso 8), aplicadas como Specification compuesta: `TieneUniversidadesConCarreras`, `TieneCondiciones`, `TieneUnaCondicionBase`, `CondicionesValidas`, `RenovacionCompleta`, `PlazosValidos`, `CompromisoCoherente` (cada una implementa `IReglaDeCompletitud` y devuelve todos sus faltantes). | `ConfiguracionDelPrograma`, `exigeCompromiso` | `ResultadoDeCompletitud` |
| `PoliticaDeVisibilidadDelHistorial` *(HU-39, implementado)* | HU-39 FA-2 y FA-3: el Coordinador ve detalle completo de sus programas y, de otros, solo programa, periodo, estado y cobertura; nadie ve datos socioeconómicos; el comité no ve nada. | usuario (tipo, programas a cargo), filas del historial | filas filtradas |

Ejemplo, el cálculo del monto (comprobable con CA-34.1, CA-31.3 y CA-31.5):

```csharp
public sealed class CalculadoraDeMontoDeOferta
{
    public Result<MontoDeOferta> Calcular(Cobertura cobertura, CostoDeMatriculaDeReferencia? costo)
    {
        if (cobertura is CoberturaMontoFijo fijo)
            return MontoDeOferta.SinCosto(fijo.Monto);                       // no depende de la universidad

        if (costo is null)
            return Result.Failure<MontoDeOferta>(CostoErrors.FaltanteParaElPeriodo); // HU-31 FA-3 → alerta a la Dirección

        return MontoDeOferta.Con(cobertura.CalcularMonto(costo.Monto), costo); // parcial 50 % de 1.200 → 600
    }
}
```

## Fábricas

| Fábrica | Qué garantiza |
|---|---|
| `ProgramaDeBeca.Registrar` *(HU-26)* | Nace En configuración, con cobertura válida y al menos un aporte > 0; levanta `ProgramaDeBecaRegistrado`. |
| `ConfiguracionDelPrograma.Crear` | Arma la configuración **sin** exigir completitud (guardar sin enviar, HU-27 FA-1); valida solo el formato de cada pieza. |
| `Donante.Registrar` | Nace Activo con identificación válida para su tipo. |
| `UniversidadAliada.Registrar` | Nace con convenio (Vigente o futuro), al menos una carrera y su costo. |
| `OfertaDeBeca.Emitir` | No existe sin `CartaDeOtorgamiento` ni `ReservaId` (todo o nada). |
| `CompromisoDelBecario.Requerir` | Solo si el programa exige compromiso; nace Pendiente con fecha límite = aceptación + días configurados. |
| `Becario.Habilitar` | Solo desde una oferta Aceptada. |
| `IdentificacionFiscal.Para(tipo, texto)` | Elige la estrategia (RIF o cédula) según el tipo de donante. |

## Repositorios

*Uno por agregado. Métodos con nombres del negocio; nunca `IQueryable`.* Las interfaces viven en `Domain` (o `Application/Abstractions`, como en la HU-26); las implementaciones, en `Infrastructure` con EF Core.

| Repositorio | Métodos |
|---|---|
| `IProgramaRepository` *(HU-26, ampliado)* | `AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerParaReservarAsync` (**`SELECT … FOR UPDATE`**, HU-33), `ExisteNombreAsync(periodo, nombre)` |
| `IDonanteRepository` | `AgregarAsync`, `ObtenerPorIdAsync`, `ExisteIdentificacionAsync`, `ObtenerPorIdentificacionAsync` (FA-1: ofrecer el existente) |
| `IUniversidadAliadaRepository` *(HU-30)* | `AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerPorIdentificacionAsync(normalizada)` (FA-1: ofrecer la existente), `BuscarAsync(texto)`, `ObtenerIdsConConvenioVencidoAsync(hoy)` |
| `IOfertaRepository` | `AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerEmitidasVencidasAsync(ahora, lote)`, `ExisteActivaParaPostulacionAsync` |
| `ICompromisoRepository` | `AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerPorBecaAsync`, `ObtenerVencidosSinAlertaAsync(ahora)` |
| `IBecarioRepository` | `AgregarAsync`, `ObtenerPorPostulanteAsync` |

## Puertos de salida (ACL)

| Puerto | Hacia | Para qué |
|---|---|---|
| `IPeriodoAcademicoReader` *(HU-26)* | Área 7 (calendario académico) | Existencia del periodo. |
| `IUsuarioReader` *(HU-26)* | Área 7 | Que el Coordinador asignado tenga ese tipo de usuario. |
| `IDonanteReader` *(HU-26)* | Este contexto | Donantes activos e inactivos al registrar aportes. |
| `IUniversidadesElegiblesReader` *(HU-30, real)* | Este contexto | Universidades disponibles hoy con sus carreras activas (CA-27.2, CA-27.3); también alimenta las rutas de convenios del Área 1. |
| `IProgramasQueUsanUniversidad` *(HU-30)* | Este contexto | Programas cuya configuración incluye la universidad (aviso al vencer el convenio). |
| `IServicioOtp` *(HU-30)* | Área 7 (simulado en desarrollo) | Emitir y validar el código de un solo uso ligado a la huella de la operación (RN-11). |
| `ICompensaciones` *(HU-30)* | Aplicación | Deshacer efectos fuera de la base (documento ya guardado) si la transacción se revierte. |
| `IPostulacionesSeleccionadasReader` *(HU-34, implementado: tabla `postulaciones_seleccionadas`)* | Área 2 (bandeja por eventos) + Área 1 | Postulación En evaluación, dentro del corte o propuesta desde la lista de espera, sin discrepancia (precondición HU-34, CA-34.3, CA-34.4). |
| `IBecasVigentesReader` | Modelo de lectura del historial | Becas vigentes del postulante para el no doble beneficio. |
| `IConsultaEstadoBeca` *(HU-37, implementado: réplica `estados_de_beca` con los eventos de beca del Área 5)* | Área 5 | Que la beca siga Otorgada antes de aprobar el compromiso (HU-38 FA-3). |
| `IConflictosDeInteres` *(HU-38, implementado)* | Área 7 (HU-79) | Conflicto declarado entre el Coordinador y el becario (RN-02): réplica `conflictos_de_interes` alimentada por `ConflictoDeInteresDeclarado`. |
| `IUsoDeCostosDeMatricula` | Este contexto + Áreas 4 y 5 | Si un costo ya se usó en algún cálculo (CA-31.4). |
| `ICiclosDelPrograma` | Área 1 | Si el programa tiene un ciclo Abierto (HU-27 FA-6). |
| `IConflictoDeInteresPort` | Área 7 | Que el Coordinador no tenga conflicto declarado con el becario (precondición HU-38). |
| `IGeneradorDeCartaDeOtorgamiento` | Infraestructura (PDF) | Carta con todos los datos de CA-34.2. |
| `IAlmacenDeDocumentos` | Firebase | Guardar y borrar cartas, convenios y compromisos (RN-13). |
| `IDirectorioDeUsuarios` | Área 7 (Keycloak) | Asignar el rol fijo Becario/a. |
| `INotificador` *(HU-26; HU-27 agrega `NotificarDireccionAsync`)* | Área 6 por outbox | Notificaciones con reintento. |
| `IBitacora` *(HU-26)* | Bitácora del servicio | Escritura de solo inserción en la misma transacción. |
| `IReloj`, `IUsuarioActual`, `IUnitOfWork` *(HU-26)* | Infraestructura | Hora del servidor, actor y 2FA, transacción. |

Los adaptadores simulados de otras áreas se registran solo en `Development` y en pruebas (D-A2-08 del Área 2, adoptada aquí).
