using MesaAyuda.Models;
using MySqlConnector;

namespace MesaAyuda.Data;

/// <summary>
/// Acceso a datos con ADO.NET y MySQL. Todas las consultas usan parametros (@nombre):
/// los valores nunca se concatenan dentro del texto SQL.
/// </summary>
public sealed class TicketRepositorioMySql : ITicketRepositorio
{
    // Seleccion comun: une cada ticket con su categoria y, si tiene, con su tecnico.
    // La union con tecnicos es LEFT porque un ticket puede estar sin asignar.
    private const string SeleccionTickets = @"
        SELECT t.id, t.titulo, t.descripcion, t.categoria_id, c.nombre AS categoria_nombre,
               t.tecnico_id, te.nombre AS tecnico_nombre, te.especialidad AS tecnico_especialidad,
               te.activo AS tecnico_activo,
               t.prioridad, t.estado, t.fecha_creacion, t.fecha_cierre, t.nota_resolucion
        FROM tickets t
        INNER JOIN categorias c ON c.id = t.categoria_id
        LEFT JOIN tecnicos te ON te.id = t.tecnico_id";

    // Los textos de estado se toman de ReglasEstado: la base usa "En proceso" (con espacio).
    private static readonly string SqlConteo = $@"
        SELECT COUNT(*) AS total,
               COALESCE(SUM(estado = '{ReglasEstado.AbiertoBd}'), 0) AS abiertos,
               COALESCE(SUM(estado = '{ReglasEstado.EnProcesoBd}'), 0) AS en_proceso,
               COALESCE(SUM(estado = '{ReglasEstado.CerradoBd}'), 0) AS cerrados
        FROM tickets";

    private readonly string? _cadenaConexion;

    public TicketRepositorioMySql(IConfiguration configuracion)
    {
        _cadenaConexion = configuracion.GetConnectionString("MesaAyuda");
    }

    // Crea la conexion y la abre. Cada metodo la usa dentro de "await using", que la cierra al terminar.
    private async Task<MySqlConnection> AbrirConexionAsync()
    {
        if (string.IsNullOrWhiteSpace(_cadenaConexion))
            throw new AccesoDatosException("No hay cadena de conexión configurada (ConnectionStrings:MesaAyuda).");

        var conexion = new MySqlConnection(_cadenaConexion);
        try
        {
            await conexion.OpenAsync();
            return conexion;
        }
        catch (ArgumentException ex)
        {
            // La cadena de conexion tiene un formato incorrecto.
            await conexion.DisposeAsync();
            throw new AccesoDatosException("La cadena de conexión no es válida.", ex);
        }
        catch
        {
            await conexion.DisposeAsync();
            throw;
        }
    }

    // Convierte la fila actual del lector en un objeto Ticket.
    private static Ticket LeerTicket(MySqlDataReader lector)
    {
        return Ticket.Reconstruir(
            id: lector.GetInt32(lector.GetOrdinal("id")),
            titulo: lector.GetString(lector.GetOrdinal("titulo")),
            descripcion: lector.GetString(lector.GetOrdinal("descripcion")),
            proyectoId: lector.GetInt32(lector.GetOrdinal("categoria_id")),
            proyectoNombre: lector.GetString(lector.GetOrdinal("categoria_nombre")),
            prioridad: lector.GetString(lector.GetOrdinal("prioridad")),
            estado: LeerEstado(lector),
            fechaCreacion: lector.GetDateTime(lector.GetOrdinal("fecha_creacion")),
            notaResolucion: LeerTextoNulo(lector, "nota_resolucion"),
            tecnicoId: LeerEnteroNulo(lector, "tecnico_id"),
            tecnicoNombre: LeerTextoNulo(lector, "tecnico_nombre"),
            tecnicoEspecialidad: LeerTextoNulo(lector, "tecnico_especialidad"),
            fechaCierre: LeerFechaNula(lector, "fecha_cierre"),
            tecnicoActivo: LeerBooleanoNulo(lector, "tecnico_activo"));
    }

    // El estado se guarda con el texto del esquema ("En proceso"), no con el nombre del enum.
    private static EstadoTicket LeerEstado(MySqlDataReader lector, string columna = "estado")
    {
        string texto = lector.GetString(lector.GetOrdinal(columna));
        try
        {
            return ReglasEstado.DesdeTextoBd(texto);
        }
        catch (ArgumentException ex)
        {
            // Un valor inesperado en la base es un problema de datos, no de la consulta.
            throw new AccesoDatosException($"El estado \"{texto}\" guardado en la base no es válido.", ex);
        }
    }

