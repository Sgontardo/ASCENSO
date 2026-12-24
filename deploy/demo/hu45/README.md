# Ensayos integrados de HU-45

Ejecute desde la raíz con Python 3.11 o posterior, Docker Desktop con contenedores Linux, .NET 8 y puertos locales disponibles. Se usa la biblioteca estándar de Python. Las APIs deben compilarse en Debug antes de iniciar.

```powershell
dotnet build src/Desembolsos/Ascenso.Desembolsos.Api
dotnet build src/GestionDeBecas/Ascenso.GestionDeBecas.Api
dotnet build src/Comunicaciones/Ascenso.Comunicaciones.Api
python -B deploy/demo/hu45/entrega_c1.py
python -B deploy/demo/hu45/avisos_c2.py
```

- **C1** reproduce la falta de evidencia del predecesor, la pérdida de respuesta después del commit y el reintento. Se espera una aplicación financiera para el manejador `beca-suspendida`. La revisión HU-46 registra el mismo evento con su propio manejador.
- **C2** crea identidades temporales, simula la autorización de Área 7 y comprueba los avisos del becario y de Finanzas tras suspender dos calendarios. Una cuota ya detenida queda fuera del aviso.
- **entorno_hu45.py** es el módulo compartido. Inicia PostgreSQL y Keycloak temporales, importa el realm del repositorio y resuelve los secretos de servicio en ese Keycloak. Cada ejecución usa puertos disponibles en loopback y libera procesos y contenedores al terminar mediante ExitStack.

Los mensajes finales C1 OK y C2 OK identifican el éxito. Los recorridos esperan trabajos de Hangfire y pueden tardar varios minutos. La [evidencia histórica](../../../openspec/changes/archive/2026-12-11-hu45-detencion-de-desembolsos-por-suspension/tasks.md) conserva los nombres originales.
