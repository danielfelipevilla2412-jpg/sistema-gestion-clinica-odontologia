using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Controllers.Api;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Entities;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class MobileCitasControllerTests
{
    private static AppDbContext CrearContexto()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static MobileCitasController CrearControlador(AppDbContext db, int? idUsuario = 10)
    {
        var controller = new MobileCitasController(db);

        var claims = new List<Claim>();
        if (idUsuario.HasValue)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, idUsuario.Value.ToString()));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
            }
        };

        return controller;
    }

    private static int Contar(IEnumerable datos)
    {
        int total = 0;
        foreach (var _ in datos) total++;
        return total;
    }

    [Fact]
    public async Task MisCitas_SinClaimDeUsuario_RetornaUnauthorized()
    {
        await using var db = CrearContexto();
        var controller = CrearControlador(db, idUsuario: null);

        var result = await controller.MisCitas(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task MisCitas_PacienteInexistente_RetornaNotFound()
    {
        await using var db = CrearContexto();
        var controller = CrearControlador(db, idUsuario: 99);

        var result = await controller.MisCitas(CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task MisCitas_ConCitasFuturas_RetornaOkConListado()
    {
        await using var db = CrearContexto();
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = 1,
            IdUsuario = 10,
            Nombres = "Ana",
            Apellidos = "Prueba",
            Estado = "activo"
        });
        db.Servicios.Add(new Servicio { IdServicio = 1, Nombre = "Consulta", Estado = "activo" });
        db.Profesionales.Add(new Profesional
        {
            IdProfesional = 1,
            Nombres = "Luis",
            Apellidos = "Ortiz",
            RegistroMedico = "RM-MOVIL",
            Estado = "activo"
        });
        db.EstadosCita.Add(new EstadoCita { IdEstado = 1, NombreEstado = "Programada" });
        db.Citas.Add(new Cita
        {
            IdCita = 1,
            IdPaciente = 1,
            IdServicio = 1,
            IdProfesional = 1,
            IdEstado = 1,
            Estado = "Programada",
            FechaHora = DateTime.Today.AddDays(3).AddHours(9)
        });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.MisCitas(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
        Assert.Equal(1, Contar((IEnumerable)ok.Value!));
    }

    [Fact]
    public async Task MisCitas_PaginaYLimitaResultados()
    {
        await using var db = CrearContexto();
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = 1,
            IdUsuario = 10,
            Nombres = "Ana",
            Apellidos = "Prueba",
            Estado = "activo"
        });
        for (int i = 1; i <= 25; i++)
        {
            db.Citas.Add(new Cita
            {
                IdCita = i,
                IdPaciente = 1,
                Estado = "Programada",
                FechaHora = ColombiaClock.Today.AddDays(i)
            });
        }
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);
        var result = await controller.MisCitas(2, 10, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var items = Assert.IsAssignableFrom<IEnumerable>(ok.Value);
        Assert.Equal(10, Contar(items));
        Assert.Equal("2", controller.Response.Headers["X-Page"]);
        Assert.Equal("10", controller.Response.Headers["X-Page-Size"]);
        Assert.Equal("25", controller.Response.Headers["X-Total-Count"]);
        Assert.Equal("3", controller.Response.Headers["X-Total-Pages"]);
    }

    [Fact]
    public async Task MisCitas_ExcluyeCitasPasadas()
    {
        await using var db = CrearContexto();
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = 1,
            IdUsuario = 10,
            Nombres = "Ana",
            Apellidos = "Prueba",
            Estado = "activo"
        });
        db.Citas.AddRange(
            new Cita
            {
                IdCita = 1,
                IdPaciente = 1,
                Estado = "Atendida",
                FechaHora = DateTime.Today.AddDays(-5).AddHours(9)
            },
            new Cita
            {
                IdCita = 2,
                IdPaciente = 1,
                Estado = "Programada",
                FechaHora = DateTime.Today.AddDays(2).AddHours(9)
            });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.MisCitas(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, Contar((IEnumerable)ok.Value!));
    }

    [Fact]
    public async Task MisCitas_ConDosPacientes_DevuelveSoloCitasDelUsuarioAutenticado()
    {
        await using var db = CrearContexto();
        db.Pacientes.AddRange(
            new Paciente
            {
                IdPaciente = 1,
                IdUsuario = 10,
                Nombres = "Ana",
                Apellidos = "Prueba",
                Estado = "activo"
            },
            new Paciente
            {
                IdPaciente = 2,
                IdUsuario = 20,
                Nombres = "Luis",
                Apellidos = "Prueba",
                Estado = "activo"
            });
        db.Citas.AddRange(
            new Cita
            {
                IdCita = 31,
                IdPaciente = 1,
                Estado = "Programada",
                FechaHora = DateTime.Today.AddDays(2).AddHours(9)
            },
            new Cita
            {
                IdCita = 32,
                IdPaciente = 2,
                Estado = "Programada",
                FechaHora = DateTime.Today.AddDays(2).AddHours(10)
            });
        await db.SaveChangesAsync();

        var result = await CrearControlador(db, idUsuario: 10)
            .MisCitas(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var cita = Assert.Single(((IEnumerable)ok.Value!).Cast<object>());
        Assert.Equal(31, cita.GetType().GetProperty("id")!.GetValue(cita));
    }
}
