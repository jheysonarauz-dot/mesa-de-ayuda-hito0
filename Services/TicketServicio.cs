using System.Data.Common;
using MesaAyuda.Data;
using MesaAyuda.Models;

namespace MesaAyuda.Services;

/// <summary>
/// Logica de la aplicacion. Coordina el modelo (reglas) con el repositorio (datos)
/// y convierte los errores previsibles en un Resultado que la interfaz puede mostrar.
/// </summary>
public sealed class TicketServicio
{
    private readonly ITicketRepositorio _repositorio;
    private readonly ILogger<TicketServicio> _logger;

    public TicketServicio(ITicketRepositorio repositorio, ILogger<TicketServicio> logger)
    {
        _repositorio = repositorio;
        _logger = logger;
    }

    /// <summary>Lista tickets con los filtros indicados (estado, categoria y responsable).</summary>
    public Task<Resultado<IReadOnlyList<Ticket>>> ListarAsync(FiltroTickets filtro) =>
        EjecutarAsync("cargar los tickets", async () =>
        {
            if (!filtro.EsValido)
                return Resultado<IReadOnlyList<Ticket>>.Invalido(new[]
                {
                    "El filtro no es válido: no se puede pedir un responsable y \"sin asignar\" al mismo tiempo."
                });

            return Resultado<IReadOnlyList<Ticket>>.Correcto(await _repositorio.ListarAsync(filtro));
        });

    /// <summary>
    /// Sobrecarga de compatibilidad con la pantalla actual del Hito 2, que solo
    /// envia estado y categoria; internamente usa el mismo filtro.
    /// </summary>
    public Task<Resultado<IReadOnlyList<Ticket>>> ListarAsync(EstadoTicket? estado, int? categoriaId) =>
        ListarAsync(new FiltroTickets(Estado: estado, CategoriaId: categoriaId));

    public Task<Resultado<ConteoTickets>> ContarAsync() =>
        EjecutarAsync("calcular las cantidades", async () =>
            Resultado<ConteoTickets>.Correcto(await _repositorio.ContarAsync()));

    /// <summary>
    /// Categorias para los selectores de la pantalla actual. Se conserva el nombre
    /// "Proyectos" y el tipo Proyecto solo hasta integrar el modelo Categoria de Jheyson.
    /// </summary>
    public Task<Resultado<IReadOnlyList<Proyecto>>> ListarProyectosAsync() =>
        EjecutarAsync("cargar las categorías", async () =>
            Resultado<IReadOnlyList<Proyecto>>.Correcto(await _repositorio.ListarCategoriasAsync()));

