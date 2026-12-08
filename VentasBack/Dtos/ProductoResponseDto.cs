namespace VentasBack.Dtos;

public class ProductoResponseDto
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

    public ReferenciaDto Proveedor { get; set; } = new();
    public ReferenciaDto CategoriaProducto { get; set; } = new();
}