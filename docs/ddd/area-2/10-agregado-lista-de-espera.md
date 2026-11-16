# 10 · Agregado ListaDeEspera (core)

**HU:** HU-24, HU-25 · **RF:** RF-10

```csharp
public class ListaDeEspera : RaizDeAgregado
{
    public CicloId CicloId { get; }
    public VigenciaDeListaDeEspera Vigencia { get; }
    public bool EstaCerrada { get; private set; }
    private readonly List<EntradaDeListaDeEspera> _entradas = new();   // EnEspera | Propuesta | Llamada

    public static ListaDeEspera Conformar(Ranking rankingEmitido, IReloj reloj);           // → ListaDeEsperaConformada
    public EntradaDeListaDeEspera? ProponerSiguiente(Dinero montoLiberado, IReloj reloj);  // → PostulanteDeListaDeEsperaPropuesto
    public void RegistrarOfertaEmitida(PostulacionId id);                                 // sale de la lista; las demás conservan su orden
    public IReadOnlyList<EntradaDeListaDeEspera> Cerrar(IReloj reloj);                    // → ListaDeEsperaCerrada (idempotente)
}
```

- `ProponerSiguiente` devuelve la **primera** entrada En espera cuyo monto cabe en lo liberado (CA-24.4). Si no hay, devuelve `null` y la aplicación informa al coordinador (FA-1 / FA-2). **Nunca emite la oferta** (CA-24.5, decisión D-06).
- Si `EstaCerrada` o la vigencia venció, no propone a nadie (CA-25.4).
- `Cerrar` solo devuelve las entradas que siguen En espera o Propuesta sin oferta; las Llamadas (ya con oferta emitida, Otorgadas) no se tocan (CA-25.3). Si ya estaba cerrada, devuelve lista vacía y no registra el evento otra vez (HU-25 FA-3).
