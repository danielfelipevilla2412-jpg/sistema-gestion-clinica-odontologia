using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Services.Facturacion;

namespace SmileTrack_MVC.Controllers;

[Authorize(Roles = "Administrador,Recepcionista")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("facturacion-y-pagos/facturas/{id:int}/pagos")]
public sealed class PagosController(
    IFacturacionService facturacion, PagoService pagos, IConfiguration configuracion,
    IDataProtectionProvider proteccion) : Controller
{
    private readonly ITimeLimitedDataProtector _operaciones = proteccion
        .CreateProtector("SmileTrack.RegistroPago.v1").ToTimeLimitedDataProtector();

    [HttpGet]
    public async Task<IActionResult> Index(int id, string? monto, bool academico, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario)) return Forbid();
        if (academico && (!Demo || !User.IsInRole("Recepcionista"))) return Forbid();
        var formulario = new RegistroPago
        {
            Metodo = academico && Demo ? MetodoPago.Simulacion : MetodoPago.Efectivo,
            Resultado = EstadoPago.Pendiente,
            Monto = monto ?? "",
            Operacion = _operaciones.Protect(FormattableString.Invariant($"{usuario}:{id}:{Guid.NewGuid():N}"), TimeSpan.FromMinutes(30))
        };
        return await Mostrar(id, formulario, ct);
    }

    [HttpPost]
    [Authorize(Roles = "Recepcionista")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar(int id, RegistroPago formulario, string? canal, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario)) return Forbid();
        if (!ModelState.IsValid) return await Mostrar(id, formulario, ct);

        if (formulario.Metodo == MetodoPago.Datafono && canal == "online")
        {
            if (!Demo) return Forbid();
            return RedirectToAction(nameof(Index), new { id, monto = formulario.Monto, academico = true });
        }

        Guid operacion;
        try
        {
            var datos = _operaciones.Unprotect(formulario.Operacion).Split(':');
            if (datos.Length != 3 || datos[0] != usuario.ToString(CultureInfo.InvariantCulture) ||
                datos[1] != id.ToString(CultureInfo.InvariantCulture) || !Guid.TryParseExact(datos[2], "N", out operacion))
                return BadRequest();
        }
        catch (CryptographicException)
        {
            TempData["PagoMensaje"] = "La sesión del formulario venció. Revisa los datos e intenta de nuevo.";
            return RedirectToAction(nameof(Index), new { id });
        }

        try
        {
            if (await pagos.RegistrarAsync(id, usuario, operacion, formulario, Demo, ct) is null) return NotFound();
            TempData["PagoMensaje"] = "Operación registrada. Solo los pagos aprobados reducen el saldo.";
            return RedirectToAction(nameof(Index), new { id });
        }
        catch (InvalidOperationException error)
        {
            ModelState.AddModelError(string.Empty, error.Message);
            return await Mostrar(id, formulario, ct);
        }
    }

    [HttpPost("{pagoId:int}/resolver")]
    [Authorize(Roles = "Recepcionista")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolver(int id, int pagoId, EstadoPago resultado, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario)) return Forbid();
        try
        {
            if (!await facturacion.ResolverPagoAsync(id, pagoId, resultado, usuario, ct)) return NotFound();
            TempData["PagoMensaje"] = "Operación actualizada.";
        }
        catch (InvalidOperationException error)
        {
            TempData["PagoMensaje"] = error.Message;
        }
        return RedirectToAction(nameof(Index), new { id });
    }

    private bool Demo => configuracion.GetValue<bool>("Facturacion:PagosAcademicos");

    private async Task<IActionResult> Mostrar(int id, RegistroPago formulario, CancellationToken ct)
    {
        var factura = await facturacion.ObtenerAsync(id, ct);
        if (factura is null) return NotFound();
        ViewData["Factura"] = factura;
        ViewData["Demo"] = Demo;
        return View(Demo && formulario.Metodo == MetodoPago.Simulacion ? "Pasarela" : "Index", formulario);
    }
}
