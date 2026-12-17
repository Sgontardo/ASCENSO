using Ascenso.GestionDeBecas.Application.Seguimiento;
namespace Ascenso.GestionDeBecas.Api.Seguridad;
internal sealed class UsuarioActual(IHttpContextAccessor contexto) : IUsuarioActual
{
    public Guid PersonaId => Guid.TryParse(contexto.HttpContext?.User.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}
