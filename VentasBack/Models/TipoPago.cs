namespace VentasBack.Models;

public class TipoPago
{
    public int Id { get; set; }
    public string TipoPagoNombre { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<Venta> Ventas { get; set; } = new();
}