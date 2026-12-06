
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Services.Facturacion;

namespace SmileTrack_MVC.Controllers.Api;

[ApiController]
[Route("api/mobile/facturas")]
[Authorize(
    AuthenticationSchemes =
        JwtBearerDefaults.AuthenticationScheme,
    Roles = "Paciente")]
public class MobileFacturacionController : ControllerBase
{

private readonly AppDbContext _context;

private readonly FacturaPdfService _facturaPdfService;

public MobileFacturacionController(
    AppDbContext context,
    FacturaPdfService facturaPdfService)
{
    _context = context;
    _facturaPdfService = facturaPdfService;
}


    [HttpGet("mis-facturas")]
    public async Task<IActionResult> MisFacturas(
        CancellationToken cancellationToken)
    {
        string? idUsuarioTexto =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (!int.TryParse(
            idUsuarioTexto, out int idUsuario))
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
                message = "No se encontró un paciente asociado."
            });
        }

        var facturas = await _context.Facturas
            .AsNoTracking()
            .Where(f =>
                f.IdPaciente == paciente.IdPaciente)
            .OrderByDescending(f => f.FechaFactura)
            .Select(f => new
            {
                id = f.IdFactura,
                numeroFactura = f.NumeroFactura,
                fechaFactura = f.FechaFactura,
                subtotal = f.Subtotal,
                descuento = f.Descuento,
                total = f.Total,
                montoPagado = f.MontoPagado,

                saldoPendiente =
                    f.Estado == "anulada"
                    ? 0m
                    : f.Total > f.MontoPagado
                        ? f.Total - f.MontoPagado
                        : 0m,

                estado = f.Estado,
                fechaPago = f.FechaPago
            })
            .ToListAsync(cancellationToken);

        return Ok(facturas);
    }


[HttpGet("{id:int}/detalle")]
public async Task<IActionResult> ObtenerDetalle(
    int id,
    CancellationToken cancellationToken)
{
    string? idUsuarioTexto =
        User.FindFirstValue(ClaimTypes.NameIdentifier);

    if (!int.TryParse(idUsuarioTexto, out int idUsuario))
    {
        return Unauthorized(new
        {
            message = "Token de usuario inválido."
        });
    }

    var factura = await _context.Facturas
        .AsNoTracking()
        .Where(f =>
            f.IdFactura == id &&
            f.Paciente != null &&
            f.Paciente.IdUsuario == idUsuario)
        .Select(f => new
        {
            id = f.IdFactura,
            numeroFactura = f.NumeroFactura,
            fechaFactura = f.FechaFactura,
            subtotal = f.Subtotal,
            descuento = f.Descuento,
            total = f.Total,
            montoPagado = f.MontoPagado,

            saldoPendiente =
                f.Estado == "anulada"
                ? 0m
                : f.Total > f.MontoPagado
                    ? f.Total - f.MontoPagado
                    : 0m,

            estado = f.Estado,
            fechaPago = f.FechaPago,

            detalles = f.Detalles
                .OrderBy(d => d.IdDetalle)
                .Select(d => new
                {
                    id = d.IdDetalle,
                    descripcion = d.Descripcion,
                    cantidad = d.Cantidad,
                    precioUnitario = d.PrecioUnitario,
                    descuento = d.Descuento,
                    subtotalLinea = d.SubtotalLinea
                })
                .ToList(),

            pagos = f.Pagos
                .OrderByDescending(p => p.FechaUtc)
                .Select(p => new
                {
                    id = p.IdPago,
                    monto = p.Monto,
                    metodoPago = p.MetodoPago,
                    estado = p.Estado,
                    referencia = p.Referencia,
                    fechaUtc = p.FechaUtc
                })
                .ToList()
        })
        .FirstOrDefaultAsync(cancellationToken);

    if (factura is null)
    {
        return NotFound(new
        {
            message = "No se encontró la factura solicitada."
        });
    }

    return Ok(factura);
}


[HttpGet("{id:int}/pdf")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public async Task<IActionResult> DescargarPdf(
    int id,
    CancellationToken cancellationToken)
{
    string? idUsuarioTexto =
        User.FindFirstValue(
            ClaimTypes.NameIdentifier);

    if (!int.TryParse(
        idUsuarioTexto, out int idUsuario))
    {
        return Unauthorized();
    }

    var factura = await _context.Facturas
        .AsNoTracking()
        .Where(f =>
            f.IdFactura == id &&
            f.Paciente != null &&
            f.Paciente.IdUsuario == idUsuario)
        .Select(f => new
        {
            f.IdFactura,
            f.MontoPagado,
            f.Estado
        })
        .FirstOrDefaultAsync(cancellationToken);

    if (factura is null)
    {
        return NotFound(new
        {
            message = "No se encontró la factura solicitada."
        });
    }

    if (factura.Estado == "anulada")
    {
        return Conflict(new
        {
            message = "No puedes descargar una factura anulada."
        });
    }

    if (factura.MontoPagado <= 0)
    {
        return Conflict(new
        {
            message = "La factura debe tener al menos un pago registrado."
        });
    }

    var pdf = await _facturaPdfService
        .GenerarPdfAsync(
            id,
            cancellationToken);

    if (pdf is null)
    {
        return NotFound(new
        {
            message = "No fue posible generar el comprobante."
        });
    }

    Response.Headers["Referrer-Policy"] =
        "no-referrer";

    return File(
        pdf,
        "application/pdf",
        $"SmileTrack-Comprobante-Academico-{id}.pdf");
}


}
