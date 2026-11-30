/**
 * ============================================
 * SmileTrack — Módulo: Gestión de Citas
 * Componente: MobileCitasController
 * ============================================
 * Archivo: Controllers/Api/MobileCitasController.cs
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Proporciona un endpoint API simplificado y autenticado exclusivamente vía JWT Bearer
 * para la aplicación móvil del paciente. Permite consultar el listado de "Mis Citas"
 * vinculadas directamente a la cuenta del usuario logueado.
 *
 * REGLAS DE NEGOCIO PRINCIPALES:
 * - Extracción estricta del claim NameIdentifier para mapear Paciente por IdUsuario.
 * - Filtra únicamente citas activas no eliminadas, ordenadas descendentemente por fecha/hora.
 * - Formatea la salida JSON ligera optimizada para dispositivos móviles (red reducida).
 *
 * DEPENDENCIAS TÉCNICAS:
 * - AppDbContext, JwtBearerDefaults
 * ============================================
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;

namespace SmileTrack_MVC.Controllers.Api;

[ApiController]
[Route("api/mobile/citas")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MobileCitasController : ControllerBase
{
    private readonly AppDbContext _context;

    public MobileCitasController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("mis-citas")]
    public Task<IActionResult> MisCitas(CancellationToken cancellationToken)
        => MisCitas(1, 20, cancellationToken);

    public async Task<IActionResult> MisCitas(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 20);

        string? idUsuarioTexto =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(idUsuarioTexto, out int idUsuario))
        {
            return Unauthorized(new
            {
                message = "Token de usuario inválido."
            });
        }

        var paciente = await _context.Pacientes
            .AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.IdUsuario == idUsuario,
                cancellationToken);

        if (paciente is null)
        {
            return NotFound(new
            {
                message = "No se encontró un paciente asociado al usuario."
            });
        }

        var consulta = _context.Citas
            .AsNoTracking()
            .Where(c =>
                c.IdPaciente == paciente.IdPaciente &&
                c.FechaHora >= ColombiaClock.Today)
            .OrderBy(c => c.FechaHora)
            .Select(c => new
            {
                id = c.IdCita,
                servicio = c.Servicio != null
                    ? c.Servicio.Nombre
                    : "Consulta odontológica",

                profesional = c.Profesional != null
                    ? c.Profesional.Nombres + " " + c.Profesional.Apellidos
                    : "Profesional por asignar",

                fechaHora = c.FechaHora,
                estado = c.EstadoCita != null
                    ? c.EstadoCita.NombreEstado
                    : c.Estado,

                notas = c.Notas
            });

        var total = await consulta.CountAsync(cancellationToken);
        var citas = await consulta
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        Response.Headers["X-Page"] = page.ToString();
        Response.Headers["X-Page-Size"] = pageSize.ToString();
        Response.Headers["X-Total-Count"] = total.ToString();
        Response.Headers["X-Total-Pages"] = (total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize)).ToString();

        return Ok(citas);
    }
}