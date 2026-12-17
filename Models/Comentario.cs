namespace MesaAyuda.Models;

/// <summary>
/// Comentario de atencion de un ticket. No cambia el estado del ticket y no se
/// edita ni se elimina.
/// </summary>
public sealed record Comentario(
    int Id,
    int TicketId,
    string Texto,
    DateTime FechaComentario)
{
    public const int LongitudMaximaTexto = 1000;

    /// <summary>Crea un comentario nuevo (Id = 0) con el texto validado y normalizado.</summary>
    public static Comentario Crear(int ticketId, string? texto, DateTime fechaComentario)
    {
        if (ticketId <= 0)
            throw new ArgumentException("El ticket del comentario no es válido.", nameof(ticketId));

        if (string.IsNullOrWhiteSpace(texto))
            throw new ArgumentException("El comentario no puede estar vacío.", nameof(texto));

        string textoLimpio = texto.Trim();
        if (textoLimpio.Length > LongitudMaximaTexto)
            throw new ArgumentException(
                $"El comentario no puede superar {LongitudMaximaTexto} caracteres.",
                nameof(texto));

        return new Comentario(0, ticketId, textoLimpio, fechaComentario);
    }
}
