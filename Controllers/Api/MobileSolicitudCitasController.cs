/**
 * ============================================
 * SmileTrack — Módulo: Gestión de Citas
 * Componente: MobileSolicitudCitasController
 * ============================================
 * Archivo: Controllers/Api/MobileSolicitudCitasController.cs
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Permite que el paciente consulte servicios, profesionales y horarios disponibles y
 * agende una cita directamente desde la aplicación móvil.
 *
 * REGLAS DE NEGOCIO PRINCIPALES:
 * - Filtra servicios disponibles únicamente en estado "activo".
 * - Valida la existencia del paciente autenticado antes de crear la solicitud.
 * - Registra una solicitud pendiente sin reservar recursos; el profesional preferido es opcional.
 *
 * DEPENDENCIAS TÉCNICAS:
 * - AppDbContext, ICitaService, JwtBearerDefaults
 * ============================================
 */

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.DTOs;
using SmileTrack_MVC.Services;
using SmileTrack_MVC.Services.Perfiles;
using System.Security.Claims;

namespace SmileTrack_MVC.Controllers.Api;

public class SolicitudCitaMovil
{
    public int IdServicio { get; set; }
    public int? IdProfesional { get; set; }
    public DateTime FechaHora { get; set; }
    public string? Notas { get; set; }
}

[ApiController]
[Route("api/mobile/solicitudes-citas")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MobileSolicitudCitasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ICitaService _citaService;
    private readonly IPerfilPacienteService _perfilPacienteService;

    public MobileSolicitudCitasController(
        AppDbContext context,
        ICitaService citaService,
        IPerfilPacienteService perfilPacienteService)
    {
        _context = context;
        _citaService = citaService;
        _perfilPacienteService = perfilPacienteService;
    }

    [HttpGet("servicios")]
    public async Task<IActionResult> ObtenerServicios(
        CancellationToken cancellationToken)
    {
        var servicios = await _context.Servicios
            .AsNoTracking()
            .Where(s => s.Estado == "activo")
            .OrderBy(s => s.Nombre)
            .Select(s => new
            {
                id = s.IdServicio,
                nombre = s.Nombre
            })
            .ToListAsync(cancellationToken);

        return Ok(servicios);
    }

    [HttpGet("profesionales")]
    public async Task<IActionResult> ObtenerProfesionales(
        [FromQuery] int idServicio,
        CancellationToken cancellationToken)
    {
        var profesionales = await _citaService.ObtenerProfesionalesPorServicioAsync(
            idServicio, cancellationToken);
        return Ok(profesionales);
    }

    [HttpGet("horarios")]
    public async Task<IActionResult> ObtenerHorarios(
        [FromQuery] int idServicio,
        [FromQuery] int? idProfesional,
        [FromQuery] DateTime fecha,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario) ||
            !await _perfilPacienteService.PerfilCompletoAsync(idUsuario, cancellationToken))
        {
            return Conflict(new
            {
                code = "PROFILE_INCOMPLETE",
                message = "Confirma tus datos personales antes de agendar una cita.",
                profileUrl = "/perfiles/st-pac-perfil-paciente"
            });
        }

        int? idPaciente = await _context.Pacientes
            .Where(p => p.IdUsuario == idUsuario)
            .Select(p => (int?)p.IdPaciente)
            .FirstOrDefaultAsync(cancellationToken);
        if (idPaciente is not > 0)
            return NotFound(new { message = "No hay un paciente asociado a esta cuenta." });

        var horarios = await _citaService.ObtenerHorariosSolicitudPacienteAsync(
            idPaciente.Value, idServicio, idProfesional, fecha, cancellationToken);
        return Ok(horarios.Select(hora => hora.ToString(@"hh\:mm")));
    }

    [HttpPost]
    public async Task<IActionResult> Solicitar(
        [FromBody] SolicitudCitaMovil solicitud,
        CancellationToken cancellationToken)
    {
        string? idUsuarioTexto =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(idUsuarioTexto, out int idUsuario))
        {
            return Unauthorized();
        }

        if (!await _perfilPacienteService.PerfilCompletoAsync(idUsuario, cancellationToken))
        {
            return Conflict(new
            {
                code = "PROFILE_INCOMPLETE",
                message = "Confirma tus datos personales antes de solicitar una cita.",
                profileUrl = "/perfiles/st-pac-perfil-paciente"
            });
        }

        if (solicitud.IdServicio <= 0 || solicitud.FechaHora <= ColombiaClock.Now)
        {
            return BadRequest(new
            {
                message = "Selecciona un servicio y un horario futuro."
            });
        }

        var paciente = await _context.Pacientes
            .FirstOrDefaultAsync(
                p => p.IdUsuario == idUsuario,
                cancellationToken);

        if (paciente is null)
        {
            return NotFound(new
            {
                message = "No hay un paciente asociado a esta cuenta."
            });
        }

        try
        {
            if (!await _context.Servicios.AnyAsync(
                    s => s.IdServicio == solicitud.IdServicio && s.Estado == "activo",
                    cancellationToken))
            {
                return BadRequest(new { message = "El servicio seleccionado no existe o no está activo." });
            }

            if (solicitud.IdProfesional is > 0 &&
                !await _context.ProfesionalServicios.AnyAsync(
                    ps => ps.IdProfesional == solicitud.IdProfesional.Value &&
                          ps.IdServicio == solicitud.IdServicio &&
                          ps.Activo,
                    cancellationToken))
            {
                return BadRequest(new { message = "El profesional preferido no está habilitado para este servicio." });
            }

            var estadoSolicitada = await _context.EstadosCita
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.NombreEstado.ToLower() == "solicitada",
                    cancellationToken);

            var cita = new SmileTrack_MVC.Models.Entities.Cita
            {
                IdPaciente = paciente.IdPaciente,
                IdProfesional = null,
                IdProfesionalPreferido = solicitud.IdProfesional is > 0 ? solicitud.IdProfesional : null,
                IdServicio = solicitud.IdServicio,
                FechaHora = solicitud.FechaHora,
                IdConsultorio = null,
                IdEstado = estadoSolicitada?.IdEstado,
                Estado = "Solicitada",
                Notas = solicitud.Notas,
                FechaCreacion = ColombiaClock.Now,
                CreadoPor = idUsuario,
                DuracionMinutos = await _context.Servicios
                    .Where(s => s.IdServicio == solicitud.IdServicio)
                    .Select(s => s.DuracionMinutos)
                    .FirstAsync(cancellationToken)
            };

            _context.Citas.Add(cita);
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                id = cita.IdCita,
                estado = cita.Estado,
                message = "Tu solicitud quedó registrada y está pendiente de confirmación por Recepción."
            });
        }
        catch (InvalidOperationException ex)
        {
            if (ex is SmileTrack_MVC.Exceptions.CitaConflictException || ex.Message.Contains("horario", StringComparison.OrdinalIgnoreCase))
            {
                var horariosDisponibles = await _citaService.ObtenerHorariosSolicitudPacienteAsync(
                    paciente.IdPaciente,
                    solicitud.IdServicio,
                    solicitud.IdProfesional,
                    solicitud.FechaHora.Date,
                    cancellationToken);
                return Conflict(new { message = ex.Message, horariosDisponibles });
            }
            return BadRequest(new { message = ex.Message });
        }
    }
}
