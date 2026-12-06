# 08 · Value Objects

Inmutables, con igualdad por atributos y validación en el constructor. En EF Core se mapean con `OwnsOne` / conversores de valor.

## Contratos de valores entre servicios

- `Dinero`, `PeriodoAcademico`: compatibles con las definiciones del contrato de Desembolsos.
- `ComprobanteOtp`: en `Ascenso.Desembolsos` tiene `Operacion`, `ActorId`, `Huella`, `ValidadoEn` y `Exigir(operacion, actorId, huella)`; se usa aquí con esa misma firma en `Beca.Revocar`.
- `ContextoDeDecision`: `ActorId`, `Rol`, `Instante`, `Justificacion` (propio de este dominio hasta que Área 4 lo incorpore si lo requiere).

## Propios del Área 5

| VO | Atributos y reglas |
|---|---|
| `BecaId`, `BecarioId`, `ProgramaId`, `SeguimientoId`, `UniversidadId` | Ids tipados (envuelven `Guid`). |
| `EstadoBeca` | `Otorgada`, `Activa`, `Suspendida`, `Renovada`, `Concluida`, `Revocada`; `EsActivo` (no final); `PuedePasarA(otro)` implementa la tabla de [06](06-agregado-beca.md). |
| `EstadoSuspension`, `EstadoRenovacion`, `EstadoSolicitudDePausa`, `EstadoReporte` | Enumeraciones con `PuedePasarA`. |
| `TipoDeSuspension` | `PorIncumplimientoORevision` \| `PausaSolicitada`. |
| `FechaDeRevision` | Fecha futura o `Indefinida`; nunca ambas vacías. |
| `CausaDeRevocacion` | Retiro de la universidad, información falsa, incumplimiento grave, compromiso no entregado, otra. |
| `CausaDeConclusion` | Sin solicitud de renovación, renovación rechazada, duración cumplida. |
| `Promedio` | Valor y `EscalaDeNotas` (mínimo, máximo). Valida rango; `NormalizarA20()` conserva la proporción (8,4/10 → 16,8/20). |
| `EstadoDeMatricula` | `Inscrito` \| `NoInscrito` \| `Retirado`. |
| `OrigenDelReporte` | `Becario` \| `Universidad`. |
| `ValorDeCondicion` | Numérico, booleano, archivo o texto, según el tipo de la condición. |
| `CondicionDePermanencia` | Nombre, tipo, regla (mínimo / máximo / obligatorio), `Consecuencia`. Viene de `IConfiguracionDelPrograma`. |
| `Consecuencia` | `LlamadoDeAtencion` < `Suspension` < `Revocacion` (orden total, `MasSevera(a, b)`). |
| `ResultadoDeCondicion` | Condición, valor esperado, valor obtenido, cumple. |
| `DictamenDeRenovacion` | Aprobable sí/no, motivo del rechazo, promedio frente al mínimo, reserva efectiva. |
| `ResultadoDeReserva` | `ReservaSolicitada` (nace así la renovación) \| `Reservado` \| `SinReserva` \| `MontoPendienteDeCalcular`. |
| `OfertaId` | Id tipado de la oferta de origen. |
| `VersionDeEstado` | Entero creciente por beca; viaja en todos los eventos de estado. |
| `VentanaDeRenovacion` [#20] | Programa, periodo, desde, hasta. |
| `PeriodoDeReporte` [#20] | Periodo y fecha límite de entrega. |
| `VerificacionDeMatricula` | Origen (constancia o API), periodo, vigente sí/no. |
| `EstatusAcademicoNormalizado` | Promedio en escala común, materias aprobadas y reprobadas, estado de matrícula. Es lo que devuelve el adaptador de cada universidad. |
| `ReferenciaDeArchivo` | Identificador y ruta en Firebase, asociada a beca y periodo. |
| `NivelDeDetalle` | `Becario` \| `Fundacion` (agrupa `Coordinador`, `Financiero` y `Direccion`; HU-61 filtra los campos visibles de la línea de tiempo según el rol, sin exponer datos de cuenta completos). |

## Valores del otorgamiento

`DatosDeOferta` reúne las referencias de postulación, ciclo, programa, universidad, carrera y periodo. La oferta conserva cobertura, costo, monto, duración, condiciones y exigencia de compromiso aplicados al emitir. Carta y compromiso usan referencias a archivos de la Fundación. El identificador del calendario y el código `AAAA-N` son datos distintos. Los adaptadores traducen los contratos y el dominio conserva sus tipos propios.
