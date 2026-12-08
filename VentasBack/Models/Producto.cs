namespace VentasBack.Models;

public class Producto
{
    public int Id { get; set; }
    public string ProductoNombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string? ProductoImg { get; set; }
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public decimal PrecioVenta { get; set; }
    public DateTime? FechaAdquisicion { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public int ProveedorId { get; set; }
    public Proveedor? Proveedor { get; set; }

    public int CategoriaProductoId { get; set; }
    public CategoriaProducto? CategoriaProducto { get; set; }

    public List<Venta> Ventas { get; set; } = new();
}