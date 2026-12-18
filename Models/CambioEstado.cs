namespace MesaAyuda.Models;

/// <summary>
/// Registro de un cambio de estado. Es parte del historial: solo se agrega y
/// nunca se edita ni se elimina.
/// </summary>
public sealed record CambioEstado(
    int Id,
    int TicketId,
    EstadoTicket EstadoAnterior,
    EstadoTicket EstadoNuevo,
    DateTime FechaCambio,
    string Motivo)
{
    public const int LongitudMaximaMotivo = 500;

    /// <summary>
    /// Crea un cambio nuevo (Id = 0) validando que el motivo sea obligatorio y
    /// que la transicion pertenezca a la matriz aprobada.
    /// </summary>
    public static CambioEstado Crear(
        int ticketId,
        EstadoTicket estadoAnterior,
        EstadoTicket estadoNuevo,
        string? motivo,
        DateTime fechaCambio)
    {
        if (ticketId <= 0)
            throw new ArgumentException("El ticket del cambio no es válido.", nameof(ticketId));

        if (estadoAnterior == estadoNuevo)
            throw new ArgumentException("El estado nuevo debe ser distinto del anterior.", nameof(estadoNuevo));

        if (!ReglasEstado.EsTransicionPermitida(estadoAnterior, estadoNuevo))
            throw new ArgumentException(
                $"No se permite cambiar de {ReglasEstado.AEtiqueta(estadoAnterior)} a {ReglasEstado.AEtiqueta(estadoNuevo)}.",
                nameof(estadoNuevo));

        if (string.IsNullOrWhiteSpace(motivo))
            throw new ArgumentException("Debe indicar un motivo para el cambio de estado.", nameof(motivo));

        string motivoLimpio = motivo.Trim();
        if (motivoLimpio.Length > LongitudMaximaMotivo)
            throw new ArgumentException(
                $"El motivo no puede superar {LongitudMaximaMotivo} caracteres.",
                nameof(motivo));

        return new CambioEstado(0, ticketId, estadoAnterior, estadoNuevo, fechaCambio, motivoLimpio);
    }
}
