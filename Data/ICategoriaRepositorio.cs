using MesaAyuda.Models;

namespace MesaAyuda.Data;

public interface ICategoriaRepositorio
{
    Task<IReadOnlyList<Categoria>> ListarAsync();
    Task<Categoria?> ObtenerPorIdAsync(int id);
    Task<bool> ExisteNombreAsync(string nombre, int? excluirId = null);
    Task<int> InsertarAsync(string nombre);
    Task<bool> ActualizarNombreAsync(int id, string nombre);
}