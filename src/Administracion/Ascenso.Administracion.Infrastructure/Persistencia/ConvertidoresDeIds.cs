using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Administracion.Infrastructure.Persistencia;

// Los identificadores tipados se guardan como uuid y los códigos como texto.

internal sealed class UsuarioIdConverter() : ValueConverter<UsuarioId, Guid>(id => id.Valor, valor => new UsuarioId(valor));
internal sealed class PeriodoIdConverter() : ValueConverter<PeriodoId, Guid>(id => id.Valor, valor => new PeriodoId(valor));
internal sealed class ConflictoIdConverter() : ValueConverter<ConflictoId, Guid>(id => id.Valor, valor => new ConflictoId(valor));
internal sealed class PersonaIdConverter() : ValueConverter<PersonaId, Guid>(id => id.Valor, valor => new PersonaId(valor));
internal sealed class ResponsableAlternoIdConverter() : ValueConverter<ResponsableAlternoId, Guid>(
    id => id.Valor, valor => new ResponsableAlternoId(valor));
internal sealed class CodigoDeVerificacionIdConverter() : ValueConverter<CodigoDeVerificacionId, Guid>(
    id => id.Valor, valor => new CodigoDeVerificacionId(valor));
internal sealed class CodigoDePeriodoConverter() : ValueConverter<CodigoDePeriodo, string>(
    codigo => codigo.Valor, valor => CodigoDePeriodo.Crear(valor).Valor);
internal sealed class AccesoDenegadoIdConverter() : ValueConverter<AccesoDenegadoId, Guid>(
    id => id.Valor, valor => new AccesoDenegadoId(valor));
