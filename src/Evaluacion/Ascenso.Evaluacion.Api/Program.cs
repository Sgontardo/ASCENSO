// Raíz de composición del microservicio Ascenso.Evaluacion.
// La configuración de autenticación, MediatR e infraestructura se completa en el grupo 6 de tareas.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

app.Run();

/// <summary>Expuesta para las pruebas de integración con WebApplicationFactory.</summary>
public partial class Program { }
