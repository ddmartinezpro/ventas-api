namespace VentasBack.Dtos;

public class ProductoDto
{
    public string ProductoNombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string? ProductoImg { get; set; }
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public decimal PrecioVenta { get; set; }
    public DateTime? FechaAdquisicion { get; set; }
    public int ProveedorId { get; set; }
    public int CategoriaProductoId { get; set; }
}