using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Services.Facturacion;

namespace SmileTrack_MVC.Controllers;

[Route("facturacion-y-pagos/facturas")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FacturaEntregaController(
    IFacturacionService facturacion,
    AppDbContext db,
    IConfiguration configuration, IDataProtectionProvider proteccion) : Controller
{
    private const string Personal = "Administrador,Recepcionista";

    private readonly ITimeLimitedDataProtector _enlaces = proteccion
        .CreateProtector("SmileTrack.Comprobante.Qr.v1").ToTimeLimitedDataProtector();

    [HttpGet("{id:int}/entrega")]
    [Authorize(Roles = Personal)]
    public async Task<IActionResult> Entrega(int id, CancellationToken ct)
    {
        var factura = await facturacion.ObtenerAsync(id, ct);
        if (factura is null) return NotFound();

        return View("~/Views/Facturacion_Y_Pagos/Entrega.cshtml", factura);
    }

    [HttpGet("{id:int}/qr")]
    [Authorize(Roles = Personal)]
    public async Task<IActionResult> Qr(int id, CancellationToken ct)
    {
        if (!await db.Facturas.AnyAsync(f => f.IdFactura == id && f.MontoPagado > 0 && f.Estado != "anulada", ct)) return NotFound();

        var token = _enlaces.Protect(id.ToString(CultureInfo.InvariantCulture), TimeSpan.FromMinutes(10));
        var ruta = Url.Action(nameof(Descargar), new { id, token })!;
        var enlace = Uri.TryCreate(configuration["Facturacion:UrlPublica"], UriKind.Absolute, out var basePublica)
            && basePublica.Scheme is "http" or "https"
            ? new Uri(basePublica, ruta).AbsoluteUri
            : Url.Action(nameof(Descargar), null, new { id, token }, Request.Scheme)!;
        using var datos = QRCodeGenerator.GenerateQrCode(enlace, QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(datos);
        return File(qr.GetGraphic(6), "image/png");
    }

    [HttpGet("{id:int}/pdf")]
    [AllowAnonymous]
    public async Task<IActionResult> Descargar(int id, CancellationToken ct, string? token = null)
    {
        var factura = await facturacion.ObtenerAsync(id, ct);
        if (factura is null) return NotFound();

        if (factura.MontoPagado <= 0 || factura.Estado == "anulada") return NotFound();

        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                if (_enlaces.Unprotect(token) != id.ToString(CultureInfo.InvariantCulture)) return NotFound();
            }
            catch (CryptographicException) { return NotFound(); }
        }
        else if (!User.IsInRole("Administrador") && !User.IsInRole("Recepcionista"))
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario) ||
                !await db.Pacientes.AnyAsync(p => p.IdPaciente == factura.IdPaciente && p.IdUsuario == usuario, ct))
                return NotFound();
        }

        Response.Headers["Referrer-Policy"] = "no-referrer";
        var moneda = CultureInfo.GetCultureInfo("es-CO");
        string Cop(decimal valor) => valor.ToString("N2", moneda) + " COP";
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Margin(36);
            pagina.DefaultTextStyle(estilo => estilo.FontSize(11));
            pagina.Header().Text($"SmileTrack · Comprobante académico {factura.Numero}").FontSize(18).Bold();
            pagina.Footer().AlignCenter().Text("Uso académico · Sin validez fiscal").FontSize(10);
            pagina.Content().PaddingTop(16).Column(columna =>
            {
                columna.Spacing(8);
                columna.Item().Text($"Fecha: {factura.Fecha:dd/MM/yyyy} · Estado: {factura.Estado}");
                columna.Item().Text($"Paciente: {factura.Paciente}");
                foreach (var detalle in factura.Detalles)
                    columna.Item().Text($"{detalle.Cantidad} × {detalle.Descripcion} · {Cop(detalle.Subtotal)}");
                columna.Item().Text($"Total: {Cop(factura.Total)}").Bold();
                columna.Item().Text($"Abonado: {Cop(factura.MontoPagado)}");
                columna.Item().Text($"Saldo pendiente: {Cop(factura.Pendiente)}");
                if (factura.Pagos.Any(p => p.Referencia?.StartsWith("SIM-", StringComparison.Ordinal) == true))
                    columna.Item().Text("Incluye pagos simulados para fines académicos.").Bold();
            });
        })).GeneratePdf();

        return File(pdf, "application/pdf", $"SmileTrack-Comprobante-Academico-{id}.pdf");
    }
}
