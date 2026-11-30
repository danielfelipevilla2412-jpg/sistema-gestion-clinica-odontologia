/**
 * ============================================
 * SmileTrack — Módulo: Gestión de Citas
 * Componente: CitasApiController
 * ============================================
 * Archivo: Api/Controllers/GestionDeCitas/CitasApiController.cs
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Expone la API RESTful para la administración de citas odontológicas,
 * permitiendo consumo asíncrono desde el frontend SPA/JS y clientes externos/móviles.
 * Garantiza respuestas estandarizadas JSON, soporte dual de autenticación (JWT Bearer + Cookie Auth)
 * y protección de seguridad contra falsificación de peticiones en sitios cruzados (CSRF/Antiforgery).
 *
 * REGLAS DE NEGOCIO PRINCIPALES:
 * - Paginación y filtrado dinámico de citas por fecha, estado, paciente o profesional.
 * - Validación exhaustiva de disponibilidad horaria multirecurso ante solicitudes de creación o cambio de hora.
 * - Retorno de respuestas JSON unificadas con estructura { success, message, data, totalCount }.
 * - Transaccionalidad atómica y auditoría completa de operaciones de reagendamiento y cancelación.
 *
 * DEPENDENCIAS TÉCNICAS:
 * - AppDbContext, ICitaService, IAgendaService, IAntiforgery, IEmailService
 * ============================================
 */

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Exceptions;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Api;
using SmileTrack_MVC.Models.DTOs;
using SmileTrack_MVC.Models.DTOs.GestionDeCitas;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using SmileTrack_MVC.Services;
using SmileTrack_MVC.Services.Email;
using SmileTrack_MVC.Services.Perfiles;
using System.Security.Claims;

namespace SmileTrack_MVC.Api.Controllers;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class CookieAwareValidateAntiforgeryTokenAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        bool authenticatedBearer = context.HttpContext.User.Identities.Any(identity =>
            identity.IsAuthenticated &&
            string.Equals(identity.AuthenticationType, JwtBearerDefaults.AuthenticationScheme, StringComparison.OrdinalIgnoreCase));

        if (authenticatedBearer)
            return;

        var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new BadRequestObjectResult(new
            {
                success = false,
                message = "Token antiforgery inválido o ausente."
            });
        }
    }
}

