namespace MesaAyuda.Models;

/// <summary>
/// Criterios para filtrar el listado de tickets. Permite combinar estado,
/// categoria y responsable, o pedir solamente los tickets sin asignar.
/// </summary>
public sealed record FiltroTickets(
    EstadoTicket? Estado = null,
    int? CategoriaId = null,
    int? TecnicoId = null,
    bool SoloSinAsignar = false)
{
    /// <summary>Indica si hay al menos un criterio activo.</summary>
    public bool HayFiltro =>
        Estado.HasValue || CategoriaId.HasValue || TecnicoId.HasValue || SoloSinAsignar;

    /// <summary>
    /// No se puede pedir a la vez un responsable concreto y "sin asignar";
    /// los identificadores, si existen, deben ser positivos.
    /// </summary>
    public bool EsValido =>
        !(SoloSinAsignar && TecnicoId.HasValue)
        && (CategoriaId is null || CategoriaId > 0)
        && (TecnicoId is null || TecnicoId > 0);
}
