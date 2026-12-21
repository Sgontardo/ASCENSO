namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public static class ElegibilidadDeRenovacion
{
    public static string? Motivo(EstadoBeca estado, int restantes, VentanaDeRenovacion? ventana, DateTimeOffset ahora)
    {
        if (estado == EstadoBeca.Concluida) return "La beca está Concluida. Debe postular de nuevo.";
        if (estado == EstadoBeca.Suspendida) return "Primero debe resolverse la suspensión de la beca.";
        if (estado is not (EstadoBeca.Activa or EstadoBeca.Renovada))
            return $"La beca en estado {estado} no admite renovaciones.";
        if (restantes <= 0) return "La beca termina con este periodo porque ha cumplido su duración.";
        if (ventana is null) return "La ventana de renovación aún no está disponible.";
        return ventana.EstaAbiertaEn(ahora) ? null :
            $"La ventana de renovación está habilitada desde {ventana.Desde:dd/MM/yyyy HH:mm zzz} hasta {ventana.Hasta:dd/MM/yyyy HH:mm zzz}.";
    }
}