[ApiController]
[Route("")]
public sealed class CitasApiController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<CitasApiController> _logger;
    private readonly IEmailService _emailService;
    private readonly ICitaService _citaService;
    private readonly IMemoryCache _memoryCache;
    private readonly IPerfilPacienteService _perfilPacienteService;

    public CitasApiController(
        AppDbContext context,
        ILogger<CitasApiController> logger,
        IEmailService emailService,
        ICitaService citaService,
        IMemoryCache memoryCache,
        IPerfilPacienteService perfilPacienteService)
    {
        _context = context;
        _logger = logger;
        _emailService = emailService;
        _citaService = citaService;
        _memoryCache = memoryCache;
        _perfilPacienteService = perfilPacienteService;
    }

    [HttpGet]
    [Authorize(Policy = "ApiOrCookie")]
    [Route("api/citas")]
    public async Task<IActionResult> Listar(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        [FromQuery] string? estado = null,
        [FromQuery] DateTime? fecha = null,
        [FromQuery] int? profesional = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);

        // No todos los usuarios autenticados pueden consultar la agenda. En
        // particular, Auxiliar no debe obtener el listado clínico completo.
        if (!User.IsInRole("Administrador") && !User.IsInRole("Recepcionista") &&
            !User.IsInRole("Paciente") && !User.IsInRole("Profesional"))
            return Forbid();
        string? role = null;
        int? idPaciente = null;
        int? idProfesional = null;
        int? idUsuario = null;

        if (User.IsInRole("Paciente"))
        {
            role = "Paciente";
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
                return Forbid();

            idPaciente = await _context.Pacientes
                .Where(p => p.IdUsuario == userId)
                .Select(p => (int?)p.IdPaciente)
                .FirstOrDefaultAsync(ct);
            if (idPaciente is not > 0)
                return Forbid();
        }
        else if (User.IsInRole("Profesional"))
        {
            role = "Profesional";
            if (int.TryParse(User.FindFirstValue("IdProfesional"), out int value) && value > 0)
                idProfesional = value;
            else if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId) && userId > 0)
                idUsuario = userId;
            else
                return Forbid();
        }

        int? filtroProfesional = role is null ? profesional : idProfesional;
        var (items, totalRecords) = await _citaService.ObtenerAsync(
            page,
            pageSize,
            role,
            idPaciente,
            filtroProfesional,
            idUsuario,
            search,
            estado,
            fecha,
            ct);
        int duracion = await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
        var data = items.Select(c => new
        {
            c.IdCita,
            c.IdPaciente,
            Paciente = c.Paciente == null ? null : new { NombreCompleto = $"{c.Paciente.Nombres} {c.Paciente.Apellidos}".Trim() },
            c.IdProfesional,
            Profesional = c.Profesional == null ? null : new { NombreCompleto = c.Profesional.Usuario == null ? $"{c.Profesional.Nombres} {c.Profesional.Apellidos}".Trim() : $"{c.Profesional.Usuario.Nombre} {c.Profesional.Usuario.Apellidos}".Trim() },
            c.IdServicio,
            Servicio = c.Servicio == null ? null : new { c.Servicio.Nombre },
            c.IdConsultorio,
            Consultorio = c.Consultorio == null ? null : new { c.Consultorio.Nombre, c.Consultorio.Ubicacion },
            c.IdEstado,
            EstadoCatalogo = c.EstadoCita?.NombreEstado,
            c.FechaHora,
            HoraInicio = c.FechaHora.TimeOfDay,
            HoraFin = c.FechaHora.AddMinutes(
                c.DuracionMinutos > 0 ? c.DuracionMinutos : duracion).TimeOfDay,
            c.Estado,
            c.Notas
        }).ToList();

        return Ok(new { success = true, data, total = totalRecords, page, pageSize, duracionMinutos = duracion });
    }

    [HttpGet]
    [Authorize(Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}")]
    public async Task<IActionResult> ObtenerPorId(int id, CancellationToken ct = default)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "Identificador de cita inválido." });

        var cita = await _citaService.ObtenerPorIdAsync(id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });
        if (!await TieneOwnershipAsync(cita, ct))
            return Forbid();

        int duracion = await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
        return Ok(new
        {
            success = true,
            data = new
            {
                cita.IdCita,
                cita.IdPaciente,
                cita.IdProfesional,
                cita.IdServicio,
                cita.IdConsultorio,
                cita.IdEstado,
                cita.FechaHora,
                HoraInicio = cita.FechaHora.TimeOfDay,
                HoraFin = cita.FechaHora.AddMinutes(
                    cita.DuracionMinutos > 0 ? cita.DuracionMinutos : duracion).TimeOfDay,
                cita.Estado,
                cita.Notas
            },
            duracionMinutos = duracion
        });
    }

    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/agenda")]
    public Task<IActionResult> CrearCitaDesdeAgenda([FromBody] CitaAgendaDto dto, CancellationToken ct = default) => CrearDesdeAgenda(dto, ct);

    private async Task<IActionResult> CrearDesdeAgenda(CitaAgendaDto dto, CancellationToken ct)
    {
        if (dto is null || !ModelState.IsValid)
        {
            var errores = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .ToList();

            var erroresPorCampo = ModelState
                .Where(kvp => kvp.Value != null && kvp.Value.Errors.Any())
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .Where(m => !string.IsNullOrWhiteSpace(m))
                        .ToList() as IReadOnlyList<string>
                );

            _logger.LogWarning(
                "[Agenda API] CrearDesdeAgenda: ModelState inválido. Errores={Errores}",
                string.Join(" | ", errores));

            return BadRequest(new
            {
                success = false,
                message = errores.Count == 1
                    ? errores[0]
                    : "Datos inválidos para agendar la cita. Revise los campos resaltados.",
                errors = errores,
                errorsByField = erroresPorCampo
            });
        }

        var request = new CitaApiRequest
        {
            IdPaciente = dto.IdPaciente,
            IdProfesional = dto.IdProfesional,
            IdServicio = dto.IdServicio,
            IdConsultorio = dto.IdConsultorio,
            FechaHora = dto.Fecha.Date.Add(dto.HoraInicio),
            Estado = string.IsNullOrWhiteSpace(dto.Estado) ? "Programada" : dto.Estado.Trim(),
            Notas = dto.Notas
        };

        try
        {
            bool updating = dto.IdCita is > 0;
            if (updating)
            {
                var existing = await _citaService.ObtenerPorIdAsync(dto.IdCita!.Value, ct);
                if (existing is null)
                    return NotFound(new { success = false, message = "Cita no encontrada." });

                if (!EstadoCitaHelper.PuedeTransicionarPorRol(
                    existing.Estado,
                    request.Estado,
                    User.IsInRole("Administrador"),
                    User.IsInRole("Recepcionista"),
                    User.IsInRole("Profesional")))
                    return Forbid();
            }
            else if (!EstadoCitaHelper.PuedeCrearPorRol(
                         request.Estado,
                         User.IsInRole("Administrador")))
            {
                return Forbid();
            }

            int? actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId)
                ? userId
                : null;
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            Cita cita = updating
                ? await _citaService.ActualizarAsync(dto.IdCita!.Value, new CitaApiUpdateDto
                {
                    IdCita = dto.IdCita.Value,
                    IdPaciente = request.IdPaciente,
                    IdProfesional = request.IdProfesional,
                    IdServicio = request.IdServicio,
                    IdConsultorio = request.IdConsultorio,
                    FechaHora = request.FechaHora,
                    Estado = request.Estado,
                    Notas = request.Notas,
                    IdUsuarioModificacion = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int usuarioActual)
                        ? usuarioActual
                        : null
                }, ct, actorId, ipOrigen) ?? throw new InvalidOperationException("La cita no existe.")
                : await _citaService.CrearAsync(request, ct, actorId, ipOrigen);

            // La duración ya está en la entidad Cita devuelta por CrearAsync/ActualizarAsync.
            // No hace falta una query adicional a ConfiguracionGeneral.
            int duracion = cita.DuracionMinutos > 0 ? cita.DuracionMinutos : await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
            return Ok(new { success = true, message = updating ? "Cita actualizada exitosamente." : "Cita agendada exitosamente.", id = cita.IdCita, idEstado = cita.IdEstado, estado = cita.Estado, updated = updating, duracionMinutos = duracion });
        }
        catch (CitaConflictException ex)
        {
            return Conflict(new { success = false, message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}")]
    public async Task<IActionResult> Actualizar(int id, [FromBody] CitaApiUpdateDto dto, CancellationToken ct = default)
    {
        if (dto is null || id != dto.IdCita || !ModelState.IsValid || dto.IdPaciente <= 0)
            return BadRequest(new { success = false, message = "Datos de cita inválidos." });

        var existente = await _citaService.ObtenerPorIdAsync(id, ct);
        if (existente is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });
        if (!await TieneOwnershipAsync(existente, ct))
            return Forbid();
        if (!EstadoCitaHelper.PuedeTransicionarPorRol(
            existente.Estado,
            dto.Estado,
            User.IsInRole("Administrador"),
            User.IsInRole("Recepcionista"),
            User.IsInRole("Profesional")))
            return Forbid();

        try
        {
            dto.IdUsuarioModificacion = int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int usuarioActual)
                    ? usuarioActual
                    : null;
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            var actualizada = await _citaService.ActualizarAsync(
                id,
                dto,
                ct,
                dto.IdUsuarioModificacion,
                ipOrigen);
            if (actualizada is null)
                return NotFound(new { success = false, message = "Cita no encontrada." });
            int duracion = await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
            return Ok(new { success = true, message = "Cita actualizada exitosamente.", id = actualizada.IdCita, idEstado = actualizada.IdEstado, estado = actualizada.Estado, duracionMinutos = duracion });
        }
        catch (CitaConflictException ex)
        {
            return Conflict(new { success = false, message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [EnableRateLimiting("CitaSolicitud")]
    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Paciente", Policy = "ApiOrCookie")]
    [Route("api/citas/solicitar")]
    public async Task<IActionResult> SolicitarCita([FromBody] CitaSolicitudPacienteDto dto, CancellationToken ct = default)
    {
        if (dto is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de solicitud inválidos." });

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario) ||
            !await _perfilPacienteService.PerfilCompletoAsync(idUsuario, ct))
        {
            return Conflict(new
            {
                success = false,
                code = "PROFILE_INCOMPLETE",
                message = "Confirma tus datos personales antes de solicitar una cita.",
                profileUrl = "/perfiles/st-pac-perfil-paciente"
            });
        }

        int? idPaciente = await _context.Pacientes
            .Where(p => p.IdUsuario == idUsuario)
            .Select(p => (int?)p.IdPaciente)
            .FirstOrDefaultAsync(ct);
        if (idPaciente is not > 0)
            return Forbid();

        try
        {
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            var cita = await _citaService.AgendarCitaPacienteAsync(idPaciente.Value, dto, ct, idUsuario, ipOrigen);
            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                message = "Tu cita quedó confirmada.",
                id = cita.IdCita,
                estado = cita.Estado
            });
        }
        catch (InvalidOperationException ex)
        {
            if (ex is SmileTrack_MVC.Exceptions.CitaConflictException || ex.Message.Contains("horario", StringComparison.OrdinalIgnoreCase))
            {
                var horariosDisponibles = await _citaService.ObtenerHorariosSolicitudPacienteAsync(
                    idPaciente.Value,
                    dto.IdServicio!.Value,
                    dto.IdProfesional,
                    dto.Fecha,
                    ct);
                return Conflict(new
                {
                    success = false,
                    message = ex.Message,
                    data = horariosDisponibles.Select(hora => hora.ToString(@"hh\:mm"))
                });
            }
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [EnableRateLimiting("CitaSolicitud")]
    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Paciente", Policy = "ApiOrCookie")]
    [Route("api/citas/lista-espera")]
    public async Task<IActionResult> RegistrarListaEspera(
        [FromBody] ListaEsperaSolicitudDto dto,
        CancellationToken ct = default)
    {
        if (dto is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de lista de espera inválidos." });

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario) ||
            !await _perfilPacienteService.PerfilCompletoAsync(idUsuario, ct))
        {
            return Conflict(new
            {
                success = false,
                code = "PROFILE_INCOMPLETE",
                message = "Confirma tus datos personales antes de inscribirte en la lista de espera.",
                profileUrl = "/perfiles/st-pac-perfil-paciente"
            });
        }

        int? idPaciente = await _context.Pacientes
            .Where(p => p.IdUsuario == idUsuario)
            .Select(p => (int?)p.IdPaciente)
            .FirstOrDefaultAsync(ct);
        if (idPaciente is not > 0)
            return Forbid();

        try
        {
            var entrada = await _citaService.RegistrarListaEsperaAsync(idPaciente.Value, dto, ct);
            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                id = entrada.IdListaEspera,
                message = "Quedaste inscrito en la lista de espera."
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize(Roles = "Paciente", Policy = "ApiOrCookie")]
    [Route("api/citas/profesionales-por-servicio")]
    public async Task<IActionResult> ObtenerProfesionalesPorServicio(
        [FromQuery] int idServicio,
        CancellationToken ct = default)
    {
        var profesionales = await _citaService.ObtenerProfesionalesPorServicioAsync(idServicio, ct);
        return Ok(new { success = true, data = profesionales });
    }

    [HttpGet]
    [Authorize(Roles = "Paciente", Policy = "ApiOrCookie")]
    [Route("api/citas/horarios-disponibles")]
    public async Task<IActionResult> ObtenerHorariosDisponiblesPaciente(
        [FromQuery] DateTime fecha,
        [FromQuery] int idServicio,
        [FromQuery] int? idProfesional,
        CancellationToken ct = default)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario) ||
            !await _perfilPacienteService.PerfilCompletoAsync(idUsuario, ct))
        {
            return Conflict(new
            {
                success = false,
                code = "PROFILE_INCOMPLETE",
                message = "Confirma tus datos personales antes de agendar una cita.",
                profileUrl = "/perfiles/st-pac-perfil-paciente"
            });
        }

        int? idPaciente = await _context.Pacientes
            .Where(p => p.IdUsuario == idUsuario)
            .Select(p => (int?)p.IdPaciente)
            .FirstOrDefaultAsync(ct);
        if (idPaciente is not > 0)
            return Forbid();

        var horarios = await _citaService.ObtenerHorariosSolicitudPacienteAsync(
            idPaciente.Value, idServicio, idProfesional, fecha, ct);
        return Ok(new
        {
            success = true,
            data = horarios.Select(hora => hora.ToString(@"hh\:mm"))
        });
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/solicitudes-pendientes")]
    public async Task<IActionResult> ObtenerSolicitudesPendientes(CancellationToken ct = default)
    {
        var solicitudes = await _citaService.ObtenerSolicitudesPendientesAsync(ct);
        var payload = solicitudes.Select(c => new
        {
            idCita = c.IdCita,
            idPaciente = c.IdPaciente,
            paciente = c.Paciente is null ? null : new { nombreCompleto = $"{c.Paciente.Nombres} {c.Paciente.Apellidos}".Trim() },
            fechaHora = c.FechaHora,
            fecha = c.FechaHora.Date,
            horaInicio = c.FechaHora.TimeOfDay,
            servicio = c.Servicio is null ? null : new { idServicio = c.Servicio.IdServicio, nombre = c.Servicio.Nombre },
            idProfesionalPreferido = c.IdProfesionalPreferido,
            estado = c.Estado,
            notas = c.Notas,
            motivoConsulta = c.MotivoConsulta
        }).ToList();

        return Ok(new { success = true, data = payload, total = payload.Count });
    }

    // ─────────────────────────────────────────────────────────────────────────
    // GET /api/citas/lista-espera/sugerencias
    // M7 (RF-24): Devuelve candidatos de la lista de espera con profesionales
    // disponibles para una franja liberada. No modifica datos.
    // La confirmación la hace recepción con PUT /api/citas/{id}/confirmar-asignacion.
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/lista-espera/sugerencias")]
    public async Task<IActionResult> ObtenerSugerenciasListaEspera(
        [FromQuery] DateTime fechaHora,
        [FromQuery] int? idServicio = null,
        [FromQuery] int? idProfesional = null,
        CancellationToken ct = default)
    {
        try
        {
            var sugerencias = await _citaService.ObtenerSugerenciasListaEsperaAsync(
                fechaHora, idServicio, idProfesional, ct);
            return Ok(new { success = true, data = sugerencias, total = sugerencias.Count });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al obtener sugerencias de lista de espera");
            return StatusCode(500, new { success = false, message = "No se pudieron obtener sugerencias." });
        }
    }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/lista-espera/{idListaEspera:int}/confirmar")]
    public async Task<IActionResult> ConfirmarAsignacionListaEspera(
        int idListaEspera,
        [FromBody] ConfirmarListaEsperaDto dto,
        CancellationToken ct = default)
    {
        if (dto is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de confirmación inválidos." });

        try
        {
            int? actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId)
                ? userId
                : null;
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            var cita = await _citaService.ConfirmarAsignacionListaEsperaAsync(
                idListaEspera, dto, ct, actorId, ipOrigen);
            if (cita is null)
                return NotFound(new { success = false, message = "Solicitud de espera no encontrada." });

            return Ok(new
            {
                success = true,
                message = "Sugerencia confirmada y cita creada.",
                id = cita.IdCita,
                estado = cita.Estado,
                idListaEspera,
                fechaHora = cita.FechaHora
            });
        }
        catch (CitaConflictException ex)
        {
            return Conflict(new { success = false, message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // POST /api/citas/lista-espera
    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Paciente", Policy = "ApiOrCookie")]
    [Route("api/citas/lista-espera")]
    public async Task<IActionResult> RegistrarListaEspera(
        [FromBody] RegistrarListaEsperaDto dto,
        CancellationToken ct = default)
    {
        if (dto is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Los datos de la lista de espera no son válidos." });

        if (!int.TryParse(User.FindFirstValue("IdPaciente"), out int idPaciente) || idPaciente <= 0)
            return Forbid();

        try
        {
            var entrada = await _citaService.RegistrarListaEsperaAsync(idPaciente, dto, ct);
            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                message = "Te agregamos a la lista de espera.",
                data = new { entrada.IdListaEspera, entrada.Estado, entrada.FechaDeseadaInicio, entrada.FechaDeseadaFin }
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    // GET /api/citas/kpis?fecha=YYYY-MM-DD
    // Devuelve los KPIs de gestión de citas para clientes que consultan métricas por período.
    // ─────────────────────────────────────────────────────────────────────────
    [HttpGet]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/kpis")]
    public async Task<IActionResult> ObtenerKpis(
        [FromQuery] DateTime? fecha = null,
        CancellationToken ct = default)
    {
        var fechaRef = fecha?.Date ?? ColombiaClock.Today;
        try
        {
            var kpis = await _citaService.ObtenerKpisGestionAsync(fechaRef, ct);
            return Ok(new { success = true, data = kpis, generadoEn = ColombiaClock.Now });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al obtener KPIs de citas para fecha={Fecha}", fechaRef);
            return StatusCode(500, new { success = false, message = "No se pudieron calcular los KPIs." });
        }
    }

    [HttpGet]
    [Authorize(Policy = "ApiOrCookie")]
    [Route("api/citas/profesionales-disponibles")]
    public async Task<IActionResult> ObtenerProfesionalesDisponibles(
        [FromQuery] DateTime fecha,
        [FromQuery] string horaInicio,
        [FromQuery] int? duracionMinutos = null,
        [FromQuery] int? idServicio = null,
        CancellationToken ct = default)
    {
        if (!TimeSpan.TryParse(horaInicio, out TimeSpan tsHora))
        {
            return BadRequest(new { success = false, message = "Formato de hora inválido. Debe ser HH:mm." });
        }

        int duracion;
        if (idServicio is > 0)
        {
            var duracionServicio = await _context.Servicios
                .AsNoTracking()
                .Where(s => s.IdServicio == idServicio.Value &&
                            s.Estado.Trim().ToLower() == "activo")
                .Select(s => (int?)s.DuracionMinutos)
                .FirstOrDefaultAsync(ct);

            if (!duracionServicio.HasValue)
                return BadRequest(new { success = false, message = "El servicio seleccionado no está disponible." });

            duracion = duracionServicio.Value > 0
                ? duracionServicio.Value
                : await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
        }
        else
        {
            duracion = duracionMinutos is > 0
                ? duracionMinutos.Value
                : await _citaService.ObtenerDuracionCitaMinutosAsync(ct);
        }

        var profesionales = await _citaService.ObtenerProfesionalesDisponiblesAsync(fecha, tsHora, duracion, idServicio, ct);

        return Ok(new { success = true, data = profesionales });
    }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/confirmar-asignacion")]
    public async Task<IActionResult> ConfirmarYAsignar(int id, [FromBody] CitaConfirmacionAsignacionDto dto, CancellationToken ct = default)
    {
        if (dto is null || id != dto.IdCita || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de confirmación inválidos." });

        try
        {
            int? actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId)
                ? userId
                : null;
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            var cita = await _citaService.ConfirmarYAsignarCitaAsync(id, dto, ct, actorId, ipOrigen);
            if (cita is null)
                return NotFound(new { success = false, message = "Cita no encontrada." });

            return Ok(new
            {
                success = true,
                message = "Cita confirmada y profesional asignado exitosamente.",
                id = cita.IdCita,
                estado = cita.Estado,
                idProfesional = cita.IdProfesional,
                idConsultorio = cita.IdConsultorio,
                fechaHora = cita.FechaHora
            });
        }
        catch (CitaConflictException ex)
        {
            return Conflict(new { success = false, message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/rechazar-solicitud")]
    public async Task<IActionResult> RechazarSolicitud(
        int id,
        [FromBody] CitaRechazoSolicitudDto dto,
        CancellationToken ct = default)
    {
        if (id <= 0 || dto is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Indica un motivo válido para rechazar la solicitud." });

        try
        {
            int? actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId)
                ? userId
                : null;
            string ipOrigen = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
            var cita = await _citaService.RechazarSolicitudAsync(id, dto.Motivo, actorId, ct, ipOrigen);
            if (cita is null)
                return NotFound(new { success = false, message = "La solicitud no existe." });

            return Ok(new
            {
                success = true,
                id = cita.IdCita,
                estado = cita.Estado,
                message = "Solicitud rechazada y paciente notificado."
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [EnableRateLimiting("RecordatoriosEnvio")]
    [HttpPost]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista", Policy = "ApiOrCookie")]
    [Route("api/citas/recordatorios/enviar")]
    public async Task<IActionResult> EnviarRecordatorios([FromBody] EnviarRecordatoriosDto dto, CancellationToken ct = default)
    {
        if (dto is null || !ModelState.IsValid || dto.IdsCitas == null || dto.IdsCitas.Count == 0)
            return BadRequest(new { success = false, message = "Debe seleccionar al menos una cita para enviar recordatorios." });

        var (enviados, fallidos, idsEnviados) = await _citaService.EnviarRecordatoriosAsync(dto.IdsCitas, dto.MensajePersonalizado, ct);
        return Ok(new
        {
            success = true,
            enviados,
            fallidos,
            idsEnviados,
            message = enviados > 0
                ? $"Se enviaron {enviados} recordatorio(s) exitosamente por correo electrónico."
                : "No fue posible enviar recordatorios (verifique que los pacientes tengan correo registrado)."
        });
    }

    /// <summary>
    /// Devuelve el catálogo de servicios odontológicos activos de la clínica.
    /// Usado por el modal de solicitud de cita del paciente para cargar los tipos de servicio
    /// disponibles desde la base de datos (en lugar de opciones hardcoded en el HTML).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "ApiOrCookie")]
    [Route("api/servicios")]
    public async Task<IActionResult> ObtenerServicios(CancellationToken ct = default)
    {
        var servicios = await _memoryCache.GetOrCreateAsync(
            CatalogCacheKeys.ServiciosApi,
            async entry =>
            {
                entry.SlidingExpiration = CatalogCacheKeys.SlidingExpiration;
                return await _context.Servicios
                    .AsNoTracking()
                    .Where(s => s.Estado == "activo" || string.IsNullOrEmpty(s.Estado))
                    .OrderBy(s => s.Nombre)
                    .Select(s => new
                    {
                        idServicio = s.IdServicio,
                        nombre = s.Nombre,
                        descripcion = s.Descripcion,
                        precio = s.Precio
                    })
                    .ToListAsync(ct);
            });

        return Ok(new { success = true, data = servicios });
    }


    public sealed class CitaNotasDto { public int IdCita { get; set; } public string? Notas { get; set; } }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Profesional", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/notas")]
    public async Task<IActionResult> ActualizarNotas(int id, [FromBody] CitaNotasDto dto, CancellationToken ct = default)
    {
        if (dto is null || id != dto.IdCita || id <= 0 || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de notas inválidos." });
        var cita = await _citaService.ObtenerPorIdAsync(id, ct);
        if (cita is null) return NotFound(new { success = false, message = "Cita no encontrada." });
        if (!EsProfesionalPropietario(cita)) return Forbid();
        try
        {
            var actualizada = await _citaService.ActualizarNotasAsync(id, dto.Notas ?? string.Empty, ct);
            return Ok(new { success = true, message = "Notas actualizadas correctamente.", id = actualizada!.IdCita, notas = actualizada.Notas ?? string.Empty });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { success = false, message = ex.Message }); }
    }

    public sealed class CambiarEstadoCitaDto { public string? Estado { get; set; } }

    public sealed class CitaReagendarDto
    {
        [System.ComponentModel.DataAnnotations.Required]
        public DateTime FechaHora { get; set; }

        public int? IdConsultorio { get; set; }
    }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista,Profesional", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/reagendar")]
    public async Task<IActionResult> Reagendar(int id, [FromBody] CitaReagendarDto dto, CancellationToken ct = default)
    {
        if (id <= 0 || dto is null || !ModelState.IsValid || dto.FechaHora == default)
            return BadRequest(new { success = false, message = "La nueva fecha y hora son obligatorias." });

        var cita = await _citaService.ObtenerPorIdAsync(id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });
        if (!await TieneOwnershipAsync(cita, ct))
            return Forbid();

        if (dto.FechaHora < ColombiaClock.Now.AddMinutes(-5))
            return BadRequest(new { success = false, message = "La nueva fecha y hora no pueden estar en el pasado." });

        try
        {
            int? actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int usuarioActual)
                ? usuarioActual
                : null;
            var actualizada = await _citaService.ActualizarAsync(id, new CitaApiUpdateDto
            {
                IdCita = cita.IdCita,
                IdPaciente = cita.IdPaciente,
                IdProfesional = cita.IdProfesional,
                IdServicio = cita.IdServicio,
                IdConsultorio = dto.IdConsultorio ?? cita.IdConsultorio,
                FechaHora = dto.FechaHora,
                Estado = cita.Estado,
                Notas = cita.Notas,
                IdEstado = cita.IdEstado,
                IdUsuarioModificacion = actorId
            }, ct, actorId, HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                motivoHistorial: "Cita reagendada desde la agenda.");

            if (actualizada is null)
                return NotFound(new { success = false, message = "Cita no encontrada." });

            return Ok(new { success = true, message = "Cita reagendada correctamente.", id = actualizada.IdCita, fechaHora = actualizada.FechaHora });
        }
        catch (CitaConflictException ex)
        {
            return Conflict(new { success = false, message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /api/citas/{id}/estado
    // Cambia el estado de una cita.
    // Actores: Recepcionista, Profesional y Auxiliar (solo llegada/atención).
    // - Profesional: solo sus propias citas (RN-25).
    // - Recepcionista/Administrador: sin restricción de ownership.
    // ─────────────────────────────────────────────────────────────────────────
    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Administrador,Recepcionista,Profesional,Auxiliar", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambiarEstadoCitaDto dto, CancellationToken ct = default)
    {
        if (id <= 0 || dto is null || !ModelState.IsValid || string.IsNullOrWhiteSpace(dto.Estado))
            return BadRequest(new { success = false, message = "El estado de la cita es obligatorio." });

        var cita = await _citaService.ObtenerPorIdAsync(id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "La cita no existe." });

        // Ownership: Profesional solo puede cambiar estado de sus propias citas (RN-25)
        if (User.IsInRole("Profesional") && !EsProfesionalPropietario(cita))
            return Forbid();

        if (!EstadoCitaHelper.PuedeTransicionarPorRol(
            cita.Estado,
            dto.Estado,
            User.IsInRole("Administrador"),
            User.IsInRole("Recepcionista"),
            User.IsInRole("Profesional"),
            User.IsInRole("Auxiliar")))
        {
            return Forbid();
        }

        try
        {
            int? idUsuarioActor = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;
            string? ipActor = HttpContext.Connection.RemoteIpAddress?.ToString();

            var actualizada = await _citaService.CambiarEstadoAsync(
                id,
                dto.Estado,
                idUsuarioActor,
                ct,
                ipActor);
            if (actualizada is null)
                return NotFound(new { success = false, message = "La cita no existe." });

            string estado = NormalizarEstado(actualizada.Estado);
            if (estado is "confirmada" or "cancelada")
                await EnviarNotificacionCitaAsync(actualizada.IdCita, estado, ct);

            return Ok(new
            {
                success = true,
                id = actualizada.IdCita,
                idEstado = actualizada.IdEstado,
                estado = actualizada.Estado,
                message = $"Cita actualizada a '{actualizada.Estado}' correctamente."
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize(Roles = "Auxiliar,Administrador,Profesional", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/asistencia-procedimiento")]
    public async Task<IActionResult> ObtenerAsistenciaProcedimiento(int id, CancellationToken ct = default)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "Identificador de cita inválido." });

        var cita = await _context.Citas.AsNoTracking().FirstOrDefaultAsync(c => c.IdCita == id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });
        if (User.IsInRole("Profesional") && !EsProfesionalPropietario(cita))
            return Forbid();

        var asistencia = await _context.AsistenciasProcedimiento.AsNoTracking()
            .FirstOrDefaultAsync(a => a.IdCita == id, ct);
        return Ok(new
        {
            success = true,
            data = asistencia is null ? null : new AsistenciaProcedimientoApiDto
            {
                IdCita = asistencia.IdCita,
                Minutos = asistencia.Minutos,
                Inicio = asistencia.Inicio,
                Limpieza = asistencia.Limpieza,
                Esterilizacion = asistencia.Esterilizacion,
                Equipos = asistencia.Equipos,
                ActualizadoEn = asistencia.ActualizadoEn
            }
        });
    }

    [HttpPut]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Roles = "Auxiliar,Administrador,Profesional", Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}/asistencia-procedimiento")]
    public async Task<IActionResult> GuardarAsistenciaProcedimiento(
        int id,
        [FromBody] AsistenciaProcedimientoApiRequest request,
        CancellationToken ct = default)
    {
        if (id <= 0 || request is null || !ModelState.IsValid)
            return BadRequest(new { success = false, message = "Datos de asistencia inválidos." });

        var cita = await _context.Citas.AsNoTracking().FirstOrDefaultAsync(c => c.IdCita == id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });
        if (User.IsInRole("Profesional") && !EsProfesionalPropietario(cita))
            return Forbid();

        var asistencia = await _context.AsistenciasProcedimiento
            .FirstOrDefaultAsync(a => a.IdCita == id, ct);
        if (asistencia is null)
        {
            asistencia = new AsistenciaProcedimiento { IdCita = id };
            _context.AsistenciasProcedimiento.Add(asistencia);
        }

        asistencia.Minutos = request.Minutos;
        if (request.Inicio.HasValue)
            asistencia.Inicio = request.Inicio.Value;
        else if (asistencia.Inicio == default)
            asistencia.Inicio = ColombiaClock.Now;
        asistencia.Limpieza = request.Limpieza;
        asistencia.Esterilizacion = request.Esterilizacion;
        asistencia.Equipos = request.Equipos;
        asistencia.ActualizadoPor = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId) ? userId : null;
        asistencia.ActualizadoEn = ColombiaClock.Now;
        await _context.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            message = "Asistencia del procedimiento guardada.",
            data = new AsistenciaProcedimientoApiDto
            {
                IdCita = asistencia.IdCita,
                Minutos = asistencia.Minutos,
                Inicio = asistencia.Inicio,
                Limpieza = asistencia.Limpieza,
                Esterilizacion = asistencia.Esterilizacion,
                Equipos = asistencia.Equipos,
                ActualizadoEn = asistencia.ActualizadoEn
            }
        });
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DELETE /api/citas/{id}
    // Cancela una cita. Actores autorizados: Administrador, Recepcionista, Paciente
    // y Profesional (solo sus propias citas — RF-20 + RN-25).
    //
    // DISCREPANCIA DOCUMENTADA (A9/M9): RF-20 incluye Profesional; CU-CIT-05 no
    // lo lista explícitamente. Decisión conservadora: se permite al Profesional
    // cancelar únicamente citas donde aparece como prestador asignado, aplicando
    // todas las restricciones (motivo obligatorio, estado, fecha). Un Profesional
    // sin relación con la cita recibe 403.
    // ─────────────────────────────────────────────────────────────────────────
    [HttpDelete]
    [CookieAwareValidateAntiforgeryToken]
    [Authorize(Policy = "ApiOrCookie")]
    [Route("api/citas/{id:int}")]
    public async Task<IActionResult> Cancelar(
        int id,
        [FromBody] CitaCancelacionDto dto,
        CancellationToken ct = default)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "Identificador de cita inválido." });

        // RN-23: motivo obligatorio — validado por [Required] en el DTO
        if (dto is null || !ModelState.IsValid || string.IsNullOrWhiteSpace(dto.Motivo))
            return BadRequest(new { success = false, message = "El motivo de cancelación es obligatorio (RN-23)." });

        var cita = await _citaService.ObtenerPorIdAsync(id, ct);
        if (cita is null)
            return NotFound(new { success = false, message = "Cita no encontrada." });

        // Control de acceso por rol + ownership (RN-25)
        // Profesional: solo sus propias citas (RF-20 permite; CU-CIT-05 no lista —
        //   se aplica restricción de ownership como solución conservadora).
        if (User.IsInRole("Profesional") && !EsProfesionalPropietario(cita))
            return Forbid();

        if (User.IsInRole("Paciente") && !await EsPacientePropietarioAsync(cita, ct))
            return Forbid();

        if (!User.IsInRole("Paciente") &&
            !User.IsInRole("Administrador") &&
            !User.IsInRole("Recepcionista") &&
            !User.IsInRole("Profesional"))
            return Forbid();

        try
        {
            TimeSpan? anticipacionMinima = User.IsInRole("Paciente") ? TimeSpan.FromHours(2) : null;
            string motivo = dto.Motivo.Trim();
            int? idUsuarioActor = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId)
                ? userId
                : null;
            string? ipActor = HttpContext.Connection.RemoteIpAddress?.ToString();

            if (!await _citaService.CancelarAsync(
                    id,
                    motivo,
                    anticipacionMinima,
                    ct,
                    idUsuarioActor: idUsuarioActor,
                    ipOrigen: ipActor))
                return NotFound(new { success = false, message = "Cita no encontrada." });

            return Ok(new { success = true, message = "Cita cancelada exitosamente.", id });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    private int? ObtenerIdUsuarioActor() => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario) ? idUsuario : null;

    private async Task<bool> TieneOwnershipAsync(Cita cita, CancellationToken ct) =>
        User.IsInRole("Administrador") ||
        User.IsInRole("Recepcionista") ||
        (User.IsInRole("Paciente") && await EsPacientePropietarioAsync(cita, ct)) ||
        (User.IsInRole("Profesional") && EsProfesionalPropietario(cita));

    private async Task<bool> EsPacientePropietarioAsync(Cita cita, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idUsuario))
            return false;

        return await _context.Pacientes.AnyAsync(
            p => p.IdPaciente == cita.IdPaciente && p.IdUsuario == idUsuario,
            ct);
    }
    private bool EsProfesionalPropietario(Cita cita) => int.TryParse(User.FindFirstValue("IdProfesional"), out int id) && id == cita.IdProfesional;
    private static string NormalizarEstado(string? estado) => EstadoCitaHelper.Normalize(estado);

    private async Task EnviarNotificacionCitaAsync(int idCita, string estado, CancellationToken ct)
    {
        try
        {
            var cita = await _context.Citas.AsNoTracking().Include(c => c.Paciente).Include(c => c.Profesional).Include(c => c.Servicio).FirstOrDefaultAsync(c => c.IdCita == idCita, ct);
            if (cita?.Paciente is null || string.IsNullOrWhiteSpace(cita.Paciente.Correo)) return;
            await _emailService.SendCitaNotificacionAsync(cita.Paciente.Correo, $"{cita.Paciente.Nombres} {cita.Paciente.Apellidos}".Trim(), cita.FechaHora, cita.Profesional == null ? "Tu profesional" : $"{cita.Profesional.Nombres} {cita.Profesional.Apellidos}".Trim(), cita.Servicio?.Nombre ?? "Consulta", estado);
        }
        catch (Exception ex) { _logger.LogWarning(ex, "No se pudo enviar notificación de cita IdCita={IdCita}", idCita); }
    }
}
