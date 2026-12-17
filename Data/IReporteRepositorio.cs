using MesaAyuda.Models;

namespace MesaAyuda.Data;

/// <summary>
/// Contrato de solo lectura para los dos reportes. El listado operativo y los dos
/// resumenes reciben el mismo <see cref="FiltroReporte"/> para mantener la
/// coherencia entre las vistas.
/// La implementacion SQL (MySQL) corresponde a Jheyson; el servicio y la interfaz
/// dependen unicamente de este contrato.
/// </summary>
public interface IReporteRepositorio
{
    /// <summary>Tickets que cumplen el filtro, con categoria y tecnico ya resueltos.</summary>
    Task<IReadOnlyList<TicketReporte>> ListarTicketsAsync(FiltroReporte filtro);

    /// <summary>Cantidades por estado agrupadas por responsable, incluidos los tecnicos sin tickets.</summary>
    Task<IReadOnlyList<ResumenTecnico>> ResumenPorTecnicoAsync(FiltroReporte filtro);

    /// <summary>Cantidades por estado agrupadas por categoria, incluidos los tickets sin asignar.</summary>
    Task<IReadOnlyList<ResumenCategoria>> ResumenPorCategoriaAsync(FiltroReporte filtro);
}