    public Task<Resultado<Ticket>> ObtenerAsync(int id) =>
        EjecutarAsync("consultar el ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            return ticket is null
                ? Resultado<Ticket>.NoEncontrado($"El ticket #{id} ya no existe.")
                : Resultado<Ticket>.Correcto(ticket);
        });

    public Task<Resultado<int>> RegistrarAsync(string? titulo, string? descripcion, int categoriaId, string? prioridad) =>
        EjecutarAsync("registrar el ticket", async () =>
        {
            var errores = Ticket.Validar(titulo, descripcion, categoriaId, prioridad);
            if (errores.Count == 0 && !await _repositorio.ExisteCategoriaAsync(categoriaId))
                errores.Add("La categoría seleccionada no existe.");
            if (errores.Count > 0)
                return Resultado<int>.Invalido(errores);

            var ticket = Ticket.Crear(titulo, descripcion, categoriaId, prioridad);
            int id = await _repositorio.InsertarAsync(ticket);
            return Resultado<int>.Correcto(id, $"Ticket #{id} registrado correctamente.");
        });

    public Task<Resultado<int>> EditarAsync(int id, string? titulo, string? descripcion, int categoriaId, string? prioridad) =>
        EjecutarAsync("editar el ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado == EstadoTicket.Cerrado)
                return Resultado<int>.Invalido(new[]
                {
                    "El ticket está cerrado. Primero debe reabrirlo para editarlo."
                });

            var errores = Ticket.Validar(titulo, descripcion, categoriaId, prioridad);
            if (errores.Count == 0 && !await _repositorio.ExisteCategoriaAsync(categoriaId))
                errores.Add("La categoría seleccionada no existe.");
            if (errores.Count > 0)
                return Resultado<int>.Invalido(errores);

            try
            {
                ticket.Editar(titulo, descripcion, categoriaId, prioridad);   // el modelo aplica sus reglas
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            bool actualizado = await _repositorio.ActualizarAsync(ticket);
            if (actualizado)
                return Resultado<int>.Correcto(id, $"Ticket #{id} actualizado correctamente.");

            // Si el UPDATE no afecto filas puede ser porque el ticket desaparecio o porque
            // se cerro de forma concurrente entre la lectura y la escritura.
            var actual = await _repositorio.ObtenerPorIdAsync(id);
            return actual is null
                ? Resultado<int>.NoEncontrado($"Ticket #{id} ya no existe.")
                : actual.Estado == EstadoTicket.Cerrado
                    ? Resultado<int>.Invalido(new[]
                    {
                        "El ticket está cerrado. Primero debe reabrirlo para editarlo."
                    })
                    : Resultado<int>.Invalido(new[]
                    {
                        "El ticket cambió mientras se guardaba la edición. Recargue el ticket e intente de nuevo."
                    });
        });

    /// <summary>Abierto -> En proceso. Requiere motivo y deja historial.</summary>
    public Task<Resultado<int>> IniciarAsync(int id, string? motivo) =>
        CambiarEstadoAsync(id, EstadoTicket.EnProceso, motivo);

    /// <summary>
    /// Cierre temporalmente bloqueado. La regla definitiva exige que el tecnico asignado
    /// exista y este activo, y esa consulta depende del contrato de tecnicos de Jheyson.
    /// No se considera valido un cierre solo porque TecnicoId tenga valor: no se modifica
    /// el ticket ni se agrega historial. Se conserva la firma que usa la interfaz actual.
    /// </summary>
    public Task<Resultado<int>> CerrarAsync(int id, string? explicacion) =>
        EjecutarAsync("cerrar el ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado == EstadoTicket.Cerrado)
                return Resultado<int>.Invalido(new[] { "El ticket ya está cerrado." });

            _ = explicacion;   // la explicacion se usara como nota y motivo cuando se habilite el cierre
            return Resultado<int>.Invalido(new[]
            {
                "El cierre de tickets está bloqueado mientras no se integre la validación de que el técnico asignado esté activo. El ticket no fue modificado."
            });
        });

    /// <summary>Cerrado -> Abierto. Limpia solo el cierre vigente y deja historial.</summary>
    public Task<Resultado<int>> ReabrirAsync(int id, string? motivo) =>
        CambiarEstadoAsync(id, EstadoTicket.Abierto, motivo);

    /// <summary>Historial cronologico del ticket: solo se consulta, nunca se modifica.</summary>
    public Task<Resultado<IReadOnlyList<CambioEstado>>> ListarHistorialAsync(int ticketId) =>
        EjecutarAsync("cargar el historial del ticket", async () =>
        {
            if (await _repositorio.ObtenerPorIdAsync(ticketId) is null)
                return Resultado<IReadOnlyList<CambioEstado>>.NoEncontrado($"El ticket #{ticketId} ya no existe.");

            return Resultado<IReadOnlyList<CambioEstado>>.Correcto(
                await _repositorio.ListarHistorialAsync(ticketId));
        });

    /// <summary>Agrega un comentario a un ticket abierto o cerrado; no cambia su estado.</summary>
    public Task<Resultado<int>> AgregarComentarioAsync(int ticketId, string? texto) =>
        EjecutarAsync("registrar el comentario", async () =>
        {
            if (await _repositorio.ObtenerPorIdAsync(ticketId) is null)
                return Resultado<int>.NoEncontrado($"El ticket #{ticketId} ya no existe.");

            Comentario comentario;
            try
            {
                comentario = Comentario.Crear(ticketId, texto, DateTime.Now);
            }
            catch (ArgumentException ex)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            int id = await _repositorio.InsertarComentarioAsync(comentario);
            return Resultado<int>.Correcto(id, "Comentario agregado.");
        });

    /// <summary>Comentarios del ticket en orden cronologico.</summary>
    public Task<Resultado<IReadOnlyList<Comentario>>> ListarComentariosAsync(int ticketId) =>
        EjecutarAsync("cargar los comentarios del ticket", async () =>
        {
            if (await _repositorio.ObtenerPorIdAsync(ticketId) is null)
                return Resultado<IReadOnlyList<Comentario>>.NoEncontrado($"El ticket #{ticketId} ya no existe.");

            return Resultado<IReadOnlyList<Comentario>>.Correcto(
                await _repositorio.ListarComentariosAsync(ticketId));
        });

    // Eliminacion segura: solo se borra un ticket sin historial ni comentarios. El
    // repositorio comprueba y borra en una transaccion con bloqueo de la fila.
    public Task<Resultado<int>> EliminarAsync(int id) =>
        EjecutarAsync("eliminar el ticket", async () =>
        {
            var resultado = await _repositorio.EliminarAsync(id);
            switch (resultado)
            {
                case ResultadoEliminacion.Eliminado:
                    return Resultado<int>.Correcto(id, $"Ticket #{id} eliminado correctamente.");
                case ResultadoEliminacion.NoExiste:
                    return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");
                case ResultadoEliminacion.TieneHistorialOComentarios:
                    return Resultado<int>.Invalido(new[]
                    {
                        $"El ticket #{id} no se puede eliminar porque tiene historial o comentarios. Se conserva para mantener la trazabilidad."
                    });
                default:
                    _logger.LogError("La eliminación segura del ticket {TicketId} terminó con error de acceso a datos.", id);
                    return Resultado<int>.Fallo(
                        $"Error al eliminar el ticket #{id}. Verifique que MySQL esté en ejecución y que la conexión esté bien configurada.");
            }
        });

    /// <summary>
    /// Cambia el estado con las reglas del dominio y guarda estado + historial en una
    /// transaccion. Si el ticket cambio de estado mientras tanto, no se guarda nada.
    /// </summary>
    private Task<Resultado<int>> CambiarEstadoAsync(int id, EstadoTicket nuevoEstado, string? motivo) =>
        EjecutarAsync("cambiar el estado del ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado == nuevoEstado)
                return Resultado<int>.Invalido(new[]
                {
                    $"El ticket ya está en estado {ReglasEstado.AEtiqueta(nuevoEstado)}."
                });

            if (!ReglasEstado.EsTransicionPermitida(ticket.Estado, nuevoEstado))
                return Resultado<int>.Invalido(new[]
                {
                    $"No se permite cambiar de {ReglasEstado.AEtiqueta(ticket.Estado)} a {ReglasEstado.AEtiqueta(nuevoEstado)}."
                });

            CambioEstado cambio;
            try
            {
                cambio = CambioEstado.Crear(id, ticket.Estado, nuevoEstado, motivo, DateTime.Now);

                switch (nuevoEstado)
                {
                    case EstadoTicket.EnProceso:
                        ticket.IniciarAtencion();
                        break;
                    // Cerrado no pasa por aqui: CerrarAsync esta bloqueado hasta contar con
                    // la verificacion de tecnico activo del contrato de tecnicos.
                    case EstadoTicket.Abierto:
                        ticket.Reabrir();        // limpia fecha de cierre y nota vigentes
                        break;
                    default:
                        return Resultado<int>.Invalido(new[] { "El estado solicitado no es válido." });
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            bool aplicado = await _repositorio.AplicarCambioEstadoAsync(cambio, ticket.NotaResolucion, ticket.FechaCierre);
            if (!aplicado)
                return Resultado<int>.Invalido(new[]
                {
                    "El ticket cambió de estado mientras se procesaba la operación. Recargue el ticket e intente de nuevo."
                });

            return Resultado<int>.Correcto(id, MensajeDeCambio(id, nuevoEstado));
        });

    private static string MensajeDeCambio(int id, EstadoTicket nuevoEstado) => nuevoEstado switch
    {
        EstadoTicket.EnProceso => $"Ticket #{id} pasó a En proceso.",
        EstadoTicket.Abierto => $"Ticket #{id} reabierto correctamente.",
        _ => throw new InvalidOperationException("El cierre se atiende en CerrarAsync.")
    };

    // Ejecuta una operacion y convierte los errores previsibles de acceso a datos en un Resultado de fallo.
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
