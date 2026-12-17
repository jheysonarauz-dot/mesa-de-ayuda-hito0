namespace MesaAyuda.Models;

/// <summary>
/// Fila del reporte de listado operativo. Solo contiene datos de lectura, ya
/// combinados con el nombre de la categoria y los datos del tecnico asignado.
/// </summary>
public sealed record TicketReporte(
    int Id,
    string Titulo,
    string Categoria,
    string? Tecnico,
    string? Especialidad,
    string Prioridad,
    EstadoTicket Estado,
    DateTime FechaCreacion,
    DateTime? FechaCierre)
{
    /// <summary>Indica si el ticket todavia no tiene responsable.</summary>
    public bool SinAsignar => string.IsNullOrWhiteSpace(Tecnico);
}
