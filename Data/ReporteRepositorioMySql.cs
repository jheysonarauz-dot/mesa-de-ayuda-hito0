using MesaAyuda.Models;
using MySqlConnector;

namespace MesaAyuda.Data;

/// <summary>
/// Consultas de datos de los reportes (contrato IReporteRepositorio).
/// El filtro llega ya validado y normalizado por ReporteServicio; las fechas se comparan por dÃ­a
/// natural sobre la fecha de creaciÃ³n del ticket (Desde y Hasta inclusivos).
/// </summary>
public sealed class ReporteRepositorioMySql : IReporteRepositorio
{
    // Condiciones de filtro aplicadas sobre el alias Â«tÂ» (tickets). Los parÃ¡metros siempre se envÃ­an.
    private const string CondicionesTicket = @"
        (@desde IS NULL OR t.fecha_creacion >= @desde)
        AND (@hasta_exclusivo IS NULL OR t.fecha_creacion < @hasta_exclusivo)
        AND (@estado IS NULL OR t.estado = @estado)
        AND (@categoria_id IS NULL OR t.categoria_id = @categoria_id)
        AND (@prioridad IS NULL OR t.prioridad = @prioridad)";

    private const string ConteosPorEstado = @"
        COUNT(t.id) AS total,
        COALESCE(SUM(t.estado = 'Abierto'), 0) AS abiertos,
        COALESCE(SUM(t.estado = 'En proceso'), 0) AS en_proceso,
        COALESCE(SUM(t.estado = 'Cerrado'), 0) AS cerrados";

    private readonly string? _cadenaConexion;

    public ReporteRepositorioMySql(IConfiguration configuracion)
    {
        _cadenaConexion = configuracion.GetConnectionString("MesaAyuda");
    }

