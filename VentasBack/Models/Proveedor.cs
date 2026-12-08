namespace VentasBack.Models;

public class Proveedor
{
    public int Id { get; set; }
    public string NombreApellidos { get; set; } = string.Empty;
    public string? ProveedorTelefono { get; set; }
    public string? ProveedorDireccion { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<Producto> Productos { get; set; } = new();
}