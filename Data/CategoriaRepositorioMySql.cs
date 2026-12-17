using MesaAyuda.Models;
using MySqlConnector;

namespace MesaAyuda.Data;

public sealed class CategoriaRepositorioMySql : ICategoriaRepositorio
{
    private readonly string? _cadenaConexion;

    public CategoriaRepositorioMySql(IConfiguration configuracion)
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

    public async Task<IReadOnlyList<Categoria>> ListarAsync()
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                "SELECT id, nombre FROM categorias ORDER BY nombre ASC, id ASC",
                conexion);

            var lista = new List<Categoria>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(new Categoria(
                    reader.GetInt32(reader.GetOrdinal("id")),
                    reader.GetString(reader.GetOrdinal("nombre"))));
            }

            return lista;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al consultar las categorías en la base de datos.", ex);
        }
    }

    public async Task<Categoria?> ObtenerPorIdAsync(int id)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                "SELECT id, nombre FROM categorias WHERE id = @id",
                conexion);
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Categoria(
                    reader.GetInt32(reader.GetOrdinal("id")),
                    reader.GetString(reader.GetOrdinal("nombre")));
            }

            return null;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al buscar la categoría por identificador.", ex);
        }
    }

    public async Task<bool> ExisteNombreAsync(string nombre, int? excluirId = null)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            var sql = excluirId is null
                ? "SELECT 1 FROM categorias WHERE LOWER(TRIM(nombre)) = LOWER(TRIM(@nombre)) LIMIT 1"
                : "SELECT 1 FROM categorias WHERE LOWER(TRIM(nombre)) = LOWER(TRIM(@nombre)) AND id <> @excluirId LIMIT 1";

            await using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@nombre", nombre);
            if (excluirId is not null)
                cmd.Parameters.AddWithValue("@excluirId", excluirId.Value);

            var escalar = await cmd.ExecuteScalarAsync();
            return escalar is not null && escalar != DBNull.Value;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al verificar si el nombre de categoría ya existe.", ex);
        }
    }

    public async Task<int> InsertarAsync(string nombre)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                @"INSERT INTO categorias (nombre) VALUES (@nombre);
                  SELECT LAST_INSERT_ID();",
                conexion);
            cmd.Parameters.AddWithValue("@nombre", nombre);

            var idInsertado = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(idInsertado);
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new AccesoDatosException("Ya existe una categoría registrada con ese nombre.", ex);
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al registrar la categoría en la base de datos.", ex);
        }
    }

    public async Task<bool> ActualizarNombreAsync(int id, string nombre)
    {
        try
        {
            await using var conexion = await AbrirConexionAsync();
            await using var cmd = new MySqlCommand(
                "UPDATE categorias SET nombre = @nombre WHERE id = @id",
                conexion);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@nombre", nombre);

            var filas = await cmd.ExecuteNonQueryAsync();
            return filas > 0;
        }
        catch (AccesoDatosException)
        {
            throw;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new AccesoDatosException("Ya existe otra categoría con ese nombre.", ex);
        }
        catch (MySqlException ex)
        {
            throw new AccesoDatosException("Error al actualizar el nombre de la categoría.", ex);
        }
    }
}