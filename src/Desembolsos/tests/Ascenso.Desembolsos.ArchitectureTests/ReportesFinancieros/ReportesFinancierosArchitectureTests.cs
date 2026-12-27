using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
public class ReportesFinancierosArchitectureTests
{
    [Fact]
    public void ReportesFinancieros_CapaApplication_NoDependeDeInfraestructuraNiApi()
    {
        Assert.DoesNotContain(typeof(Calculador).Assembly.GetReferencedAssemblies(),
            a => a.Name!.StartsWith("Google.") || a.Name.StartsWith("QuestPDF") || a.Name.StartsWith("Hangfire"));
    }
}
