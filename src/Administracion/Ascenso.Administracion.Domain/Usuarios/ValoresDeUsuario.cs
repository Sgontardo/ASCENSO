using System.Net.Mail;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

/// <summary>Personal de la Fundación o evaluador externo. Postulantes y becarios llegan con la HU-73.</summary>
public enum ClaseDeUsuario
{
    Interno,
    EvaluadorExterno
}

public enum EstadoDeUsuario
{
    Activo,
    Desactivado
}

public enum TipoDeAlcance
{
    /// <summary>Todos los programas.</summary>
    Todos,

    /// <summary>Solo los programas de la lista.</summary>
    Programas,

    /// <summary>Solo el comité de los programas de la lista (evaluador externo).</summary>
    ComitesDe
}

/// <summary>Correo normalizado en minúsculas; único en toda la plataforma (I-U1).</summary>
public sealed record Correo
{
    private Correo(string valor) => Valor = valor;

    public string Valor { get; }

    public static Result<Correo> Crear(string? texto)
    {
        var limpio = texto?.Trim().ToLowerInvariant() ?? string.Empty;
        if (limpio.Length is 0 or > 254 || !MailAddress.TryCreate(limpio, out var direccion) || direccion.Address != limpio)
            return UsuariosErrors.CorreoInvalido;
        return new Correo(limpio);
    }

    public static Correo Restaurar(string valor) => new(valor);

    public override string ToString() => Valor;
}

/// <summary>Sobre qué programas actúa el usuario (RF-37).</summary>
public sealed record Alcance
{
    private Alcance(TipoDeAlcance tipo, IReadOnlyList<Guid> programas)
    {
        Tipo = tipo;
        Programas = programas;
    }

    public TipoDeAlcance Tipo { get; }
    public IReadOnlyList<Guid> Programas { get; }

    public static Alcance Todos { get; } = new(TipoDeAlcance.Todos, Array.Empty<Guid>());

    public static Result<Alcance> Crear(TipoDeAlcance tipo, IEnumerable<Guid>? programas)
    {
        var lista = (programas ?? Array.Empty<Guid>()).Where(p => p != Guid.Empty).Distinct().OrderBy(p => p).ToList();
        if (tipo == TipoDeAlcance.Todos)
            return lista.Count == 0 ? Todos : UsuariosErrors.AlcanceInvalido;
        if (!Enum.IsDefined(tipo) || lista.Count == 0)
            return UsuariosErrors.AlcanceSinProgramas;
        return new Alcance(tipo, lista);
    }

    public static Alcance Restaurar(TipoDeAlcance tipo, IEnumerable<Guid> programas) => new(tipo, programas.ToList());

    public bool Incluye(Guid programaId) => Tipo == TipoDeAlcance.Todos || Programas.Contains(programaId);

    public bool Equals(Alcance? otro) => otro is not null && Tipo == otro.Tipo && Programas.SequenceEqual(otro.Programas);

    public override int GetHashCode() => HashCode.Combine(Tipo, Programas.Count);

    public override string ToString() => Tipo == TipoDeAlcance.Todos ? "Todos" : $"{Tipo}[{string.Join(",", Programas)}]";
}
