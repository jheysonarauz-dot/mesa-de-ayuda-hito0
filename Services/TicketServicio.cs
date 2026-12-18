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
    private readonly ITecnicoRepositorio _tecnicoRepositorio;
    private readonly ILogger<TicketServicio> _logger;

    public TicketServicio(ITicketRepositorio repositorio, ITecnicoRepositorio tecnicoRepositorio, ILogger<TicketServicio> logger)
    {
        _repositorio = repositorio;
        _tecnicoRepositorio = tecnicoRepositorio;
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

    /// <summary>
    /// Tecnicos para los selectores de la pantalla de tickets. Con soloActivos = true
    /// devuelve unicamente los que pueden recibir nuevas asignaciones.
    /// </summary>
    public Task<Resultado<IReadOnlyList<Tecnico>>> ListarTecnicosAsync(bool soloActivos = false) =>
        EjecutarAsync("cargar los técnicos", async () =>
            Resultado<IReadOnlyList<Tecnico>>.Correcto(await _tecnicoRepositorio.ListarAsync(soloActivos)));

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
    /// Cierra el ticket. Exige un tecnico asignado que siga activo y una explicacion de
    /// resolucion. El estado, la fecha, la nota y el historial se guardan en una transaccion.
    /// </summary>
    public Task<Resultado<int>> CerrarAsync(int id, string? explicacion) =>
        EjecutarAsync("cerrar el ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado == EstadoTicket.Cerrado)
                return Resultado<int>.Invalido(new[] { "El ticket ya está cerrado." });

            if (!ticket.TecnicoId.HasValue)
                return Resultado<int>.Invalido(new[]
                {
                    "Debe asignar un técnico activo antes de cerrar el ticket."
                });

            var tecnico = await _tecnicoRepositorio.ObtenerPorIdAsync(ticket.TecnicoId.Value);
            if (tecnico is null || !tecnico.Activo)
                return Resultado<int>.Invalido(new[]
                {
                    "El técnico asignado ya no existe o está inactivo. Asigne un técnico activo antes de cerrar."
                });

            CambioEstado cambio;
            try
            {
                // La explicacion de resolucion se usa tambien como motivo del historial.
                cambio = CambioEstado.Crear(id, ticket.Estado, EstadoTicket.Cerrado, explicacion, DateTime.Now);
                ticket.Cerrar(explicacion);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            bool aplicado = await _repositorio.AplicarCierreAsync(
                cambio,
                ticket.NotaResolucion!,
                ticket.FechaCierre!.Value,
                ticket.TecnicoId.Value);

            if (!aplicado)
                return Resultado<int>.Invalido(new[]
                {
                    "El ticket cambió de estado o el técnico dejó de estar activo mientras se procesaba el cierre. Recargue el ticket e intente de nuevo."
                });

            return Resultado<int>.Correcto(id, $"Ticket #{id} cerrado correctamente.");
        });

    /// <summary>
    /// Cerrado -> Abierto. Exige motivo y conserva el tecnico si sigue activo. Si esta
    /// inactivo o ya no existe, retira la asignacion y lo informa. El cambio de estado,
    /// la limpieza del cierre, la asignacion y el historial se guardan en una transaccion.
    /// </summary>
    public Task<Resultado<int>> ReabrirAsync(int id, string? motivo) =>
        EjecutarAsync("reabrir el ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado != EstadoTicket.Cerrado)
                return Resultado<int>.Invalido(new[] { "Solo se puede reabrir un ticket cerrado." });

            CambioEstado cambio;
            try
            {
                cambio = CambioEstado.Crear(id, ticket.Estado, EstadoTicket.Abierto, motivo, DateTime.Now);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            bool retirarAsignacion = false;
            if (ticket.TecnicoId.HasValue)
            {
                var tecnico = await _tecnicoRepositorio.ObtenerPorIdAsync(ticket.TecnicoId.Value);
                retirarAsignacion = tecnico is null || !tecnico.Activo;
            }

            ticket.Reabrir();
            if (retirarAsignacion)
                ticket.RetirarTecnico();

            bool aplicado = await _repositorio.AplicarReaperturaAsync(cambio, ticket.TecnicoId);
            if (!aplicado)
                return Resultado<int>.Invalido(new[]
                {
                    "El ticket cambió de estado mientras se procesaba la reapertura. Recargue el ticket e intente de nuevo."
                });

            return Resultado<int>.Correcto(id, retirarAsignacion
                ? $"Ticket #{id} reabierto. Se retiró la asignación porque el técnico estaba inactivo o ya no existe."
                : $"Ticket #{id} reabierto correctamente.");
        });

    /// <summary>
    /// Asigna, cambia o retira (tecnicoId = null) el responsable de un ticket abierto o
    /// en proceso. Solo acepta tecnicos existentes y activos para nuevas asignaciones.
    /// </summary>
    public Task<Resultado<int>> AsignarTecnicoAsync(int id, int? tecnicoId) =>
        EjecutarAsync("asignar el técnico al ticket", async () =>
        {
            var ticket = await _repositorio.ObtenerPorIdAsync(id);
            if (ticket is null)
                return Resultado<int>.NoEncontrado($"El ticket #{id} ya no existe.");

            if (ticket.Estado == EstadoTicket.Cerrado)
                return Resultado<int>.Invalido(new[]
                {
                    "El ticket está cerrado. Primero debe reabrirlo para cambiar la asignación."
                });

            if (!tecnicoId.HasValue)
            {
                if (!ticket.TecnicoId.HasValue)
                    return Resultado<int>.Correcto(id, $"El ticket #{id} ya está sin asignar.");

                try
                {
                    ticket.RetirarTecnico();
                }
                catch (InvalidOperationException ex)
                {
                    return Resultado<int>.Invalido(new[] { ex.Message });
                }

                bool retirado = await _repositorio.ActualizarAsignacionAsync(id, null);
                return retirado
                    ? Resultado<int>.Correcto(id, $"Se retiró la asignación del ticket #{id}.")
                    : Resultado<int>.Invalido(new[]
                    {
                        "El ticket cambió mientras se retiraba la asignación. Recargue el ticket e intente de nuevo."
                    });
            }

            if (tecnicoId.Value <= 0)
                return Resultado<int>.Invalido(new[] { "El técnico seleccionado no es válido." });

            var tecnico = await _tecnicoRepositorio.ObtenerPorIdAsync(tecnicoId.Value);
            if (tecnico is null)
                return Resultado<int>.Invalido(new[] { "El técnico seleccionado no existe." });

            if (!tecnico.Activo)
                return Resultado<int>.Invalido(new[]
                {
                    "Solo se pueden asignar técnicos activos. Seleccione un técnico activo."
                });

            if (ticket.TecnicoId == tecnico.Id)
                return Resultado<int>.Correcto(id, $"El ticket #{id} ya tiene asignado a {tecnico.Nombre}.");

            try
            {
                ticket.AsignarTecnico(tecnico.Id, tecnico.Nombre, tecnico.Especialidad);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return Resultado<int>.Invalido(new[] { ex.Message });
            }

            bool actualizado = await _repositorio.ActualizarAsignacionAsync(id, tecnico.Id);
            return actualizado
                ? Resultado<int>.Correcto(id, $"Ticket #{id} asignado a {tecnico.Nombre}.")
                : Resultado<int>.Invalido(new[]
                {
                    "El ticket cambió de estado o el técnico dejó de estar activo mientras se guardaba la asignación. Recargue el ticket e intente de nuevo."
                });
        });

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
    /// Inicia la atencion: Abierto -> En proceso, con motivo e historial atomicos.
    /// El cierre y la reapertura no pasan por este metodo.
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
                    default:
                        // El cierre y la reapertura tienen flujos propios porque deben
                        // validar la asignacion del tecnico en la misma transaccion.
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
        _ => throw new InvalidOperationException("El cierre y la reapertura se atienden en sus propios metodos.")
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
