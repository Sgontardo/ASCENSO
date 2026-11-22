using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

// Los identificadores tipados se guardan como uuid.

internal sealed class ProgramaIdConverter() : ValueConverter<ProgramaId, Guid>(id => id.Valor, valor => new ProgramaId(valor));
internal sealed class UsuarioIdConverter() : ValueConverter<UsuarioId, Guid>(id => id.Valor, valor => new UsuarioId(valor));
internal sealed class CicloIdConverter() : ValueConverter<CicloId, Guid>(id => id.Valor, valor => new CicloId(valor));
internal sealed class PostulacionIdConverter() : ValueConverter<PostulacionId, Guid>(id => id.Valor, valor => new PostulacionId(valor));
internal sealed class EvaluacionIdConverter() : ValueConverter<EvaluacionId, Guid>(id => id.Valor, valor => new EvaluacionId(valor));
internal sealed class CriterioIdConverter() : ValueConverter<CriterioId, Guid>(id => id.Valor, valor => new CriterioId(valor));
internal sealed class PostulanteIdConverter() : ValueConverter<PostulanteId, Guid>(id => id.Valor, valor => new PostulanteId(valor));
internal sealed class CasoLimiteIdConverter() : ValueConverter<CasoLimiteId, Guid>(id => id.Valor, valor => new CasoLimiteId(valor));
