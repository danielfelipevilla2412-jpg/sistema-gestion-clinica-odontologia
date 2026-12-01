using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Services.Facturacion;

namespace SmileTrack_MVC.Controllers;

[Authorize(Roles = "Paciente")]
[Route("facturacion-y-pagos")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FacturacionPacienteController(
    AppDbContext db,
    IFacturacionService facturacion) : Controller
{
    [HttpGet("st-pac-05-facturacion")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var idPaciente = await ObtenerPacienteActualAsync(ct);
        if (!idPaciente.HasValue)
        {
            ViewData["PerfilSinVincular"] = true;
            return View(
                "~/Views/Facturacion_Y_Pagos/st-pac-05-facturacion/Index.cshtml",
                Array.Empty<FacturaListItemDto>());
        }

        var facturas = await facturacion.ListarPorPacienteAsync(idPaciente.Value, ct);
        return View("~/Views/Facturacion_Y_Pagos/st-pac-05-facturacion/Index.cshtml", facturas);
    }

    [HttpGet("st-pac-05-facturacion/{id:int}")]
    public async Task<IActionResult> Detalle(int id, CancellationToken ct)
    {
        var idPaciente = await ObtenerPacienteActualAsync(ct);
        if (!idPaciente.HasValue)
            return NotFound();

        var factura = await facturacion.ObtenerPorPacienteAsync(id, idPaciente.Value, ct);
        return factura is null
            ? NotFound()
            : View("~/Views/Facturacion_Y_Pagos/st-pac-05-facturacion/Detalle.cshtml", factura);
    }

    private async Task<int?> ObtenerPacienteActualAsync(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idUsuario))
            return null;

        return await db.Pacientes
            .AsNoTracking()
            .Where(paciente => paciente.IdUsuario == idUsuario)
            .Select(paciente => (int?)paciente.IdPaciente)
            .SingleOrDefaultAsync(ct);
    }
}
