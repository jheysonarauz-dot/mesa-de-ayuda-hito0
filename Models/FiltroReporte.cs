namespace MesaAyuda.Models;

/// <summary>
/// Criterios compartidos por los dos reportes. El mismo filtro se aplica al listado
/// operativo y a los resumenes por responsable y por categoria, para que las tres
/// consultas presenten exactamente el mismo conjunto de tickets.
/// Las fechas se comparan por dia: "desde" y "hasta" incluyen el dia completo.
/// </summary>
public sealed record FiltroReporte(
    DateTime? Desde = null,
    DateTime? Hasta = null,
    EstadoTicket? Estado = null,
    int? CategoriaId = null,
    int? TecnicoId = null,
    bool SoloSinAsignar = false,
    string? Prioridad = null)
{
    /// <summary>Indica si hay al menos un criterio activo.</summary>
    public bool HayFiltro =>
        Desde.HasValue || Hasta.HasValue || Estado.HasValue || CategoriaId.HasValue
        || TecnicoId.HasValue || SoloSinAsignar || !string.IsNullOrWhiteSpace(Prioridad);

    /// <summary>
    /// Devuelve los errores de los criterios recibidos (vacia si son validos):
    /// rango de fechas coherente, identificadores positivos, prioridad conocida y
    /// no pedir a la vez un responsable concreto y "sin asignar".
    /// </summary>
    public IReadOnlyList<string> Validar()
    {
        var errores = new List<string>();

        if (Desde.HasValue && Hasta.HasValue && Desde.Value.Date > Hasta.Value.Date)
            errores.Add("La fecha \"desde\" no puede ser posterior a la fecha \"hasta\".");

        if (CategoriaId is <= 0)
            errores.Add("La categoría seleccionada no es válida.");

        if (TecnicoId is <= 0)
            errores.Add("El técnico seleccionado no es válido.");

        if (SoloSinAsignar && TecnicoId.HasValue)
            errores.Add("No se puede pedir un técnico concreto y \"sin asignar\" al mismo tiempo.");

        if (!string.IsNullOrWhiteSpace(Prioridad) && !EsPrioridadPermitida(Prioridad))
            errores.Add($"La prioridad debe ser una de: {string.Join(", ", Ticket.PrioridadesPermitidas)}.");

        return errores;
    }

    /// <summary>Indica si todos los criterios son validos.</summary>
    public bool EsValido => Validar().Count == 0;

    /// <summary>
    /// Devuelve una copia con las fechas reducidas a dia y la prioridad con su
    /// escritura oficial ("alta" -> "Alta"). Solo debe usarse con un filtro valido:
    /// asi lo garantiza el servicio antes de consultar el repositorio.
    /// </summary>
    public FiltroReporte Normalizar() => this with
    {
        Desde = Desde?.Date,
        Hasta = Hasta?.Date,
        Prioridad = string.IsNullOrWhiteSpace(Prioridad)
            ? null
            : Ticket.PrioridadesPermitidas.First(p => p.Equals(Prioridad.Trim(), StringComparison.OrdinalIgnoreCase))
    };

    private static bool EsPrioridadPermitida(string prioridad) =>
        Ticket.PrioridadesPermitidas.Any(p => p.Equals(prioridad.Trim(), StringComparison.OrdinalIgnoreCase));
}
