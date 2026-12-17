namespace MesaAyuda.Models;

/// <summary>Cantidades del conjunto completo de tickets (no dependen del filtro activo).</summary>
public readonly record struct ConteoTickets(int Total, int Abiertos, int Cerrados)
{
    public int EnProceso { get; init; }

    /// <summary>Crea el conteo con los tres estados del esquema final.</summary>
    public ConteoTickets(int total, int abiertos, int enProceso, int cerrados)
        : this(total, abiertos, cerrados)
    {
        EnProceso = enProceso;
    }
}
