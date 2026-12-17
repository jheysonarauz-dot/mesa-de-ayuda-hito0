namespace MesaAyuda.Models;

/// <summary>
/// Categoria de un ticket. Contrato compartido con el modulo de tickets: Categoria(int Id, string Nombre).
/// </summary>
public sealed record Categoria(int Id, string Nombre)
{
    // Coincide con categorias.nombre VARCHAR(80) del esquema final.
    public const int LongitudMaximaNombre = 80;

    /// <summary>Valida el nombre de una categoria. Devuelve la lista de errores (vacia si es correcto).</summary>
    public static List<string> Validar(string? nombre)
    {
        var errores = new List<string>();

        if (string.IsNullOrWhiteSpace(nombre))
            errores.Add("El nombre de la categoría no puede estar vacío.");
        else if (nombre.Trim().Length > LongitudMaximaNombre)
            errores.Add($"El nombre de la categoría no puede superar {LongitudMaximaNombre} caracteres.");

        return errores;
    }
}