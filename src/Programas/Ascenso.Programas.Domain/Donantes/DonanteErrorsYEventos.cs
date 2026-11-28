using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Donantes
{
    /// <summary>Errores tipados del donante (HU-29).</summary>
    public static class DonanteErrors
    {
        public const string CodigoIdentificacionDuplicada = "Donante.IdentificacionDuplicada";

        public static readonly Error NombreInvalido = new("Donante.NombreInvalido",
            "El nombre o razón social del donante debe tener entre 2 y 150 caracteres.");

        public static readonly Error IdentificacionInvalida = new("Donante.IdentificacionInvalida",
            "La identificación fiscal no tiene el formato de su tipo de donante (RIF J/G/C para empresas; cédula o RIF personal para personas y egresados).");

        public static readonly Error ContactoPersonaInvalida = new("Donante.ContactoPersonaInvalida",
            "La persona de contacto debe tener entre 2 y 150 caracteres.");

        public static readonly Error CorreoInvalido = new("Donante.CorreoInvalido",
            "El correo de contacto no tiene un formato válido.");

        public static readonly Error TelefonoInvalido = new("Donante.TelefonoInvalido",
            "El teléfono de contacto no tiene un formato válido.");

        public static readonly Error NoEncontrado = new("Donante.NoEncontrado",
            "El donante indicado no existe.");

        public static readonly Error Inactivo = new("Donante.Inactivo",
            "El donante está Inactivo y no puede recibir aportes nuevos.");

        /// <summary>CA-29.1 / FA-1: lleva el id del donante existente para ofrecer abrirlo.</summary>
        public static Error IdentificacionDuplicada(Guid? donanteExistenteId) => new(CodigoIdentificacionDuplicada,
            "Ya existe un donante con esa identificación fiscal.",
            donanteExistenteId is { } id ? [new DetalleDeError("donanteExistenteId", id.ToString())] : null);
    }
}

namespace Ascenso.Programas.Domain.Donantes.Events
{
    /// <summary>HU-29: se registró un donante Activo. Sin datos personales.</summary>
    public sealed record DonanteRegistrado(Guid DonanteId, TipoDeDonante Tipo, DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    /// <summary>
    /// HU-29 FA-6: cambió el contacto del donante. Lleva el anterior y el nuevo; la bitácora solo guarda qué campos cambiaron.
    /// </summary>
    public sealed record DonanteActualizado(
        Guid DonanteId,
        ContactoDelDonante ContactoAnterior,
        ContactoDelDonante ContactoNuevo,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn)
    {
        public IReadOnlyList<string> CamposModificados =>
        [
            .. ContactoAnterior.Persona != ContactoNuevo.Persona ? ["Persona"] : Array.Empty<string>(),
            .. ContactoAnterior.Correo != ContactoNuevo.Correo ? ["Correo"] : Array.Empty<string>(),
            .. ContactoAnterior.Telefono != ContactoNuevo.Telefono ? ["Telefono"] : Array.Empty<string>()
        ];
    }

    /// <summary>HU-29 FA-5: el donante pasó a Inactivo; sus aportes se conservan.</summary>
    public sealed record DonanteDesactivado(Guid DonanteId, DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);
}
