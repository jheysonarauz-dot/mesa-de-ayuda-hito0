using MesaAyuda.Models;

namespace MesaAyuda.Data;

public interface ITecnicoRepositorio
{
    Task<IReadOnlyList<Tecnico>> ListarAsync(bool soloActivos = false);
    Task<Tecnico?> ObtenerPorIdAsync(int id);
    Task<IReadOnlyList<Tecnico>> ListarSinTicketsAsync();
    Task<int> InsertarAsync(string nombre, string especialidad, bool activo = true);
    Task<bool> ActualizarAsync(int id, string nombre, string especialidad);
    Task<bool> CambiarEstadoActivoAsync(int id, bool activo);
}