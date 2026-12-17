using MesaAyuda.Models;

namespace MesaAyuda.Data;

/// <summary>
/// Contrato de acceso a datos. El servicio y la interfaz dependen de este contrato,
/// no de MySQL: asi cada capa usa a la otra sin conocer sus detalles internos.
/// </summary>
public interface ITicketRepositorio
{
    /// <summary>Lista tickets aplicando los filtros indicados (estado, categoria o tecnico).</summary>
    Task<IReadOnlyList<Ticket>> ListarAsync(FiltroTickets filtro);
    Task<Ticket?> ObtenerPorIdAsync(int id);
    Task<int> InsertarAsync(Ticket ticket);
    Task<bool> ActualizarAsync(Ticket ticket);

    /// <summary>
    /// Elimina un ticket solo si no tiene historial ni comentarios. La comprobacion y el
    /// borrado se hacen en una transaccion con bloqueo de la fila del ticket.
    /// Devuelve un resultado diferenciado: eliminado, inexistente, protegido o error.
    /// </summary>
    Task<ResultadoEliminacion> EliminarAsync(int id);

    /// <summary>
    /// Aplica un cambio de estado y agrega su fila al historial en una misma transaccion.
    /// Devuelve false si el ticket ya no estaba en el estado anterior (cambio concurrente),
    /// en cuyo caso no se guarda nada.
    /// </summary>
    Task<bool> AplicarCambioEstadoAsync(CambioEstado cambio, string? notaResolucion, DateTime? fechaCierre);

    /// <summary>Historial de cambios del ticket, en orden cronologico (solo lectura).</summary>
    Task<IReadOnlyList<CambioEstado>> ListarHistorialAsync(int ticketId);

    /// <summary>Agrega un comentario al ticket. No cambia su estado.</summary>
    Task<int> InsertarComentarioAsync(Comentario comentario);

    /// <summary>Comentarios del ticket, en orden cronologico (solo lectura).</summary>
    Task<IReadOnlyList<Comentario>> ListarComentariosAsync(int ticketId);

    /// <summary>Cantidades del conjunto completo de tickets: no reciben filtros a proposito.</summary>
    Task<ConteoTickets> ContarAsync();

    /// <summary>
    /// Categorias disponibles para los selectores. Devuelve el record <see cref="Proyecto"/>
    /// (Id, Nombre) como contenedor temporal mientras se integra el modelo Categoria
    /// de Jheyson; la consulta se hace contra la tabla categorias.
    /// </summary>
    Task<IReadOnlyList<Proyecto>> ListarCategoriasAsync();

    /// <summary>Comprueba que la categoria exista en la base antes de guardar un ticket.</summary>
    Task<bool> ExisteCategoriaAsync(int categoriaId);
}
