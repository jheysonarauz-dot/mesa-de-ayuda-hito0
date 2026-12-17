using MesaAyuda.Models;
using MySqlConnector;

namespace MesaAyuda.Data;

public sealed class TecnicoRepositorioMySql : ITecnicoRepositorio
{
    private readonly string? _cadenaConexion;

    public TecnicoRepositorioMySql(IConfiguration configuracion)
    {
        _cadenaConexion = configuracion.GetConnectionString("MesaAyuda");
    }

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
            await conexion.DisposeAsync();
            throw new AccesoDatosException("La cadena de conexión no es válida.", ex);
        }
        catch (MySqlException ex)
        {
            await conexion.DisposeAsync();
            throw new AccesoDatosException("No se pudo conectar a la base de datos MySQL.", ex);
        }
    }

    private static Tecnico MapearTecnico(MySqlDataReader reader)
    {
        var ordId = reader.GetOrdinal("id");
        var ordNombre = reader.GetOrdinal("nombre");
        var ordEspecialidad = reader.GetOrdinal("especialidad");
        var ordActivo = reader.GetOrdinal("activo");

        var activoValor = reader.GetValue(ordActivo);
        var activo = Convert.ToInt32(activoValor) != 0;

        return new Tecnico(
            reader.GetInt32(ordId),
            reader.GetString(ordNombre),
            reader.GetString(ordEspecialidad),
            activo);
    }

    public async Task<IReadOnlyList<Tecnico>> ListarAsync(bool soloActivos = false)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            var sql = soloActivos
                ? "SELECT id, nombre, especialidad, activo FROM tecnicos WHERE activo = 1 ORDER BY nombre ASC, id ASC"
                : "SELECT id, nombre, especialidad, activo FROM tecnicos ORDER BY activo DESC, nombre ASC, id ASC";

            await using var cmd = new MySqlCommand(sql, conexion);
            var lista = new List<Tecnico>();

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(MapearTecnico(reader));
            }

            return lista;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al consultar los técnicos en la base de datos.", ex);
        }
    }

    public async Task<Tecnico?> ObtenerPorIdAsync(int id)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                "SELECT id, nombre, especialidad, activo FROM tecnicos WHERE id = @id",
                conexion);
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapearTecnico(reader);
            }

            return null;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al buscar el técnico por identificador.", ex);
        }
    }

    public async Task<IReadOnlyList<Tecnico>> ListarSinTicketsAsync()
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            const string sql = @"
                SELECT te.id, te.nombre, te.especialidad, te.activo
                FROM tecnicos te
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM tickets ti
                    WHERE ti.tecnico_id = te.id
                )
                ORDER BY te.activo DESC, te.nombre ASC, te.id ASC";

            await using var cmd = new MySqlCommand(sql, conexion);
            var lista = new List<Tecnico>();

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(MapearTecnico(reader));
            }

            return lista;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al consultar los técnicos sin tickets asignados.", ex);
        }
    }

    public async Task<int> InsertarAsync(string nombre, string especialidad, bool activo = true)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                @"INSERT INTO tecnicos (nombre, especialidad, activo)
                  VALUES (@nombre, @especialidad, @activo);
                  SELECT LAST_INSERT_ID();",
                conexion);
            cmd.Parameters.AddWithValue("@nombre", nombre);
            cmd.Parameters.AddWithValue("@especialidad", especialidad);
            cmd.Parameters.AddWithValue("@activo", activo ? 1 : 0);

            var idInsertado = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(idInsertado);
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al registrar el técnico en la base de datos.", ex);
        }
    }

    public async Task<bool> ActualizarAsync(int id, string nombre, string especialidad)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                @"UPDATE tecnicos
                  SET nombre = @nombre, especialidad = @especialidad
                  WHERE id = @id",
                conexion);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@nombre", nombre);
            cmd.Parameters.AddWithValue("@especialidad", especialidad);

            var filas = await cmd.ExecuteNonQueryAsync();
            return filas > 0;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al actualizar los datos del técnico.", ex);
        }
    }

    public async Task<bool> CambiarEstadoActivoAsync(int id, bool activo)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                "UPDATE tecnicos SET activo = @activo WHERE id = @id",
                conexion);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@activo", activo ? 1 : 0);

            var filas = await cmd.ExecuteNonQueryAsync();
            return filas > 0;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al cambiar el estado activo/inactivo del técnico.", ex);
        }
    }
}