    public Task<IReadOnlyList<TicketReporte>> ListarTicketsAsync(FiltroReporte filtro) =>
        EjecutarAsync("el listado de tickets", async conexion =>
        {
            const string sql = @"
                SELECT t.id, t.titulo, c.nombre AS categoria,
                       te.nombre AS tecnico, te.especialidad,
                       t.prioridad, t.estado, t.fecha_creacion, t.fecha_cierre
                FROM tickets t
                INNER JOIN categorias c ON c.id = t.categoria_id
                LEFT JOIN tecnicos te ON te.id = t.tecnico_id
                WHERE " + CondicionesTicket + @"
                  AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
                  AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
                ORDER BY t.fecha_creacion ASC, t.id ASC";

            await using var cmd = Comando(conexion, sql, filtro);
            var lista = new List<TicketReporte>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(new TicketReporte(
                    reader.GetInt32(reader.GetOrdinal("id")),
                    reader.GetString(reader.GetOrdinal("titulo")),
                    reader.GetString(reader.GetOrdinal("categoria")),
                    TextoONulo(reader, "tecnico"),
                    TextoONulo(reader, "especialidad"),
                    reader.GetString(reader.GetOrdinal("prioridad")),
                    EstadoDesdeBd(reader.GetString(reader.GetOrdinal("estado"))),
                    reader.GetDateTime(reader.GetOrdinal("fecha_creacion")),
                    FechaONula(reader, "fecha_cierre")));
            }
            return (IReadOnlyList<TicketReporte>)lista;
        });

    // Todos los tÃ©cnicos (activos, inactivos y sin tickets). El filtro se aplica a los tickets contabilizados;
    // con TecnicoId solo se devuelve ese tÃ©cnico. Con SoloSinAsignar ningÃºn ticket es de un tÃ©cnico: conteos en cero.
    public Task<IReadOnlyList<ResumenTecnico>> ResumenPorTecnicoAsync(FiltroReporte filtro) =>
        EjecutarAsync("el resumen por responsable", async conexion =>
        {
            const string sql = @"
                SELECT te.id, te.nombre, te.especialidad, te.activo, " + ConteosPorEstado + @"
                FROM tecnicos te
                LEFT JOIN tickets t ON t.tecnico_id = te.id
                     AND @solo_sin_asignar = 0
                     AND " + CondicionesTicket + @"
                WHERE (@tecnico_id IS NULL OR te.id = @tecnico_id)
                GROUP BY te.id, te.nombre, te.especialidad, te.activo
                ORDER BY te.nombre ASC, te.id ASC";

            await using var cmd = Comando(conexion, sql, filtro);
            var lista = new List<ResumenTecnico>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(new ResumenTecnico(
                    reader.GetInt32(reader.GetOrdinal("id")),
                    reader.GetString(reader.GetOrdinal("nombre")),
                    reader.GetString(reader.GetOrdinal("especialidad")),
                    reader.GetBoolean(reader.GetOrdinal("activo")),
                    Entero(reader, "total"),
                    Entero(reader, "abiertos"),
                    Entero(reader, "en_proceso"),
                    Entero(reader, "cerrados")));
            }
            return (IReadOnlyList<ResumenTecnico>)lista;
        });

    // Todas las categorÃ­as; el filtro se aplica a los tickets contabilizados y con CategoriaId solo se devuelve esa.
    // SinAsignar cuenta los tickets contabilizados que no tienen tÃ©cnico.
    public Task<IReadOnlyList<ResumenCategoria>> ResumenPorCategoriaAsync(FiltroReporte filtro) =>
        EjecutarAsync("el resumen por categorÃ­a", async conexion =>
        {
            const string sql = @"
                SELECT c.id, c.nombre, " + ConteosPorEstado + @",
                       COALESCE(SUM(t.id IS NOT NULL AND t.tecnico_id IS NULL), 0) AS sin_asignar
                FROM categorias c
                LEFT JOIN tickets t ON t.categoria_id = c.id
                     AND " + CondicionesTicket + @"
                     AND (@tecnico_id IS NULL OR t.tecnico_id = @tecnico_id)
                     AND (@solo_sin_asignar = 0 OR t.tecnico_id IS NULL)
                WHERE (@categoria_id IS NULL OR c.id = @categoria_id)
                GROUP BY c.id, c.nombre
                ORDER BY c.nombre ASC, c.id ASC";

            await using var cmd = Comando(conexion, sql, filtro);
            var lista = new List<ResumenCategoria>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(new ResumenCategoria(
                    reader.GetInt32(reader.GetOrdinal("id")),
                    reader.GetString(reader.GetOrdinal("nombre")),
                    Entero(reader, "total"),
                    Entero(reader, "abiertos"),
                    Entero(reader, "en_proceso"),
                    Entero(reader, "cerrados"),
                    Entero(reader, "sin_asignar")));
            }
            return (IReadOnlyList<ResumenCategoria>)lista;
        });

    private async Task<T> EjecutarAsync<T>(string descripcion, Func<MySqlConnection, Task<T>> consulta)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            return await consulta(conexion);
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException($"Error al consultar {descripcion} en la base de datos.", ex);
        }
    }

    private async Task<MySqlConnection> AbrirConexionAsync()
    {
        if (string.IsNullOrWhiteSpace(_cadenaConexion))
            throw new AccesoDatosException("No hay cadena de conexiÃ³n configurada (ConnectionStrings:MesaAyuda).");

        var conexion = new MySqlConnection(_cadenaConexion);
        try
        {
            await conexion.OpenAsync();
            return conexion;
        }
        catch (ArgumentException ex)
        {
            await conexion.DisposeAsync();
            throw new AccesoDatosException("La cadena de conexiÃ³n no es vÃ¡lida.", ex);
        }
        catch (MySqlException ex)
        {
            await conexion.DisposeAsync();
            throw new AccesoDatosException("No se pudo conectar a la base de datos MySQL.", ex);
        }
    }

    private static MySqlCommand Comando(MySqlConnection conexion, string sql, FiltroReporte filtro)
    {
        var cmd = new MySqlCommand(sql, conexion);
        // Hasta es inclusivo: se compara contra el inicio del dÃ­a siguiente.
        cmd.Parameters.AddWithValue("@desde", (object?)filtro.Desde?.Date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@hasta_exclusivo", (object?)filtro.Hasta?.Date.AddDays(1) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@estado", filtro.Estado is { } e ? EstadoABd(e) : DBNull.Value);
        cmd.Parameters.AddWithValue("@categoria_id", (object?)filtro.CategoriaId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tecnico_id", (object?)filtro.TecnicoId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@solo_sin_asignar", filtro.SoloSinAsignar ? 1 : 0);
        cmd.Parameters.AddWithValue("@prioridad",
            string.IsNullOrWhiteSpace(filtro.Prioridad) ? DBNull.Value : filtro.Prioridad.Trim());
        return cmd;
    }

    // En la base el estado se guarda como texto (Â«En procesoÂ» lleva espacio).
    private static string EstadoABd(EstadoTicket estado) => estado switch
    {
        EstadoTicket.Abierto => "Abierto",
        EstadoTicket.EnProceso => "En proceso",
        EstadoTicket.Cerrado => "Cerrado",
        _ => throw new AccesoDatosException($"Estado de ticket no reconocido: {estado}.")
    };

    private static EstadoTicket EstadoDesdeBd(string valor) => valor switch
    {
        "Abierto" => EstadoTicket.Abierto,
        "En proceso" => EstadoTicket.EnProceso,
        "Cerrado" => EstadoTicket.Cerrado,
        _ => throw new AccesoDatosException($"La base contiene un estado de ticket no reconocido: Â«{valor}Â».")
    };

    // Los conteos llegan como BIGINT o DECIMAL segÃºn la funciÃ³n de agregado.
    private static int Entero(MySqlDataReader reader, string columna) =>
        Convert.ToInt32(reader.GetValue(reader.GetOrdinal(columna)));

    private static string? TextoONulo(MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetString(i);
    }

    private static DateTime? FechaONula(MySqlDataReader reader, string columna)
    {
        int i = reader.GetOrdinal(columna);
        return reader.IsDBNull(i) ? null : reader.GetDateTime(i);
    }
}
