namespace VentasBack.Dtos;

public class VentaResponseDto
{
    public int Id { get; set; }
    public string BeneficiarioNombre { get; set; } = string.Empty;
    public string? BeneficiarioTelefono { get; set; }
    public string? BeneficiarioDireccion { get; set; }
    public int CantidadVenta { get; set; }
    public bool ConDomicilio { get; set; }
    public DateTime FechaVenta { get; set; }
    public DateTime? FechaPago { get; set; }
    public DateTime? FechaLiquidacion { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ReferenciaDto Producto { get; set; } = new();
    public ReferenciaDto TipoPago { get; set; } = new();
    public ReferenciaDto EstadoVenta { get; set; } = new();
}