    private static int? LeerEnteroNulo(MySqlDataReader lector, string columna)
    {
        int posicion = lector.GetOrdinal(columna);
        return lector.IsDBNull(posicion) ? null : lector.GetInt32(posicion);
    }

    private static string? LeerTextoNulo(MySqlDataReader lector, string columna)
    {
        int posicion = lector.GetOrdinal(columna);
        return lector.IsDBNull(posicion) ? null : lector.GetString(posicion);
    }

    private static DateTime? LeerFechaNula(MySqlDataReader lector, string columna)
    {
        int posicion = lector.GetOrdinal(columna);
        return lector.IsDBNull(posicion) ? null : lector.GetDateTime(posicion);
    }

    private static bool? LeerBooleanoNulo(MySqlDataReader lector, string columna)
    {
        int posicion = lector.GetOrdinal(columna);
        return lector.IsDBNull(posicion) ? null : Convert.ToInt32(lector.GetValue(posicion)) != 0;
    }

    public async Task<IReadOnlyList<Ticket>> ListarAsync(FiltroTickets filtro)
    {
        const string sql = SeleccionTickets + @"
            WHERE (@estado IS NULL OR t.estado = @estado)
              AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
              AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
              AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
            ORDER BY t.id DESC";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@estado",
            (object?)(filtro.Estado.HasValue ? ReglasEstado.ATextoBd(filtro.Estado.Value) : null) ?? DBNull.Value);
        comando.Parameters.AddWithValue("@categoria_id", (object?)filtro.CategoriaId ?? DBNull.Value);
        comando.Parameters.AddWithValue("@tecnico_id", (object?)filtro.TecnicoId ?? DBNull.Value);
        comando.Parameters.AddWithValue("@solo_sin_asignar", filtro.SoloSinAsignar ? 1 : 0);

