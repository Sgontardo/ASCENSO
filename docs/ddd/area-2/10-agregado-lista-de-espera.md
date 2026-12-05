# 10 · Agregado ListaDeEspera (core)

**HU:** HU-24, HU-25 · **RF:** RF-10

```csharp
public class ListaDeEspera : RaizDeAgregado
{
    public CicloId CicloId { get; }
    public ProgramaId ProgramaId { get; }
    public VigenciaDeListaDeEspera Vigencia { get; }
    public bool EstaCerrada { get; private set; }
    public DateTimeOffset ConformadaEn { get; }
    public DateTimeOffset? CerradaEn { get; private set; }
    private readonly List<EntradaDeListaDeEspera> _entradas = new();   // EnEspera | Propuesta | Llamada | Rechazada

    public static Result<ListaDeEspera> Conformar(Ranking rankingEmitido, DateTimeOffset ahora); // → ListaDeEsperaConformada (atómica con EmitirRanking, RD-102)
    public (ResultadoDePropuesta Resultado, EntradaDeListaDeEspera? Entrada) ProponerSiguiente(
        Dinero montoLiberado, MotivoDeLiberacionDeCupo motivo, DateTimeOffset ahora);             // → PostulanteDeListaDeEsperaPropuesto / CupoReintegradoPorListaVacia / PresupuestoLiberadoInsuficienteParaListaDeEspera
    public bool RegistrarOfertaEmitida(PostulacionId id, DateTimeOffset ahora);                  // → Llamada; las demás conservan su orden relativo (RD-104)
    public Result<IReadOnlyList<EntradaDeListaDeEspera>> Cerrar(DateTimeOffset ahora);           // → ListaDeEsperaCerrada + PostulacionRechazada por pendiente (idempotente, HU-25)
}
```

- `Conformar` exige `rankingEmitido.Estado == Emitido` y toma `ParaListaDeEspera` en orden del ranking (`1, 2, 3…`), dejando el estado de las postulaciones intacto en `En evaluación` (`CA-24.1`, `CA-24.2`, `RD-102`).
- `ProponerSiguiente` devuelve la **primera** entrada `EnEspera` cuyo monto cabe en lo liberado (`CA-24.4`), marcándola `Propuesta`. Una entrada `Propuesta` no se vuelve a proponer ni se salta (`CA-24.5`, `FA-5`, `RD-103`). Si no hay entradas `EnEspera`, registra `CupoReintegradoPorListaVacia` (`FA-1`); si ninguna cabe, registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` (`FA-2`). **Nunca emite la oferta** (`D-06`).
- Si `EstaCerrada` o `Vigencia.Vencio(hoy)` (`hoy >= Vigencia.Hasta`), no propone a nadie (`FA-3`, `CA-25.4`, `RD-105`).
- `RegistrarOfertaEmitida` marca `Llamada` sin renumerar posiciones (`RD-104`) y es idempotente si la postulación no pertenece a la lista.
- `Cerrar` exige `Vigencia.Vencio(hoy)` (`hoy >= Vigencia.Hasta`); pasa a `Rechazada` solo las entradas pendientes (`EnEspera` o `Propuesta`) y registra `ListaDeEsperaCerrada` y `PostulacionRechazada` con motivo `"No otorgada por falta de cupo o presupuesto"` (`CA-25.1`, `RD-108`, `RD-109`). Las `Llamada` (ya con oferta emitida/otorgada) no se tocan (`CA-25.3`, `FA-2`). Si ya estaba cerrada, devuelve lista vacía sin emitir eventos (`FA-3`, `RD-110`).
