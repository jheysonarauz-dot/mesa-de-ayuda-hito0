namespace MesaAyuda.Models;

/// <summary>
/// Fila del resumen por responsable. Incluye a los tecnicos activos e inactivos,
/// incluso cuando no tienen tickets (Total = 0). Los tickets sin asignar no
/// pertenecen a ningun tecnico: se muestran en el resumen por categoria.
/// Se cumple Total = Abiertos + EnProceso + Cerrados.
/// </summary>
public sealed record ResumenTecnico(
    int TecnicoId,
    string Nombre,
    string Especialidad,
    bool Activo,
    int Total,
    int Abiertos,
    int EnProceso,
    int Cerrados)
{
    /// <summary>Indica si el tecnico no tiene tickets en el periodo filtrado.</summary>
    public bool SinTickets => Total == 0;
}
