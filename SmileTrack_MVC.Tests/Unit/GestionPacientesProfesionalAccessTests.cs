using System;
using System.IO;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SmileTrack_MVC.Controllers;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Services;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class GestionPacientesProfesionalAccessTests
{
    private static GestionPacientesController CrearControlador(
        AppDbContext db,
        int idUsuario,
        string rol) =>
        new(db, NullLogger<GestionPacientesController>.Instance, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, idUsuario.ToString()),
                        new Claim(ClaimTypes.Role, rol)
                    ], "test"))
                }
            }
        };

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    public async Task DetallePaciente_ProfesionalSoloAccedeAPacientesVinculados(
        bool pacienteAsignado,
        bool citaPropia,
        bool profesionalAsociado)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        const int idProfesional = 7;
        const int idUsuario = 42;
        const int idPaciente = 11;

        if (profesionalAsociado)
        {
            db.Profesionales.Add(new Profesional
            {
                IdProfesional = idProfesional,
                IdUsuario = idUsuario,
                Nombres = "Ana",
                Apellidos = "Profesional",
                RegistroMedico = "RM-PATIENT-ACCESS"
            });
        }
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = idPaciente,
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "DOC-PATIENT-ACCESS",
            FechaNacimiento = new DateTime(1990, 1, 1),
            IdProfesionalAsignado = pacienteAsignado ? idProfesional : null
        });
        if (citaPropia)
        {
            db.Citas.Add(new Cita
            {
                IdCita = 17,
                IdPaciente = idPaciente,
                IdProfesional = idProfesional,
                FechaHora = DateTime.Today,
                Estado = "Atendida"
            });
        }
        await db.SaveChangesAsync();

        var controller = CrearControlador(db, idUsuario, "Profesional");

        var result = await controller.DetallePaciente(idPaciente);

        if (profesionalAsociado && (pacienteAsignado || citaPropia))
            Assert.IsType<ViewResult>(result);
        else
            Assert.IsType<ForbidResult>(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdjuntosPaciente_ProfesionalNoPuedeModificarNiVerPacienteNoAsignado(bool eliminar)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(options);
        const int idProfesional = 7;
        const int idUsuario = 42;
        const int idPaciente = 11;
        var storedPath = eliminar ? $"pacientes/{idPaciente}/anterior.jpg" : null;

        db.Profesionales.Add(new Profesional
        {
            IdProfesional = idProfesional,
            IdUsuario = idUsuario,
            Nombres = "Ana",
            Apellidos = "Profesional",
            RegistroMedico = "RM-PATIENT-ATTACHMENT"
        });
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = idPaciente,
            Nombres = "Paciente",
            Apellidos = "Ajeno",
            FechaNacimiento = new DateTime(1990, 1, 1),
            ArchivoAdjunto = storedPath
        });
        await db.SaveChangesAsync();

        var root = Path.Combine(Path.GetTempPath(), $"smiletrack-patient-attachment-{Guid.NewGuid():N}");
        var environment = new TestWebHostEnvironment(root);
        try
        {
            if (storedPath is not null)
            {
                var existingPath = Path.Combine(root, "App_Data", "private-uploads", storedPath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(existingPath)!);
                await File.WriteAllTextAsync(existingPath, "private");
            }

            var controller = CrearControlador(db, idUsuario, "Profesional");
            Assert.IsType<ForbidResult>(await controller.DescargarArchivoAdjunto(idPaciente, environment));

            IActionResult mutationResult;
            if (eliminar)
            {
                mutationResult = await controller.EliminarArchivoAdjunto(idPaciente, environment);
            }
            else
            {
                using var content = new MemoryStream([1, 2, 3]);
                var file = new FormFile(content, 0, content.Length, "archivo", "foto.jpg")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "image/jpeg"
                };
                mutationResult = await controller.SubirArchivoAdjunto(idPaciente, file, environment);
            }

            Assert.IsType<ForbidResult>(mutationResult);
            Assert.Equal(storedPath, (await db.Pacientes.FindAsync(idPaciente))!.ArchivoAdjunto);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SubirAdjuntoPaciente_GuardaFueraDeWebRootYLoSirveConSesionAutorizada()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(options);
        db.Pacientes.Add(new Paciente
        {
            IdPaciente = 11,
            Nombres = "Paciente",
            Apellidos = "Prueba",
            FechaNacimiento = new DateTime(1990, 1, 1)
        });
        await db.SaveChangesAsync();

        var root = Path.Combine(Path.GetTempPath(), $"smiletrack-patient-private-{Guid.NewGuid():N}");
        var environment = new TestWebHostEnvironment(root);
        try
        {
            var controller = CrearControlador(db, 10, "Administrador");
            using var content = new MemoryStream([1, 2, 3]);
            var file = new FormFile(content, 0, content.Length, "archivo", "foto.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            };

            var upload = Assert.IsType<OkObjectResult>(
                await controller.SubirArchivoAdjunto(11, file, environment));
            Assert.Equal("/gestion-de-pacientes/11/archivo-adjunto",
                upload.Value!.GetType().GetProperty("urlArchivo")!.GetValue(upload.Value));

            var patient = await db.Pacientes.FindAsync(11);
            Assert.StartsWith("pacientes/11/", patient!.ArchivoAdjunto);
            var expectedPath = Path.Combine(root, "App_Data", "private-uploads",
                patient.ArchivoAdjunto!.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(expectedPath));
            Assert.False(expectedPath.StartsWith(environment.WebRootPath, StringComparison.OrdinalIgnoreCase));

            var download = Assert.IsType<PhysicalFileResult>(
                await controller.DescargarArchivoAdjunto(11, environment));
            Assert.Equal(expectedPath, download.FileName);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private sealed class TestWebHostEnvironment(string root) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "SmileTrack.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.Combine(root, "wwwroot");
        public string EnvironmentName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
