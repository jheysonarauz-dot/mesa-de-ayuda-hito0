namespace MesaAyuda.Models;

/// <summary>
/// Resultado de intentar eliminar un ticket. Distingue el exito del rechazo
/// por conservacion (historial o comentarios) y de un error de ejecucion.
/// </summary>
public enum ResultadoEliminacion
{
    Eliminado,
    NoExiste,
    TieneHistorialOComentarios,
    Error
}
