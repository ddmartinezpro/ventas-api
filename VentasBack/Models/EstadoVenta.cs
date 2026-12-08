namespace VentasBack.Models;

public class EstadoVenta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<Venta> Ventas { get; set; } = new();
}