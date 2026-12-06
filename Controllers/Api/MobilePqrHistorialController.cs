
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;

namespace SmileTrack_MVC.Controllers.Api;

[ApiController]
[Route("api/mobile/pqr")]
[Authorize(
    AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme,
    Roles = "Paciente")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MobilePqrHistorialController : ControllerBase
{
    private readonly AppDbContext _context;

    public MobilePqrHistorialController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("{id:int}/historial")]
    public async Task<IActionResult> ObtenerHistorial(
        int id,
        CancellationToken cancellationToken)
    {
        string? idUsuarioTexto =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(idUsuarioTexto, out int idUsuario)
            || idUsuario <= 0)
        {
            return Unauthorized();
        }

        // Verificar que la PQR pertenece al paciente.
        var solicitud = await _context.PQRs
            .AsNoTracking()
            .Where(p =>
                p.IdPqr == id &&
                p.IdUsuario == idUsuario &&
                p.Paciente != null &&
                p.Paciente.IdUsuario == idUsuario)
            .Select(p => new
            {
                p.IdPqr,
                p.FechaCreacion
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (solicitud is null)
        {
            return NotFound(new
            {
                message = "No se encontró la solicitud."
            });
        }

        // Consultar los movimientos registrados.
        var movimientos = await _context.PqrHistorial
            .AsNoTracking()
            .Where(h =>
                h.IdPqr == id &&
                (h.TipoEvento == "estado" ||
                 h.TipoEvento == "respuesta"))
            .OrderBy(h => h.FechaEvento)
            .ThenBy(h => h.IdHistorial)
            .Select(h => new
            {
                h.IdHistorial,
                h.EstadoNuevo,
                h.TipoEvento,
                h.Respuesta,
                h.FechaEvento
            })
            .ToListAsync(cancellationToken);

        var historial = movimientos.Select(h => new
        {
            id = h.IdHistorial,

            estado = h.EstadoNuevo,

            descripcion = h.TipoEvento == "respuesta"
                ? h.Respuesta ?? "Respuesta registrada."
                : ObtenerDescripcion(h.EstadoNuevo),

            fecha = DateTime.SpecifyKind(
                h.FechaEvento,
                DateTimeKind.Utc)
        }).ToList();

        return Ok(historial);
    }

    private static string ObtenerDescripcion(string estado)
    {
        return estado.ToLowerInvariant() switch
        {
            "recibida" =>
                "Tu solicitud fue recibida correctamente.",

            "en_proceso" =>
                "La clínica está revisando tu solicitud.",

            "resuelta" =>
                "La clínica ha resuelto tu solicitud.",

            "cerrada" =>
                "El proceso de atención ha finalizado.",

            "rechazada" =>
                "La solicitud fue rechazada.",

            _ =>
                "El estado de la solicitud fue actualizado."
        };
    }
}
