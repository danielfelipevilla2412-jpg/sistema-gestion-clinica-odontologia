using System.ComponentModel.DataAnnotations;

namespace SmileTrack_MVC.Models.Api.Facturacion;

public enum MetodoPago { Efectivo = 1, Transferencia, Datafono, Simulacion }
public enum EstadoFactura { Pendiente, Parcial, Pagada, Anulada }
public enum EstadoPago { Aprobado = 1, Rechazado, Pendiente }

public sealed class RegistroPago
{
    [EnumDataType(typeof(MetodoPago))]
    public MetodoPago Metodo { get; set; }
    [Required, StringLength(20)]
    public string Monto { get; set; } = "";
    [StringLength(20)]
    public string? Recibido { get; set; }
    [StringLength(60)]
    public string? Comprobante { get; set; }
    [StringLength(60)]
    public string? BancoOrigen { get; set; }
    [StringLength(60)]
    public string? BancoDestino { get; set; }
    [DataType(DataType.Date)]
    public DateOnly? FechaTransferencia { get; set; }
    [RegularExpression("^[0-9]{4}$")]
    public string? UltimosCuatro { get; set; }
    [StringLength(20)]
    public string? Franquicia { get; set; }
    [StringLength(30)]
    public string? Aprobacion { get; set; }
    [EnumDataType(typeof(EstadoPago))]
    public EstadoPago Resultado { get; set; } = EstadoPago.Aprobado;
    [StringLength(180)]
    public string? Observaciones { get; set; }
    [Required]
    public string Operacion { get; set; } = "";
}
