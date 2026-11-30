using System.ComponentModel.DataAnnotations;

namespace SmileTrack_MVC.Models.DTOs;

public sealed class ConfirmarListaEsperaDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int IdProfesional { get; set; }

    [Range(1, int.MaxValue)]
    public int? IdConsultorio { get; set; }

    [Required]
    public DateTime Fecha { get; set; }

    [Required]
    public TimeSpan HoraInicio { get; set; }

    [StringLength(4000)]
    public string? Notas { get; set; }
}
