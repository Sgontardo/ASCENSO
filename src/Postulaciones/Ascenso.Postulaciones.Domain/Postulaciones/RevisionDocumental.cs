using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones;

public sealed record MotivoRechazo
{
    public string Valor { get; }
    private MotivoRechazo(string valor) => Valor = valor;

    public static Result<MotivoRechazo> Crear(string? texto)
    {
        var valor = texto?.Trim();
        if (string.IsNullOrEmpty(valor))
            return Error.Validacion("Documento.MotivoObligatorio", "Indica el motivo del rechazo.");
        if (valor.Length > 500)
            return Error.Validacion("Documento.MotivoDemasiadoLargo", "El motivo admite hasta 500 caracteres.");
        return new MotivoRechazo(valor);
    }
}

public static class RevisionDocumental
{
    public static Result ValidarPlazo(EstadoPostulacion estado, DateTimeOffset limite, DateTimeOffset ahora)
    {
        if (estado != EstadoPostulacion.EnVerificacion)
            return Result.Fallo(Error.ReglaDeNegocio("Postulacion.NoEnVerificacion", "La postulación debe estar En verificación."));
        if (ahora >= limite)
            return Result.Fallo(Error.ReglaDeNegocio("Verificacion.PlazoVencido", "El plazo de verificación terminó."));
        return Result.Exito();
    }

    public static Result ValidarVersion(int solicitada, int? vigente, EstadoDocumento? estado)
    {
        if (solicitada != vigente)
            return Result.Fallo(new Error("Documento.VersionDesactualizada",
                "La versión cambió. Actualiza el expediente para revisar la versión vigente.",
                TipoDeError.Conflicto, vigente is int numero
                    ? new Dictionary<string, string[]> { ["versionVigente"] = [numero.ToString()] }
                    : null));
        if (estado != EstadoDocumento.Cargado)
            return Result.Fallo(Error.ReglaDeNegocio("Documento.YaDecidido", "La versión ya fue revisada."));
        return Result.Exito();
    }
}
