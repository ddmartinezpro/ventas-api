namespace VentasBack.Dtos;

public class VentaDto
{
    public string BeneficiarioNombre { get; set; } = string.Empty;
    public string? BeneficiarioTelefono { get; set; }
    public string? BeneficiarioDireccion { get; set; }
    public int ProductoId { get; set; }
    public int CantidadVenta { get; set; }
    public bool ConDomicilio { get; set; }
    public int EstadoVentaId { get; set; }
    public DateTime FechaVenta { get; set; }
    public DateTime? FechaPago { get; set; }
    public DateTime? FechaLiquidacion { get; set; }
    public int TipoPagoId { get; set; }
}