using System;
using System.Collections.Generic;
namespace SmileTrack_MVC.Models.Entities;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

public class Factura
{
    [Key]
    public int IdFactura { get; set; }
    public string NumeroFactura { get; set; } = string.Empty;
    public DateTime FechaFactura { get; set; } = DateTime.Now;
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Total { get; set; }
    public string Estado { get; set; } = "pendiente"; // pendiente, parcial, pagada, anulada
    public int IdPaciente { get; set; }
    public int? IdCita { get; set; }
    public int? IdProfesional { get; set; }
    public string? Notas { get; set; }
    public int GeneradaPor { get; set; }
     public decimal MontoPagado { get; set; }
     public DateTime? FechaPago { get; set; }
 
    [NotMapped]
    public decimal SaldoPendiente => Math.Max(Total - MontoPagado, 0);

    public Paciente? Paciente { get; set; }
    public Cita? Cita { get; set; }
    public Profesional? Profesional { get; set; }
    public Usuario? GeneradaPorUsuario { get; set; }
    public List<DetalleFactura> Detalles { get; set; } = new();
    public List<PagoFactura> Pagos { get; set; } = new();
}
