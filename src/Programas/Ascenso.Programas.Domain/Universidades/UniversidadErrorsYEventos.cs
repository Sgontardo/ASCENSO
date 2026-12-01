using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Universidades
{
    /// <summary>Errores de la universidad aliada (HU-30).</summary>
    public static class UniversidadErrors
    {
        public const string CodigoIdentificacionDuplicada = "Universidad.IdentificacionDuplicada";

        public static readonly Error NombreInvalido = new("Universidad.NombreInvalido",
            "El nombre de la universidad debe tener entre 3 y 200 caracteres.");

        public static readonly Error IdentificacionInvalida = new("Universidad.IdentificacionInvalida",
            "La identificación legal debe ser un RIF J o G con 9 dígitos (por ejemplo, J-00012345-0).");

        public static readonly Error ContactoInvalido = new("Universidad.ContactoInvalido",
            "El contacto designado necesita nombre, cargo, un correo válido y un teléfono válido.");

        public static readonly Error DatosBancariosInvalidos = new("Universidad.DatosBancariosInvalidos",
            "Los datos bancarios necesitan banco, tipo de cuenta, un número de cuenta de 20 dígitos y el titular.");

        public static readonly Error IntegracionInvalida = new("Universidad.IntegracionInvalida",
            "La integración académica necesita una URL http o https sin credenciales y, si las notas son numéricas, una escala con mínimo menor que el máximo.");

        public static readonly Error NoEncontrada = new("Universidad.NoEncontrada",
            "La universidad aliada indicada no existe.");

        public static readonly Error SinConvenioVigente = new("Universidad.SinConvenioVigente",
            "La universidad no tiene convenio Vigente: no se le pueden registrar costos.");

        public static readonly Error OtpRequerido = new("Universidad.OtpRequerido",
            "Cambiar los datos bancarios exige un código de un solo uso verificado para esta operación.");

        /// <summary>CA-30.2 / FA-1: lleva el id de la universidad existente para ofrecer abrirla.</summary>
        public static Error IdentificacionDuplicada(Guid? universidadExistenteId) => new(CodigoIdentificacionDuplicada,
            "Ya existe una universidad aliada con esa identificación legal.",
            universidadExistenteId is { } id ? [new DetalleDeError("universidadExistenteId", id.ToString())] : null);
    }

    public static class ConvenioErrors
    {
        public static readonly Error FechasInvalidas = new("Convenio.FechasInvalidas",
            "La fecha de fin del convenio debe ser posterior a la de inicio.");

        public static readonly Error ResumenInvalido = new("Convenio.ResumenInvalido",
            "El resumen del convenio debe tener entre 10 y 2.000 caracteres.");

        public static readonly Error DocumentoInvalido = new("Convenio.DocumentoInvalido",
            "El documento del convenio debe ser un PDF de hasta 10 MB.");

        public static readonly Error SinCarreras = new("Convenio.SinCarreras",
            "El convenio debe tener al menos una carrera.");

        public static readonly Error YaVencido = new("Convenio.YaVencido",
            "La fecha de fin del convenio ya pasó: no se puede registrar un convenio vencido.");
    }

    public static class CarreraErrors
    {
        public const string CodigoNoEncontrada = "Carrera.NoEncontrada";

        /// <summary>HU-31: señala la carrera que no existe o está retirada.</summary>
        public static Error NoEncontradaEn(Guid carreraId) => NoEncontrada with { Detalles = [new DetalleDeError("carreraId", carreraId.ToString())] };

        public static readonly Error NombreInvalido = new("Carrera.NombreInvalido",
            "El nombre de la carrera debe tener entre 2 y 150 caracteres.");

        public static readonly Error Repetida = new("Carrera.Repetida",
            "La universidad ya tiene una carrera activa con ese nombre.");

        public static readonly Error NoEncontrada = new("Carrera.NoEncontrada",
            "La carrera indicada no existe o ya fue retirada.");
    }

    public static class CostoErrors
    {
        public const string CodigoMontoInvalido = "Costo.MontoInvalido";
        public const string CodigoYaRegistrado = "Costo.YaRegistrado";

        /// <summary>HU-31 FA-2: señala la carrera con el costo inválido.</summary>
        public static Error MontoInvalidoEn(Guid carreraId) => MontoInvalido with { Detalles = [new DetalleDeError("carreraId", carreraId.ToString())] };

        /// <summary>HU-31 paso 4: señala la carrera que ya tiene costo para ese periodo.</summary>
        public static Error YaRegistradoEn(Guid carreraId) => YaRegistrado with { Detalles = [new DetalleDeError("carreraId", carreraId.ToString())] };

        public static readonly Error SinCostos = new("Costo.SinCostos", "Indique al menos un costo de matrícula.");

        /// <summary>HU-31 FA-3 / HU-34 FA-3: la carrera no tiene costo de matrícula para el periodo de la operación.</summary>
        public static readonly Error FaltanteParaElPeriodo = new("Costo.FaltanteParaElPeriodo",
            "La carrera no tiene costo de matrícula de referencia para ese periodo: se alertó a la Dirección para registrarlo.");

        public static readonly Error NoEncontrado = new("Costo.NoEncontrado", "La carrera no tiene costo de matrícula para ese periodo.");

        public static readonly Error YaUsadoEnCalculos = new("Costo.YaUsadoEnCalculos",
            "Ese costo ya se usó en una oferta, renovación o desembolso: el periodo tiene cálculos asociados y no se modifica.");

        public static readonly Error SinCambios = new("Costo.SinCambios", "La corrección debe cambiar el monto del costo.");

        public static readonly Error JustificacionInvalida = new("Costo.JustificacionInvalida",
            "La corrección de un costo exige una justificación de 5 a 1.000 caracteres.");

        public static readonly Error MontoInvalido = new("Costo.MontoInvalido",
            "El costo de matrícula de referencia debe ser mayor que cero.");

        public static readonly Error PeriodoRequerido = new("Costo.PeriodoRequerido",
            "El costo de matrícula de referencia debe indicar su periodo académico.");

        public static readonly Error YaRegistrado = new("Costo.YaRegistrado",
            "Ya existe un costo de matrícula de esa carrera para ese periodo.");
    }
}

