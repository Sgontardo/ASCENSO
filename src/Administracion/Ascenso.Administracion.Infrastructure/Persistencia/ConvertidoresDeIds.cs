using Ascenso.Administracion.Domain.Comun;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Administracion.Infrastructure.Persistencia;

// Los identificadores tipados se guardan como uuid y los códigos como texto.

internal sealed class UsuarioIdConverter() : ValueConverter<UsuarioId, Guid>(id => id.Valor, valor => new UsuarioId(valor));
