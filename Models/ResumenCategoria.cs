namespace MesaAyuda.Models;

/// <summary>
/// Fila del resumen por categoria. Ademas de las cantidades por estado, informa
/// cuantos tickets de la categoria no tienen responsable asignado, para que los
/// tickets sin asignar no queden fuera del reporte.
/// Se cumple Total = Abiertos + EnProceso + Cerrados.
/// </summary>
public sealed record ResumenCategoria(
    int CategoriaId,
    string Categoria,
    int Total,
    int Abiertos,
    int EnProceso,
    int Cerrados,
    int SinAsignar);
