namespace VentasBack.Models;

public class CategoriaProducto
{
    public int Id { get; set; }
    public string CategoriaProductoNombre { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<Producto> Productos { get; set; } = new();
}