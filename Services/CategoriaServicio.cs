using MesaAyuda.Data;
using MesaAyuda.Models;

namespace MesaAyuda.Services;

public sealed class CategoriaServicio
{
    private readonly ICategoriaRepositorio _repositorio;

    public CategoriaServicio(ICategoriaRepositorio repositorio)
    {
        _repositorio = repositorio;
    }

    public async Task<Resultado<IReadOnlyList<Categoria>>> ListarAsync()
    {
        try
        {
            var categorias = await _repositorio.ListarAsync();
            return Resultado<IReadOnlyList<Categoria>>.Correcto(categorias);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<IReadOnlyList<Categoria>>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<Categoria>> ObtenerPorIdAsync(int id)
    {
        if (id <= 0)
            return Resultado<Categoria>.Invalido(new[] { "El identificador de la categoría debe ser mayor que cero." });

        try
        {
            var categoria = await _repositorio.ObtenerPorIdAsync(id);
            if (categoria is null)
                return Resultado<Categoria>.NoEncontrado("No se encontró la categoría solicitada.");

            return Resultado<Categoria>.Correcto(categoria);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<Categoria>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<int>> CrearAsync(string? nombre)
    {
        var errores = Categoria.Validar(nombre);
        if (errores.Count > 0)
            return Resultado<int>.Invalido(errores);

        var nombreLimpio = nombre!.Trim();

        try
        {
            if (await _repositorio.ExisteNombreAsync(nombreLimpio))
                return Resultado<int>.Invalido(new[] { "Ya existe una categoría con ese nombre." });

            var nuevoId = await _repositorio.InsertarAsync(nombreLimpio);
            return Resultado<int>.Correcto(nuevoId, "Categoría registrada correctamente.");
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<int>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<bool>> RenombrarAsync(int id, string? nombre)
    {
        var errores = new List<string>();
        if (id <= 0)
            errores.Add("El identificador de la categoría debe ser mayor que cero.");

        errores.AddRange(Categoria.Validar(nombre));
        if (errores.Count > 0)
            return Resultado<bool>.Invalido(errores);

        var nombreLimpio = nombre!.Trim();

        try
        {
            var existente = await _repositorio.ObtenerPorIdAsync(id);
            if (existente is null)
                return Resultado<bool>.NoEncontrado("No se encontró la categoría a actualizar.");

            if (await _repositorio.ExisteNombreAsync(nombreLimpio, id))
                return Resultado<bool>.Invalido(new[] { "Ya existe otra categoría con ese nombre." });

            var actualizado = await _repositorio.ActualizarNombreAsync(id, nombreLimpio);
            if (!actualizado)
                return Resultado<bool>.NoEncontrado("No se pudo actualizar la categoría.");

            return Resultado<bool>.Correcto(true, "Nombre de categoría actualizado correctamente.");
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<bool>.Fallo(ex.Message);
        }
    }
}