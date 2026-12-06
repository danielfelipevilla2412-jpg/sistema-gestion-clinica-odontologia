using System;
using System.Collections;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmileTrack_MVC.Controllers;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class ServiciosRecursosControllerTests
{
    private static AppDbContext CrearContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static ServiciosRecursosController CrearControlador(AppDbContext db)
    {
        var controller = new ServiciosRecursosController(db, NullLogger<ServiciosRecursosController>.Instance);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "1"),
                    new Claim(ClaimTypes.Role, "Administrador")
                ], "TestAuth"))
            }
        };

        controller.ProblemDetailsFactory = new DefaultProblemDetailsFactory(
            Options.Create(new ApiBehaviorOptions()),
            Options.Create(new ProblemDetailsOptions()));

        return controller;
    }

    [Fact]
    public async Task ApiImpactoDesactivacionServicio_CuentaAsignacionesActivasYCitasFuturasPendientes()
    {
        await using var db = CrearContext();
        var hoy = SmileTrack_MVC.Helpers.ColombiaClock.Now;
        db.Servicios.Add(new Servicio { IdServicio = 1, Nombre = "Consulta", Precio = 50000m, Categoria = "general" });
        db.ProfesionalServicios.AddRange(
            new() { IdServicio = 1, IdProfesional = 1, Activo = true },
            new() { IdServicio = 1, IdProfesional = 2, Activo = false });
        db.Citas.AddRange(
            new() { IdServicio = 1, FechaHora = hoy.AddDays(1), Estado = "Confirmada" },
            new() { IdServicio = 1, FechaHora = hoy.AddDays(1), Estado = "Cancelada" },
            new() { IdServicio = 1, FechaHora = hoy.AddDays(-1), Estado = "Confirmada" },
            new() { IdServicio = 2, FechaHora = hoy.AddDays(1), Estado = "Confirmada" });
        await db.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await CrearControlador(db).ApiImpactoDesactivacionServicio(1));
        var datos = System.Text.Json.JsonSerializer.SerializeToElement(result.Value).GetProperty("data");

        Assert.Equal(1, datos.GetProperty("asignacionesActivas").GetInt32());
        Assert.Equal(1, datos.GetProperty("citasFuturas").GetInt32());
    }

    private static int Contar(IEnumerable datos)
    {
        int total = 0;
        foreach (var _ in datos) total++;
        return total;
    }

    [Fact]
    public async Task Stadm10Servicios_RetornaViewConServiciosYEspecialidades()
    {
        await using var db = CrearContext();
        db.Especialidades.Add(new Especialidad { IdEspecialidad = 1, Nombre = "Odontología General" });
        db.Servicios.Add(new Servicio { IdServicio = 1, Nombre = "Consulta", Precio = 50000m, Estado = "activo", Categoria = "general", IdEspecialidad = 1 });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.Stadm10Servicios(CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        var serviciosJson = Assert.IsType<string>(view.ViewData["ServiciosJson"]);
        Assert.Contains("Consulta", serviciosJson);
        var especialidadesJson = Assert.IsType<string>(view.ViewData["EspecialidadesJson"]);
        Assert.Contains("Odontolog", especialidadesJson);
        Assert.Equal(1, Contar(Assert.IsAssignableFrom<IEnumerable>(view.Model)));
    }

    [Fact]
    public async Task Stadm16ConfiguracionGeneral_RetornaViewConConfiguraciones()
    {
        await using var db = CrearContext();
        db.ConfiguracionesGenerales.AddRange(
            new ConfiguracionGeneral { IdConfiguracion = 1, Clave = "cita_duracion_minutos", Valor = "45", Modulo = "general" },
            new ConfiguracionGeneral { IdConfiguracion = 2, Clave = "nombre_clinica", Valor = "Clinica Test", Modulo = "general" });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.Stadm16ConfiguracionGeneral(CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        var json = Assert.IsType<string>(view.ViewData["ConfigsJson"]);
        Assert.Contains("\"duration\":45", json);
        Assert.Contains("Clinica Test", json);
    }

    [Fact]
    public async Task ApiActualizarConfiguracionGeneral_ActualizaYOInsertaValoresConfigurados()
    {
        await using var db = CrearContext();
        db.ConfiguracionesGenerales.Add(new ConfiguracionGeneral
        {
            IdConfiguracion = 1,
            Clave = "cita_duracion_minutos",
            Valor = "30",
            Modulo = "citas"
        });
        await db.SaveChangesAsync();
        var controller = CrearControlador(db);
        var request = new ConfiguracionGeneralRequest
        {
            Appointment = new ConfiguracionCitasRequest { Duration = 45, Open = "08:00", Close = "17:00" },
            Center = new ConfiguracionCentroRequest { Name = "Clínica de prueba", Nit = "901.482.350-4", Address = "Calle de prueba 123" },
            Notifications = new ConfiguracionNotificacionesRequest { Email = false, Sms = true, System = true }
        };

        var result = await controller.ApiActualizarConfiguracionGeneral(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(45, int.Parse((await db.ConfiguracionesGenerales.SingleAsync(c => c.Clave == "cita_duracion_minutos")).Valor));
        Assert.Equal("Clínica de prueba", (await db.ConfiguracionesGenerales.SingleAsync(c => c.Clave == "nombre_clinica")).Valor);
        Assert.Equal("false", (await db.ConfiguracionesGenerales.SingleAsync(c => c.Clave == "notif_email")).Valor);
        Assert.Equal(9, await db.ConfiguracionesGenerales.CountAsync());
    }

    [Fact]
    public async Task ApiActualizarConfiguracionGeneral_HorarioInvertido_RechazaSinPersistir()
    {
        await using var db = CrearContext();
        var controller = CrearControlador(db);
        var request = new ConfiguracionGeneralRequest
        {
            Appointment = new ConfiguracionCitasRequest { Duration = 30, Open = "18:00", Close = "08:00" },
            Center = new ConfiguracionCentroRequest { Name = "Clínica de prueba", Nit = "901.482.350-4", Address = "Calle de prueba 123" },
            Notifications = new ConfiguracionNotificacionesRequest()
        };

        var result = await controller.ApiActualizarConfiguracionGeneral(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await db.ConfiguracionesGenerales.ToListAsync());
    }

    [Fact]
    public async Task Stodo05Servicios_SinProfesionalAsociado_RetornaListaVacia()
    {
        await using var db = CrearContext();
        db.Servicios.AddRange(
            new Servicio { IdServicio = 1, Nombre = "Activo", Precio = 1000m, Estado = "activo" },
            new Servicio { IdServicio = 2, Nombre = "Inactivo", Precio = 1000m, Estado = "inactivo" });
        await db.SaveChangesAsync();

        // El usuario autenticado tiene Id=1, pero no existe un profesional
        // asociado a ese usuario. Los servicios globales no deben mostrarse.
        var controller = CrearControlador(db);

        var result = await controller.Stodo05Servicios(CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("~/Views/Servicios_Y_Recursos/st-odo-05-servicios/index.cshtml", view.ViewName);
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable>(view.Model));
    }

    [Fact]
    public async Task ApiEquipos_RetornaJsonConEquipos()
    {
        await using var db = CrearContext();
        db.Equipos.Add(new Equipo { IdEquipo = 1, Nombre = "Lámpara dental", Status = "operativo" });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.ApiEquipos(CancellationToken.None);

        var json = Assert.IsType<JsonResult>(result);
        Assert.Equal(1, Contar(Assert.IsAssignableFrom<IEnumerable>(json.Value)));
    }

    [Fact]
    public async Task ApiInventario_RetornaJsonConInventario()
    {
        await using var db = CrearContext();
        db.Inventarios.Add(new Inventario { IdItem = 1, Codigo = "INS-01", Nombre = "Guantes", StockActual = 10, StockMinimo = 2, Estado = "disponible" });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var result = await controller.ApiInventario(CancellationToken.None);

        var json = Assert.IsType<JsonResult>(result);
        Assert.Equal(1, Contar(Assert.IsAssignableFrom<IEnumerable>(json.Value)));
    }

    [Fact]
    public async Task ApiCrearServicio_PrecioInvalido_RetornaBadRequest()
    {
        await using var db = CrearContext();
        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta", Precio = 0m, Category = "general", IdEspecialidad = 1, Duration = 30 };

        var result = await controller.ApiCrearServicio(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(0, await db.Servicios.CountAsync());
    }

    [Fact]
    public async Task ApiCrearServicio_EspecialidadInexistente_RetornaBadRequest()
    {
        await using var db = CrearContext();
        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta", Precio = 80000m, Category = "general", IdEspecialidad = 99, Duration = 30 };

        var result = await controller.ApiCrearServicio(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(0, await db.Servicios.CountAsync());
    }

    [Fact]
    public async Task ApiCrearServicio_NombreDuplicado_RetornaConflict()
    {
        await using var db = CrearContext();
        db.Especialidades.Add(new Especialidad { IdEspecialidad = 1, Nombre = "Odontología General" });
        db.Servicios.Add(new Servicio { IdServicio = 1, Nombre = "Consulta", Precio = 50000m, Estado = "activo", Categoria = "general", IdEspecialidad = 1 });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta", Precio = 80000m, Category = "general", IdEspecialidad = 1, Duration = 30 };

        var result = await controller.ApiCrearServicio(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(1, await db.Servicios.CountAsync());
    }

    [Fact]
    public async Task ApiCrearServicio_DatosValidos_RetornaOkYPersiste()
    {
        await using var db = CrearContext();
        db.Especialidades.Add(new Especialidad { IdEspecialidad = 1, Nombre = "Odontología General" });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta general", Descripcion = "Control", Precio = 80000m, Category = "general", IdEspecialidad = 1, Duration = 30 };

        var result = await controller.ApiCrearServicio(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.True((bool)ok.Value!.GetType().GetProperty("success")!.GetValue(ok.Value)!);
        var servicio = await db.Servicios.SingleAsync();
        Assert.Equal("Consulta general", servicio.Nombre);
        Assert.Equal("activo", servicio.Estado);
        Assert.Equal(80000m, servicio.Precio);
    }

    [Fact]
    public async Task ApiActualizarServicio_ServicioInexistente_RetornaNotFound()
    {
        await using var db = CrearContext();
        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta", Precio = 80000m, Category = "general", IdEspecialidad = 1, Duration = 30 };

        var result = await controller.ApiActualizarServicio(999, request, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ApiActualizarServicio_NombreDuplicado_RetornaConflict()
    {
        await using var db = CrearContext();
        db.Especialidades.Add(new Especialidad { IdEspecialidad = 1, Nombre = "Odontología General" });
        db.Servicios.AddRange(
            new Servicio { IdServicio = 1, Nombre = "Consulta", Precio = 50000m, Estado = "activo", Categoria = "general", IdEspecialidad = 1 },
            new Servicio { IdServicio = 2, Nombre = "Blanqueamiento", Precio = 90000m, Estado = "activo", Categoria = "estetica", IdEspecialidad = 1 });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta", Precio = 70000m, Category = "estetica", IdEspecialidad = 1, Duration = 30 };

        var result = await controller.ApiActualizarServicio(2, request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task ApiActualizarServicio_DatosValidos_RetornaOkYPersiste()
    {
        await using var db = CrearContext();
        db.Especialidades.Add(new Especialidad { IdEspecialidad = 1, Nombre = "Odontología General" });
        db.Servicios.Add(new Servicio { IdServicio = 1, Nombre = "Consulta", Precio = 50000m, Estado = "activo", Categoria = "general", IdEspecialidad = 1 });
        await db.SaveChangesAsync();

        var controller = CrearControlador(db);

        var request = new ServicioRequest { Nombre = "Consulta actualizada", Precio = 70000m, Category = "general", IdEspecialidad = 1, Duration = 45 };

        var result = await controller.ApiActualizarServicio(1, request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        var servicio = await db.Servicios.FindAsync(1);
        Assert.Equal("Consulta actualizada", servicio!.Nombre);
        Assert.Equal(70000m, servicio.Precio);
        Assert.Equal(45, servicio.DuracionMinutos);
    }

    [Fact]
    public async Task ApiActualizarServicio_SinEspecialidadAnterior_PermiteActualizarPrecio()
    {
        await using var db = CrearContext();
        var servicio = new Servicio
        {
            IdServicio = 1, Nombre = "Implante dental", Categoria = "general",
            Estado = "inactivo", Precio = 80000m, DuracionMinutos = 30
        };
        db.Servicios.Add(servicio);
        await db.SaveChangesAsync();

        var request = new ServicioRequest
        {
            Nombre = servicio.Nombre, Category = servicio.Categoria,
            Precio = 90000m, Duration = servicio.DuracionMinutos
        };

        Assert.IsType<OkObjectResult>(await CrearControlador(db).ApiActualizarServicio(1, request));
        var actualizado = await db.Servicios.AsNoTracking().SingleAsync();
        Assert.Equal(90000m, actualizado.Precio);
        Assert.Null(actualizado.IdEspecialidad);
    }

    [Fact]
    public async Task ApiCrearServicio_SinEspecialidad_RechazaSinPersistir()
    {
        await using var db = CrearContext();
        var request = new ServicioRequest { Nombre = "Implante dental", Precio = 90000m };

        var result = await CrearControlador(db).ApiCrearServicio(request);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.False(await db.Servicios.AnyAsync());
    }
}