        var tickets = new List<Ticket>();
        await using var lector = await comando.ExecuteReaderAsync();   // devuelve filas
        while (await lector.ReadAsync())
            tickets.Add(LeerTicket(lector));
        return tickets;
    }

    public async Task<Ticket?> ObtenerPorIdAsync(int id)
    {
        const string sql = SeleccionTickets + " WHERE t.id = @id";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@id", id);

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? LeerTicket(lector) : null;
    }

    public async Task<int> InsertarAsync(Ticket ticket)
    {
        const string sql = @"
            INSERT INTO tickets (titulo, descripcion, categoria_id, tecnico_id, prioridad, estado,
                                 fecha_creacion, fecha_cierre, nota_resolucion)
            VALUES (@titulo, @descripcion, @categoria_id, @tecnico_id, @prioridad, @estado,
                    @fecha_creacion, @fecha_cierre, @nota_resolucion)";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        AgregarParametrosDeTicket(comando, ticket);
        comando.Parameters.AddWithValue("@tecnico_id", (object?)ticket.TecnicoId ?? DBNull.Value);
        comando.Parameters.AddWithValue("@fecha_creacion", ticket.FechaCreacion);

        await comando.ExecuteNonQueryAsync();   // no devuelve filas: solo inserta
        return (int)comando.LastInsertedId;     // ID generado por AUTO_INCREMENT
    }

    // Edicion de los campos permitidos. No toca estado, cierre, nota, fecha de creacion,
    // identificador ni asignacion de tecnico: esos datos se conservan tal como estan.
    // El WHERE exige que el ticket siga sin estar cerrado para no modificar uno que se
    // haya cerrado de forma concurrente despues de la comprobacion del servicio.
    public async Task<bool> ActualizarAsync(Ticket ticket)
    {
        const string sql = @"
            UPDATE tickets
            SET titulo = @titulo, descripcion = @descripcion, categoria_id = @categoria_id,
                prioridad = @prioridad
            WHERE id = @id AND estado <> @estado_cerrado";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@titulo", ticket.Titulo);
        comando.Parameters.AddWithValue("@descripcion", ticket.Descripcion);
        comando.Parameters.AddWithValue("@categoria_id", ticket.CategoriaId);
        comando.Parameters.AddWithValue("@prioridad", ticket.Prioridad);
        comando.Parameters.AddWithValue("@id", ticket.Id);
        comando.Parameters.AddWithValue("@estado_cerrado", ReglasEstado.CerradoBd);

        int filas = await comando.ExecuteNonQueryAsync();   // cantidad de filas afectadas
        return filas > 0;
    }

    // Eliminacion segura: bloquea la fila del ticket (FOR UPDATE) dentro de una transaccion,
    // comprueba que no tenga historial ni comentarios y solo entonces lo borra.
    // No modifica cambios_estado ni comentarios; las FK RESTRICT siguen como ultima defensa.
    public async Task<ResultadoEliminacion> EliminarAsync(int id)
    {
        const string sqlBloquear = "SELECT id FROM tickets WHERE id = @id FOR UPDATE";
        const string sqlRelacionados = @"
            SELECT (SELECT COUNT(*) FROM cambios_estado WHERE ticket_id = @id)
                 + (SELECT COUNT(*) FROM comentarios WHERE ticket_id = @id) AS relacionados";
        const string sqlEliminar = "DELETE FROM tickets WHERE id = @id";

        await using var conexion = await AbrirConexionAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();

        try
        {
            await using (var comando = new MySqlCommand(sqlBloquear, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@id", id);
                object? existente = await comando.ExecuteScalarAsync();
                if (existente is null)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoEliminacion.NoExiste;
                }
            }

            await using (var comando = new MySqlCommand(sqlRelacionados, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@id", id);
                long relacionados = Convert.ToInt64(await comando.ExecuteScalarAsync());
                if (relacionados > 0)
                {
                    await transaccion.RollbackAsync();
                    return ResultadoEliminacion.TieneHistorialOComentarios;
                }
            }

            await using (var comando = new MySqlCommand(sqlEliminar, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@id", id);
                await comando.ExecuteNonQueryAsync();
            }

            await transaccion.CommitAsync();
            return ResultadoEliminacion.Eliminado;
        }
        catch
        {
            // Si la conexion ya se perdio, el rollback puede fallar; prevalece el resultado Error.
            try { await transaccion.RollbackAsync(); } catch { }
            return ResultadoEliminacion.Error;
        }
    }

    // Cambia el estado y agrega el historial dentro de una transaccion: si algo falla,
    // no queda ni el estado nuevo sin historial ni un historial sin estado.
    // El UPDATE exige el estado anterior para detectar cambios concurrentes.
    public async Task<bool> AplicarCambioEstadoAsync(CambioEstado cambio, string? notaResolucion, DateTime? fechaCierre)
    {
        const string sqlEstado = @"
            UPDATE tickets
            SET estado = @estado_nuevo, fecha_cierre = @fecha_cierre, nota_resolucion = @nota_resolucion
            WHERE id = @ticket_id AND estado = @estado_anterior";

        const string sqlHistorial = @"
            INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
            VALUES (@ticket_id, @estado_anterior, @estado_nuevo, @fecha_cambio, @motivo)";

        await using var conexion = await AbrirConexionAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();

        try
        {
            await using (var comando = new MySqlCommand(sqlEstado, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@fecha_cierre", (object?)fechaCierre ?? DBNull.Value);
                comando.Parameters.AddWithValue("@nota_resolucion", (object?)notaResolucion ?? DBNull.Value);
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));

                int filas = await comando.ExecuteNonQueryAsync();
                if (filas == 0)
                {
                    // El ticket ya no estaba en el estado esperado: no se toca el historial.
                    await transaccion.RollbackAsync();
                    return false;
                }
            }

            await using (var comando = new MySqlCommand(sqlHistorial, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@fecha_cambio", cambio.FechaCambio);
                comando.Parameters.AddWithValue("@motivo", cambio.Motivo);

                await comando.ExecuteNonQueryAsync();
            }

            await transaccion.CommitAsync();
            return true;
        }
        catch
        {
            // Si la conexion ya se perdio, el rollback puede fallar; se conserva el error original.
            try { await transaccion.RollbackAsync(); } catch { }
            throw;
        }
    }

    // Asigna, cambia o retira (null) el responsable. La condicion exige que el ticket
    // siga abierto o en proceso y que el tecnico nuevo exista y este activo. La lectura
    // posterior distingue el caso "misma asignacion" (0 filas) de un fallo real.
    public async Task<bool> ActualizarAsignacionAsync(int ticketId, int? tecnicoId)
    {
        const string sql = @"
            UPDATE tickets
            SET tecnico_id = @tecnico_id
            WHERE id = @ticket_id
              AND estado <> @estado_cerrado
              AND (@tecnico_id IS NULL OR @tecnico_id IN (
                    SELECT id FROM tecnicos WHERE activo = 1))";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ticket_id", ticketId);
        comando.Parameters.AddWithValue("@tecnico_id", (object?)tecnicoId ?? DBNull.Value);
        comando.Parameters.AddWithValue("@estado_cerrado", ReglasEstado.CerradoBd);

        int filas = await comando.ExecuteNonQueryAsync();
        if (filas > 0)
            return true;

        // Si se repite la misma asignacion, MySQL puede informar 0 filas afectadas.
        const string sqlComprobar = "SELECT estado, tecnico_id FROM tickets WHERE id = @ticket_id";
        await using var comprobar = new MySqlCommand(sqlComprobar, conexion);
        comprobar.Parameters.AddWithValue("@ticket_id", ticketId);
        await using var lector = await comprobar.ExecuteReaderAsync();
        if (!await lector.ReadAsync())
            return false;

        if (lector.GetString(lector.GetOrdinal("estado")) == ReglasEstado.CerradoBd)
            return false;

        int? actual = lector.IsDBNull(lector.GetOrdinal("tecnico_id"))
            ? null
            : lector.GetInt32(lector.GetOrdinal("tecnico_id"));
        return actual == tecnicoId;
    }

    // Cierre atomico: el WHERE exige el estado anterior, el mismo tecnico y que siga
    // activo. El estado, la fecha, la nota y el historial se guardan en una transaccion.
    public async Task<bool> AplicarCierreAsync(CambioEstado cambio, string notaResolucion, DateTime fechaCierre, int tecnicoId)
    {
        const string sqlEstado = @"
            UPDATE tickets
            SET estado = @estado_nuevo, fecha_cierre = @fecha_cierre, nota_resolucion = @nota_resolucion
            WHERE id = @ticket_id
              AND estado = @estado_anterior
              AND tecnico_id = @tecnico_id
              AND tecnico_id IN (SELECT id FROM tecnicos WHERE activo = 1)";

        const string sqlHistorial = @"
            INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
            VALUES (@ticket_id, @estado_anterior, @estado_nuevo, @fecha_cambio, @motivo)";

        await using var conexion = await AbrirConexionAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();

        try
        {
            await using (var comando = new MySqlCommand(sqlEstado, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@fecha_cierre", fechaCierre);
                comando.Parameters.AddWithValue("@nota_resolucion", notaResolucion);
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));
                comando.Parameters.AddWithValue("@tecnico_id", tecnicoId);

                int filas = await comando.ExecuteNonQueryAsync();
                if (filas == 0)
                {
                    await transaccion.RollbackAsync();
                    return false;
                }
            }

            await using (var comando = new MySqlCommand(sqlHistorial, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@fecha_cambio", cambio.FechaCambio);
                comando.Parameters.AddWithValue("@motivo", cambio.Motivo);

                await comando.ExecuteNonQueryAsync();
            }

            await transaccion.CommitAsync();
            return true;
        }
        catch
        {
            try { await transaccion.RollbackAsync(); } catch { }
            throw;
        }
    }

    // Reapertura atomica: limpia el cierre y conserva al tecnico solo si sigue activo.
    // Si el tecnico indicado ya no existe o esta inactivo, deja tecnico_id en NULL.
    public async Task<bool> AplicarReaperturaAsync(CambioEstado cambio, int? tecnicoId)
    {
        const string sqlEstado = @"
            UPDATE tickets
            SET estado = @estado_nuevo,
                fecha_cierre = NULL,
                nota_resolucion = NULL,
                tecnico_id = CASE
                    WHEN @tecnico_id IS NULL THEN NULL
                    WHEN @tecnico_id IN (SELECT id FROM tecnicos WHERE activo = 1) THEN @tecnico_id
                    ELSE NULL
                END
            WHERE id = @ticket_id AND estado = @estado_anterior";

        const string sqlHistorial = @"
            INSERT INTO cambios_estado (ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo)
            VALUES (@ticket_id, @estado_anterior, @estado_nuevo, @fecha_cambio, @motivo)";

        await using var conexion = await AbrirConexionAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();

        try
        {
            await using (var comando = new MySqlCommand(sqlEstado, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));
                comando.Parameters.AddWithValue("@tecnico_id", (object?)tecnicoId ?? DBNull.Value);

                int filas = await comando.ExecuteNonQueryAsync();
                if (filas == 0)
                {
                    await transaccion.RollbackAsync();
                    return false;
                }
            }

            await using (var comando = new MySqlCommand(sqlHistorial, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@ticket_id", cambio.TicketId);
                comando.Parameters.AddWithValue("@estado_anterior", ReglasEstado.ATextoBd(cambio.EstadoAnterior));
                comando.Parameters.AddWithValue("@estado_nuevo", ReglasEstado.ATextoBd(cambio.EstadoNuevo));
                comando.Parameters.AddWithValue("@fecha_cambio", cambio.FechaCambio);
                comando.Parameters.AddWithValue("@motivo", cambio.Motivo);

                await comando.ExecuteNonQueryAsync();
            }

            await transaccion.CommitAsync();
            return true;
        }
        catch
        {
            try { await transaccion.RollbackAsync(); } catch { }
            throw;
        }
    }

    public async Task<IReadOnlyList<CambioEstado>> ListarHistorialAsync(int ticketId)
    {
        const string sql = @"
            SELECT id, ticket_id, estado_anterior, estado_nuevo, fecha_cambio, motivo
            FROM cambios_estado
            WHERE ticket_id = @ticket_id
            ORDER BY fecha_cambio, id";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ticket_id", ticketId);

        var historial = new List<CambioEstado>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            historial.Add(new CambioEstado(
                Id: lector.GetInt32(lector.GetOrdinal("id")),
                TicketId: lector.GetInt32(lector.GetOrdinal("ticket_id")),
                EstadoAnterior: LeerEstado(lector, "estado_anterior"),
                EstadoNuevo: LeerEstado(lector, "estado_nuevo"),
                FechaCambio: lector.GetDateTime(lector.GetOrdinal("fecha_cambio")),
                Motivo: lector.GetString(lector.GetOrdinal("motivo"))));
        }
        return historial;
    }

    public async Task<int> InsertarComentarioAsync(Comentario comentario)
    {
        const string sql = @"
            INSERT INTO comentarios (ticket_id, texto, fecha_comentario)
            VALUES (@ticket_id, @texto, @fecha_comentario)";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ticket_id", comentario.TicketId);
        comando.Parameters.AddWithValue("@texto", comentario.Texto);
        comando.Parameters.AddWithValue("@fecha_comentario", comentario.FechaComentario);

        await comando.ExecuteNonQueryAsync();
        return (int)comando.LastInsertedId;
    }

    public async Task<IReadOnlyList<Comentario>> ListarComentariosAsync(int ticketId)
    {
        const string sql = @"
            SELECT id, ticket_id, texto, fecha_comentario
            FROM comentarios
            WHERE ticket_id = @ticket_id
            ORDER BY fecha_comentario, id";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ticket_id", ticketId);

        var comentarios = new List<Comentario>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            comentarios.Add(new Comentario(
                Id: lector.GetInt32(lector.GetOrdinal("id")),
                TicketId: lector.GetInt32(lector.GetOrdinal("ticket_id")),
                Texto: lector.GetString(lector.GetOrdinal("texto")),
                FechaComentario: lector.GetDateTime(lector.GetOrdinal("fecha_comentario"))));
        }
        return comentarios;
    }

    public async Task<ConteoTickets> ContarAsync()
    {
        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(SqlConteo, conexion);

        await using var lector = await comando.ExecuteReaderAsync();
        await lector.ReadAsync();
        return new ConteoTickets(
            total: Convert.ToInt32(lector.GetValue(0)),
            abiertos: Convert.ToInt32(lector.GetValue(1)),
            enProceso: Convert.ToInt32(lector.GetValue(2)),
            cerrados: Convert.ToInt32(lector.GetValue(3)));
    }

    public async Task<IReadOnlyList<Proyecto>> ListarCategoriasAsync()
    {
        const string sql = "SELECT id, nombre FROM categorias ORDER BY nombre";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);

        var categorias = new List<Proyecto>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
            categorias.Add(new Proyecto(lector.GetInt32(0), lector.GetString(1)));
        return categorias;
    }

    public async Task<bool> ExisteCategoriaAsync(int categoriaId)
    {
        const string sql = "SELECT COUNT(*) FROM categorias WHERE id = @id";

        await using var conexion = await AbrirConexionAsync();
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@id", categoriaId);

        object? resultado = await comando.ExecuteScalarAsync();   // devuelve un solo valor
        return Convert.ToInt32(resultado) > 0;
    }

    // Parametros que comparten el INSERT y el UPDATE. El estado se guarda con el texto
    // exacto que exige el esquema, nunca con ToString() del enum.
    private static void AgregarParametrosDeTicket(MySqlCommand comando, Ticket ticket)
    {
        comando.Parameters.AddWithValue("@titulo", ticket.Titulo);
        comando.Parameters.AddWithValue("@descripcion", ticket.Descripcion);
        comando.Parameters.AddWithValue("@categoria_id", ticket.CategoriaId);
        comando.Parameters.AddWithValue("@prioridad", ticket.Prioridad);
        comando.Parameters.AddWithValue("@estado", ReglasEstado.ATextoBd(ticket.Estado));
        comando.Parameters.AddWithValue("@nota_resolucion", (object?)ticket.NotaResolucion ?? DBNull.Value);
        comando.Parameters.AddWithValue("@fecha_cierre", (object?)ticket.FechaCierre ?? DBNull.Value);
    }
}