namespace Ascenso.Programas.Domain.Universidades.Events
{
    public sealed record CarreraRegistrada(Guid CarreraId, string Nombre);

    /// <summary>HU-30 paso 6: universidad registrada con su convenio. Sin contacto ni datos bancarios.</summary>
    public sealed record UniversidadAliadaRegistrada(
        Guid UniversidadId,
        string Nombre,
        Guid ConvenioId,
        DateOnly Inicio,
        DateOnly Fin,
        IReadOnlyList<CarreraRegistrada> Carreras,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    /// <summary>HU-30 FA-3: convenio nuevo; el anterior (si estaba Vigente) pasa a Vencido y queda en el historial.</summary>
    public sealed record ConvenioRenovado(
        Guid UniversidadId,
        Guid ConvenioId,
        Guid? ConvenioAnteriorId,
        DateOnly Inicio,
        DateOnly Fin,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    /// <summary>HU-30 paso 8 / CA-30.4: el convenio venció; lleva los programas que usan la universidad (para avisar).</summary>
    public sealed record ConvenioVencido(
        Guid UniversidadId,
        Guid ConvenioId,
        DateOnly Fin,
        IReadOnlyList<Guid> ProgramaIds,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    public sealed record CarreraDelConvenioAgregada(Guid UniversidadId, Guid CarreraId, string Nombre, DateTimeOffset OcurridoEn)
        : DomainEvent(OcurridoEn);

    public sealed record CarreraDelConvenioRetirada(Guid UniversidadId, Guid CarreraId, string Nombre, DateTimeOffset OcurridoEn)
        : DomainEvent(OcurridoEn);

    public sealed record CostoRegistrado(Guid CarreraId, decimal Monto);

    /// <summary>HU-31 paso 5: costos de un periodo registrados (todo o nada).</summary>
    public sealed record CostoDeMatriculaRegistrado(
        Guid UniversidadId,
        Guid PeriodoAcademicoId,
        IReadOnlyList<CostoRegistrado> Costos,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    /// <summary>HU-31 FA-1: costo no usado corregido con justificación.</summary>
    public sealed record CostoDeMatriculaCorregido(
        Guid UniversidadId,
        Guid CarreraId,
        Guid PeriodoAcademicoId,
        decimal MontoAnterior,
        decimal MontoNuevo,
        string Justificacion,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

    /// <summary>Nota de la HU-30: datos bancarios cambiados con OTP. Solo el banco y la cuenta enmascarada.</summary>
    public sealed record DatosBancariosDeLaUniversidadCambiados(
        Guid UniversidadId,
        string Banco,
        string CuentaEnmascarada,
        DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);
}
