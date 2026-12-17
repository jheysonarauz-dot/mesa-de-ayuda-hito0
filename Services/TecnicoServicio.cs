using MesaAyuda.Data;
using MesaAyuda.Models;

namespace MesaAyuda.Services;

public sealed class TecnicoServicio
{
    private readonly ITecnicoRepositorio _repositorio;

    public TecnicoServicio(ITecnicoRepositorio repositorio)
    {
        _repositorio = repositorio;
    }

    public async Task<Resultado<IReadOnlyList<Tecnico>>> ListarAsync(bool soloActivos = false)
    {
        try
        {
            var tecnicos = await _repositorio.ListarAsync(soloActivos);
            return Resultado<IReadOnlyList<Tecnico>>.Correcto(tecnicos);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<IReadOnlyList<Tecnico>>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<Tecnico>> ObtenerPorIdAsync(int id)
    {
        if (id <= 0)
            return Resultado<Tecnico>.Invalido(new[] { "El identificador del técnico debe ser mayor que cero." });

        try
        {
            var tecnico = await _repositorio.ObtenerPorIdAsync(id);
            if (tecnico is null)
                return Resultado<Tecnico>.NoEncontrado("No se encontró el técnico solicitado.");

            return Resultado<Tecnico>.Correcto(tecnico);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<Tecnico>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<IReadOnlyList<Tecnico>>> ListarSinTicketsAsync()
    {
        try
        {
            var tecnicos = await _repositorio.ListarSinTicketsAsync();
            return Resultado<IReadOnlyList<Tecnico>>.Correcto(tecnicos);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<IReadOnlyList<Tecnico>>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<int>> RegistrarAsync(string? nombre, string? especialidad, bool activo = true)
    {
        var errores = Tecnico.Validar(nombre, especialidad);
        if (errores.Count > 0)
            return Resultado<int>.Invalido(errores);

        try
        {
            var nuevoId = await _repositorio.InsertarAsync(nombre!.Trim(), especialidad!.Trim(), activo);
            return Resultado<int>.Correcto(nuevoId, "Técnico registrado correctamente.");
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<int>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<bool>> ActualizarAsync(int id, string? nombre, string? especialidad)
    {
        var errores = new List<string>();
        if (id <= 0)
            errores.Add("El identificador del técnico debe ser mayor que cero.");

        errores.AddRange(Tecnico.Validar(nombre, especialidad));
        if (errores.Count > 0)
            return Resultado<bool>.Invalido(errores);

        try
        {
            var existente = await _repositorio.ObtenerPorIdAsync(id);
            if (existente is null)
                return Resultado<bool>.NoEncontrado("No se encontró el técnico a actualizar.");

            var actualizado = await _repositorio.ActualizarAsync(id, nombre!.Trim(), especialidad!.Trim());
            if (!actualizado)
                return Resultado<bool>.NoEncontrado("No se pudo actualizar el técnico.");

            return Resultado<bool>.Correcto(true, "Datos del técnico actualizados correctamente.");
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<bool>.Fallo(ex.Message);
        }
    }

    public async Task<Resultado<bool>> CambiarEstadoActivoAsync(int id, bool activo)
    {
        if (id <= 0)
            return Resultado<bool>.Invalido(new[] { "El identificador del técnico debe ser mayor que cero." });

        try
        {
            var existente = await _repositorio.ObtenerPorIdAsync(id);
            if (existente is null)
                return Resultado<bool>.NoEncontrado("No se encontró el técnico.");

            var actualizado = await _repositorio.CambiarEstadoActivoAsync(id, activo);
            if (!actualizado)
                return Resultado<bool>.NoEncontrado("No se pudo actualizar el estado del técnico.");

            var mensaje = activo ? "Técnico activado correctamente." : "Técnico desactivado correctamente.";
            return Resultado<bool>.Correcto(true, mensaje);
        }
        catch (AccesoDatosException ex)
        {
            return Resultado<bool>.Fallo(ex.Message);
        }
    }
}