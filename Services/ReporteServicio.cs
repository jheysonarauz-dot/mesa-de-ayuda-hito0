using System.Data.Common;
using MesaAyuda.Data;
using MesaAyuda.Models;

namespace MesaAyuda.Services;

/// <summary>
/// Logica de los reportes. Valida el filtro comun, normaliza las fechas y la
/// prioridad, y traduce los errores de acceso a datos en un Resultado de fallo.
/// Un resultado vacio es un exito con lista vacia: la interfaz lo muestra como
/// "sin coincidencias" y nunca como error.
/// </summary>
public sealed class ReporteServicio
{
    private readonly IReporteRepositorio _repositorio;
    private readonly ILogger<ReporteServicio> _logger;

    public ReporteServicio(IReporteRepositorio repositorio, ILogger<ReporteServicio> logger)
    {
        _repositorio = repositorio;
        _logger = logger;
    }

    /// <summary>Reporte 1: listado operativo de tickets.</summary>
    public Task<Resultado<IReadOnlyList<TicketReporte>>> ListarTicketsAsync(FiltroReporte filtro) =>
        EjecutarAsync("generar el listado operativo", async () =>
        {
            var errores = filtro.Validar();
            if (errores.Count > 0)
                return Resultado<IReadOnlyList<TicketReporte>>.Invalido(errores);

            return Resultado<IReadOnlyList<TicketReporte>>.Correcto(
                await _repositorio.ListarTicketsAsync(filtro.Normalizar()));
        });

    /// <summary>Reporte 2 (parte 1): resumen de atencion por responsable.</summary>
    public Task<Resultado<IReadOnlyList<ResumenTecnico>>> ResumenPorTecnicoAsync(FiltroReporte filtro) =>
        EjecutarAsync("generar el resumen por responsable", async () =>
        {
            var errores = filtro.Validar();
            if (errores.Count > 0)
                return Resultado<IReadOnlyList<ResumenTecnico>>.Invalido(errores);

            return Resultado<IReadOnlyList<ResumenTecnico>>.Correcto(
                await _repositorio.ResumenPorTecnicoAsync(filtro.Normalizar()));
        });

    /// <summary>Reporte 2 (parte 2): resumen de atencion por categoria.</summary>
    public Task<Resultado<IReadOnlyList<ResumenCategoria>>> ResumenPorCategoriaAsync(FiltroReporte filtro) =>
        EjecutarAsync("generar el resumen por categoría", async () =>
        {
            var errores = filtro.Validar();
            if (errores.Count > 0)
                return Resultado<IReadOnlyList<ResumenCategoria>>.Invalido(errores);

            return Resultado<IReadOnlyList<ResumenCategoria>>.Correcto(
                await _repositorio.ResumenPorCategoriaAsync(filtro.Normalizar()));
        });

    // Ejecuta una consulta y convierte los errores previsibles de acceso a datos en un Resultado de fallo.
    private async Task<Resultado<T>> EjecutarAsync<T>(string accion, Func<Task<Resultado<T>>> operacion)
    {
        try
        {
            return await operacion();
        }
        catch (Exception ex) when (ex is DbException or AccesoDatosException)
        {
            _logger.LogError(ex, "Error de acceso a datos al {Accion}", accion);
            return Resultado<T>.Fallo(
                $"Error al {accion}. Verifique que MySQL esté en ejecución y que la conexión esté bien configurada.");
        }
    }
}
