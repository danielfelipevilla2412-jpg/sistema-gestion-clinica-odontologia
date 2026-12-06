
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Entities;

namespace SmileTrack_MVC.Controllers.Api;

[ApiController]
[Route("api/mobile/pqr")]
[Authorize(
    AuthenticationSchemes =
        JwtBearerDefaults.AuthenticationScheme,
    Roles = "Paciente")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public class MobilePqrController : ControllerBase
{
    private readonly AppDbContext _context;

    private static readonly string[] TiposValidos =
    {
        "peticion",
        "queja",
        "reclamo",
        "sugerencia"
    };

    public MobilePqrController(AppDbContext context)
    {
        _context = context;
    }

    // CONSULTAR MIS PQR

    [HttpGet("mis-pqr")]
    public async Task<IActionResult> MisPqr(
        CancellationToken ct)
    {
        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out int idUsuario))
        {
            return Unauthorized();
        }

        var solicitudes = await _context.PQRs
            .AsNoTracking()
            .Where(p =>
                p.IdUsuario == idUsuario &&
                p.Paciente != null &&
                p.Paciente.IdUsuario == idUsuario)
            .OrderByDescending(p => p.FechaCreacion)
            .Select(p => new
            {
                id = p.IdPqr,
                tipo = p.Tipo,
                asunto = p.Asunto,
                descripcion = p.Descripcion,
                estado = p.Estado,
                fechaCreacion = p.FechaCreacion,
                respuesta = p.Respuesta,
                fechaRespuesta = p.FechaRespuesta
            })
            .ToListAsync(ct);

        return Ok(solicitudes);
    }

    // CONSULTAR DETALLE DE UNA PQR

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerDetalle(
        int id,
        CancellationToken ct)
    {
        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out int idUsuario))
        {
            return Unauthorized();
        }

        var solicitud = await _context.PQRs
            .AsNoTracking()
            .Where(p =>
                p.IdPqr == id &&
                p.IdUsuario == idUsuario &&
                p.Paciente != null &&
                p.Paciente.IdUsuario == idUsuario)
            .Select(p => new
            {
                id = p.IdPqr,
                tipo = p.Tipo,
                asunto = p.Asunto,
                descripcion = p.Descripcion,
                estado = p.Estado,
                fechaCreacion = p.FechaCreacion,
                respuesta = p.Respuesta,
                fechaRespuesta = p.FechaRespuesta
            })
            .FirstOrDefaultAsync(ct);

        if (solicitud is null)
        {
            return NotFound(new
            {
                message = "No se encontró la solicitud."
            });
        }

        return Ok(solicitud);
    }

    // REGISTRAR NUEVA PQR

    [HttpPost]
    public async Task<IActionResult> CrearPqr(
        [FromBody] CrearPqrMobileRequest request,
        CancellationToken ct)
    {
        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out int idUsuario))
        {
            return Unauthorized();
        }

        string tipo = (request.Tipo ?? "")
            .Trim()
            .ToLowerInvariant();

        string asunto = (request.Asunto ?? "").Trim();

        string descripcion =
            (request.Descripcion ?? "").Trim();

        if (!TiposValidos.Contains(tipo))
        {
            return BadRequest(new
            {
                success = false,
                message = "Selecciona un tipo de solicitud válido."
            });
        }

        if (asunto.Length < 3 || asunto.Length > 200)
        {
            return BadRequest(new
            {
                success = false,
                message = "El asunto debe tener entre 3 y 200 caracteres."
            });
        }

        if (descripcion.Length < 10 ||
            descripcion.Length > 1000)
        {
            return BadRequest(new
            {
                success = false,
                message = "La descripción debe tener entre 10 y 1000 caracteres."
            });
        }

        var paciente = await _context.Pacientes
            .AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.IdUsuario == idUsuario, ct);

        if (paciente is null)
        {
            return BadRequest(new
            {
                success = false,
                message = "No existe un paciente asociado a tu cuenta."
            });
        }

        bool cedulaValida =
            !string.Equals(
                paciente.TipoDocumento,
                "CC",
                StringComparison.OrdinalIgnoreCase)
            ||
            (paciente.Documento is
                { Length: >= 1 and <= 10 }
            &&
            paciente.Documento.All(
                d => d is >= '0' and <= '9'));

        if (!cedulaValida)
        {
            return BadRequest(new
            {
                success = false,
                message = "La cédula registrada debe contener hasta 10 dígitos. Solicita la corrección de tu ficha."
            });
        }

        var nuevaPqr = new PqrEntity
        {
            IdPaciente = paciente.IdPaciente,
            IdUsuario = idUsuario,
            Tipo = tipo,
            Asunto = asunto,
            Descripcion = descripcion,
            Estado = "recibida",
            Prioridad = "media",
            FechaCreacion = DateTime.Now
        };

        _context.PQRs.Add(nuevaPqr);

        await _context.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            message = "PQR registrada exitosamente.",
            id = nuevaPqr.IdPqr
        });
    }
}

public class CrearPqrMobileRequest
{
    public string Tipo { get; set; } = "";

    public string Asunto { get; set; } = "";

    public string Descripcion { get; set; } = "";
}
