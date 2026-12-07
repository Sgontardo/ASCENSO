using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Recordatorios;

/// <summary>
/// Antelación de los recordatorios de un programa (D-A6-04: es del Área 6). Un cambio aplica desde el día
/// siguiente (FA-2, CA-63.3): hasta entonces sigue la lista anterior.
/// </summary>
public sealed class PoliticaDeComunicacion : RaizDeAgregado
{
    private List<int> _dias = new();
    private List<int> _diasAnteriores = new();
    private List<int> _horasDelComite = AntelacionesDelComite.PorDefecto.Horas.ToList();

    public Guid ProgramaId { get; private set; }
    public DateOnly VigenteDesde { get; private set; }
    public DateTimeOffset ModificadaEn { get; private set; }
    public Antelaciones Antelaciones => Antelaciones.Desde(_dias);
    public Antelaciones AntelacionesAnteriores => Antelaciones.Desde(_diasAnteriores);
    public AntelacionesDelComite AntelacionesDelComite => AntelacionesDelComite.Desde(_horasDelComite);

    private PoliticaDeComunicacion() { }

    public static PoliticaDeComunicacion PorDefecto(Guid programaId, DateTimeOffset ahora) => new()
    {
        ProgramaId = programaId,
        _dias = Antelaciones.PorDefecto.Dias.ToList(),
        _diasAnteriores = Antelaciones.PorDefecto.Dias.ToList(),
        VigenteDesde = DateOnly.MinValue,
        ModificadaEn = ahora
    };

    public Antelaciones AntelacionesPara(DateOnly fecha) => fecha >= VigenteDesde ? Antelaciones : AntelacionesAnteriores;

    public Result CambiarAntelaciones(IEnumerable<int>? dias, DateOnly hoy, DateTimeOffset ahora)
    {
        var nuevas = Antelaciones.Crear(dias);
        if (nuevas.EsFallo)
            return nuevas.Error;

        _diasAnteriores = AntelacionesPara(hoy).Dias.ToList();
        _dias = nuevas.Valor.Dias.ToList();
        VigenteDesde = hoy.AddDays(1);
        ModificadaEn = ahora;
        Registrar(new AntelacionesDelProgramaCambiadas(ProgramaId, nuevas.Valor.Dias, VigenteDesde, ahora));
        return Result.Exito();
    }

    /// <summary>HU-64 FA-4: horas de antelación del comité del programa. Rige de inmediato (el proceso es horario).</summary>
    public Result CambiarAntelacionesDelComite(IEnumerable<int>? horas, DateTimeOffset ahora)
    {
        var nuevas = AntelacionesDelComite.Crear(horas);
        if (nuevas.EsFallo)
            return nuevas.Error;
        _horasDelComite = nuevas.Valor.Horas.ToList();
        ModificadaEn = ahora;
        Registrar(new AntelacionesDelComiteCambiadas(ProgramaId, nuevas.Valor.Horas, ahora));
        return Result.Exito();
    }
}
