using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmileTrack_MVC.Controllers;
using Xunit;
using System;
using System.IO;
using System.Threading.Tasks;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class SecurityAuditRegressionTests
{
    [Fact]
    public void ViewProxy_NoPermiteRenderizarVistasPorRuta()
    {
        var controller = new ViewProxyController();

        var result = controller.Render("Acceso_Y_Seguridad/login/index.cshtml");

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public void Reportes_OperacionGenerarTieneRolesExplicitos()
    {
        var attributes = typeof(ReportesController)
            .GetMethod(nameof(ReportesController.GenerarReporte))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false);
        var authorize = Assert.IsType<AuthorizeAttribute>(Assert.Single(attributes));

        Assert.Equal("Administrador,Recepcionista,Profesional", authorize.Roles);
    }

    [Fact]
    public void Reportes_DescargaTieneAutorizacionPorRol()
    {
        var attributes = typeof(ReportesController)
            .GetMethod(nameof(ReportesController.DescargarReporte))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false);
        var authorize = Assert.IsType<AuthorizeAttribute>(Assert.Single(attributes));

        Assert.Equal("Administrador,Recepcionista,Profesional", authorize.Roles);
    }

    [Fact]
    public async Task ValidadorAdjunto_RechazaContenidoQueNoCoincideConMime()
    {
        await using var stream = new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D]);
        IFormFile file = new FormFile(stream, 0, stream.Length, "archivo", "archivo.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        var result = await SmileTrack_MVC.Helpers.SecureFileValidation.ValidarImagenOpcionAsync(file);

        Assert.False(result.Valido);
    }

    [Fact]
    public async Task ValidadorEvidencia_AceptaPdfConFirmaBinaria()
    {
        await using var stream = new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34]);
        IFormFile file = new FormFile(stream, 0, stream.Length, "evidencia", "evidencia.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };

        var result = await SmileTrack_MVC.Helpers.SecureFileValidation.ValidarEvidenciaPqrAsync(file);

        Assert.True(result.Valido);
        Assert.Equal(".pdf", result.Extension);
    }

    [Fact]
    public void AdjuntosPublicos_QuedanFueraDeStaticFiles()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "Program.cs")))
        {
            directory = directory.Parent;
        }
        Assert.NotNull(directory);
        var programSource = File.ReadAllText(Path.Combine(directory!.FullName, "Program.cs"));

        Assert.Contains("/uploads/pacientes", programSource, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/uploads/pqr", programSource, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Status404NotFound", programSource, StringComparison.OrdinalIgnoreCase);
    }
}
