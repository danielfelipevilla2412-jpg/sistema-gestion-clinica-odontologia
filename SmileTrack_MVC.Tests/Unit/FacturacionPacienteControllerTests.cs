using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Controllers;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Services.Facturacion;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class FacturacionPacienteControllerTests
{
    [Fact]
    public async Task Index_MuestraSoloFacturasDelPacienteAutenticado()
    {
        await using var db = CrearContext();
        db.Pacientes.AddRange(CrearPaciente(1, 42), CrearPaciente(2, 84));
        db.Facturas.AddRange(
            CrearFactura(1, 1, "FAC-001"),
            CrearFactura(2, 2, "FAC-002"));
        await db.SaveChangesAsync();

        var controller = CrearControlador(db, 42);

        var result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        var facturas = Assert.IsAssignableFrom<IReadOnlyList<FacturaListItemDto>>(result.Model);

        var factura = Assert.Single(facturas);
        Assert.Equal("FAC-001", factura.Numero);
        Assert.Equal(75000m, factura.Pendiente);
    }

    [Fact]
    public async Task Detalle_OcultaFacturaDeOtroPacienteYDevuelveHistorialPropio()
    {
        await using var db = CrearContext();
        db.Pacientes.AddRange(CrearPaciente(1, 42), CrearPaciente(2, 84));
        var propia = CrearFactura(1, 1, "FAC-001");
        propia.Pagos.Add(new PagoFactura
        {
            IdPago = 1,
            Monto = 25000m,
            MetodoPago = "tarjeta",
            Estado = "pendiente",
            Referencia = "SIM-001",
            RegistradoPor = 1,
            FechaUtc = DateTime.UtcNow
        });
        db.Facturas.AddRange(propia, CrearFactura(2, 2, "FAC-002"));
        await db.SaveChangesAsync();

        var controller = CrearControlador(db, 42);

        var result = Assert.IsType<ViewResult>(await controller.Detalle(1, CancellationToken.None));
        var factura = Assert.IsType<FacturaDto>(result.Model);
        Assert.Equal("pendiente", Assert.Single(factura.Pagos).Estado);
        Assert.IsType<NotFoundResult>(await controller.Detalle(2, CancellationToken.None));
    }

    private static AppDbContext CrearContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static FacturacionPacienteController CrearControlador(AppDbContext db, int idUsuario)
    {
        var controller = new FacturacionPacienteController(db, new FacturacionService(db));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, idUsuario.ToString()),
                    new Claim(ClaimTypes.Role, "Paciente")
                ], "TestAuth"))
            }
        };
        return controller;
    }

    private static Paciente CrearPaciente(int id, int idUsuario) => new()
    {
        IdPaciente = id,
        IdUsuario = idUsuario,
        TipoDocumento = "CC",
        Documento = $"100{id}",
        Nombres = "Paciente",
        Apellidos = "Prueba",
        FechaNacimiento = new DateTime(1990, 1, 1),
        Estado = "activo"
    };

    private static Factura CrearFactura(int id, int idPaciente, string numero) => new()
    {
        IdFactura = id,
        IdPaciente = idPaciente,
        NumeroFactura = numero,
        FechaFactura = DateTime.Today,
        Subtotal = 100000m,
        Total = 100000m,
        MontoPagado = 25000m,
        Estado = "parcial",
        Detalles =
        [
            new DetalleFactura
            {
                Descripcion = "Consulta",
                Cantidad = 1,
                PrecioUnitario = 100000m,
                SubtotalLinea = 100000m
            }
        ]
    };
}
