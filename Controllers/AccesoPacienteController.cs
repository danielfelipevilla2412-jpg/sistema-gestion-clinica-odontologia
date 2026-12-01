using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using SmileTrack_MVC.Services.Email;

namespace SmileTrack_MVC.Controllers;

[Route("acceso-paciente")]
public sealed class AccesoPacienteController(
    AppDbContext db, IDataProtectionProvider protection, IEmailService email,
    IConfiguration configuration, ILogger<AccesoPacienteController> logger) : Controller
{
    private readonly ITimeLimitedDataProtector _links =
        protection.CreateProtector("SmileTrack.ActivacionPaciente.v1").ToTimeLimitedDataProtector();

    [HttpPost("invitar/{id:int}")]
    [Authorize(Roles = "Administrador,Recepcionista")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("RegisterByIp")]
    public async Task<IActionResult> Invitar(int id, [FromForm] bool volverFicha, CancellationToken ct)
    {
        IActionResult Resultado(int codigo, string estado, string mensaje)
        {
            if (!volverFicha) return StatusCode(codigo, new { estado, mensaje });
            TempData["EstadoInvitacionPortal"] = mensaje;
            return LocalRedirect($"/gestion-de-pacientes/{id}");
        }

        var paciente = await db.Pacientes.AsNoTracking().SingleOrDefaultAsync(p => p.IdPaciente == id, ct);
        if (paciente is null) return NotFound();
        if (paciente.IdUsuario.HasValue) return Resultado(200, "activa", "La ficha ya tiene una cuenta vinculada.");
        var correo = paciente.Correo?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(correo) || !new EmailAddressAttribute().IsValid(correo))
            return Resultado(400, "sinCorreo", "La ficha está guardada. Agrega un correo válido para invitar al paciente.");

        if (await CorreoOcupado(id, correo, ct))
            return Resultado(409, "conflicto", "El correo ya pertenece a otra cuenta o ficha. Revisa el vínculo antes de invitar.");

        var origen = configuration["PortalPaciente:OrigenPublico"] ?? "https://smiletrack.lat";
        if (!Uri.TryCreate(origen, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            return Resultado(503, "pendiente", "Configura la dirección HTTPS del portal para enviar la invitación.");

        var token = _links.Protect($"{id}:{correo}", TimeSpan.FromHours(24));
        var enlace = $"{uri.GetLeftPart(UriPartial.Authority)}/acceso-paciente/activar?token={Uri.EscapeDataString(token)}";
        try
        {
            await email.SendPatientActivationAsync(correo, enlace, ct);
            return Resultado(200, "pendiente", "Invitación enviada. El paciente tiene 24 horas para activar su cuenta.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Falló el envío de invitación para paciente {PacienteId}. Tipo: {Tipo}", id, ex.GetType().Name);
            return Resultado(503, "pendiente", "La ficha está guardada. No se pudo enviar el correo. Puedes reintentar.");
        }
    }

    [HttpGet("activar")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Activar(string? token, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!LeerInvitacion(token, out var id, out var correo) ||
            !await db.Pacientes.AnyAsync(p => p.IdPaciente == id && p.IdUsuario == null
                && p.Correo != null && p.Correo.ToLower() == correo, ct))
            return Pantalla(null, "El enlace venció, ya se usó o el correo cambió. Solicita otra invitación en Recepción.");
        return Pantalla(token);
    }

    [HttpPost("activar")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("RegisterByIp")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ActivarCuenta(string? token, string? contrasena, string? confirmar, bool acepta, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!LeerInvitacion(token, out var id, out var correo))
            return Pantalla(null, "El enlace es inválido o venció. Solicita otra invitación en Recepción.");
        if (string.IsNullOrEmpty(contrasena) || contrasena.Length > 100 || Encoding.UTF8.GetByteCount(contrasena) > 72
            || !Regex.IsMatch(contrasena, AuthPasswordPolicy.Pattern, RegexOptions.None, TimeSpan.FromMilliseconds(250)))
            return Pantalla(token, AuthPasswordPolicy.ErrorMessage + " Máximo 72 bytes.");
        if (contrasena != confirmar || !acepta)
            return Pantalla(token, "Confirma la contraseña y marca la autorización para continuar.");

        var hash = BCrypt.Net.BCrypt.HashPassword(contrasena, workFactor: 11);
        var strategy = db.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var paciente = await db.Pacientes.SingleOrDefaultAsync(p => p.IdPaciente == id, ct);
                if (paciente is null || paciente.IdUsuario.HasValue ||
                    !string.Equals(paciente.Correo?.Trim(), correo, StringComparison.OrdinalIgnoreCase) ||
                    await CorreoOcupado(id, correo, ct))
                    return Pantalla(null, "La invitación ya no está disponible. Consulta en Recepción.");

                var rol = await db.Roles.SingleOrDefaultAsync(r => r.NombreRol == "Paciente", ct);
                if (rol is null) return Pantalla(token, "El acceso al portal no está disponible en este momento.");

                var usuario = new Usuario
                {
                    Nombre = paciente.Nombres, Apellidos = paciente.Apellidos, Correo = correo,
                    Contrasena = hash, IdRol = rol.IdRol, Estado = "activo",
                    FechaNacimiento = paciente.FechaNacimiento, VersionConsentimiento = "DEMO 0.1",
                    FechaConsentimiento = DateTime.UtcNow,
                    IpConsentimiento = HttpContext.Connection.RemoteIpAddress?.ToString()
                };
                db.Usuarios.Add(usuario);
                paciente.Usuario = usuario;
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                TempData["CuentaActivada"] = true;
                return RedirectToAction(nameof(ActivacionConfirmada));
            });
        }
        catch (DbUpdateException)
        {
            return Pantalla(token, "No se pudo vincular la cuenta. Si ya puedes ingresar, usa tu contraseña. Si el problema continúa, consulta en Recepción.");
        }
    }

    [HttpGet("confirmada")]
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ActivacionConfirmada() => Pantalla(null,
        TempData["CuentaActivada"] is true ? "Tu cuenta está activa. Inicia sesión y revisa tu teléfono y ciudad en Mi Perfil." : "Ingresa al portal de SmileTrack.");

    private async Task<bool> CorreoOcupado(int id, string correo, CancellationToken ct) =>
        await db.Usuarios.AnyAsync(u => u.Correo.ToLower() == correo, ct)
        || await db.Pacientes.AnyAsync(p => p.IdPaciente != id && p.Correo != null && p.Correo.ToLower() == correo, ct);

    private bool LeerInvitacion(string? token, out int id, out string correo)
    {
        id = 0;
        correo = "";
        if (string.IsNullOrEmpty(token) || token.Length > 2048) return false;
        try
        {
            var datos = _links.Unprotect(token).Split(':', 2);
            if (datos.Length != 2 || !int.TryParse(datos[0], out id) || id <= 0) return false;
            correo = datos[1];
            return correo.Length > 0;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }
    }

    private IActionResult Pantalla(string? token, string? mensaje = null)
    {
        ViewData["Mensaje"] = mensaje;
        return View("~/Views/Acceso_Y_Seguridad/activar-paciente/index.cshtml", token);
    }
}
