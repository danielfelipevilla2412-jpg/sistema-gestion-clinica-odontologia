using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using SmileTrack_MVC.Services;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public class HistoriaClinicaServiceTests
{
    private static HistoriaClinicaService CreateService(AppDbContext db)
    {
        var citaService = new CitaService(db, NullLogger<CitaService>.Instance);
        return new HistoriaClinicaService(
            db,
            NullLogger<HistoriaClinicaService>.Instance,
            citaService);
    }

    [Fact]
    public async Task CrearHistoriaClinicaAsync_ReactivatesAndReusesInactiveHistory()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        var historia = new HistoriaClinica
        {
            IdPaciente = 42,
            FechaApertura = DateTime.UtcNow.AddYears(-1),
            Activa = false
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var service = CreateService(db);

        var result = await service.CrearHistoriaClinicaAsync(historia.IdPaciente);

        Assert.Equal(historia.IdHistoria, result.IdHistoria);
        Assert.True(result.Activa);
        Assert.Equal(1, await db.HistoriasClinicas.CountAsync(h => h.IdPaciente == historia.IdPaciente));
    }

    [Fact]
    public async Task GuardarOdontogramaInternoAsync_PersistsFdiMappingAndClinicalRecord()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        var paciente = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "123456",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        db.Pacientes.Add(paciente);
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var result = await service.GuardarOdontogramaInternoAsync(
            paciente.IdPaciente,
            new OdontogramaGuardarRequest
            {
                PacienteId = paciente.IdPaciente,
                MapeoFDI = new Dictionary<string, string> { ["node-16"] = "16" },
                Registros = new Dictionary<string, OdontogramaRegistroPayload>
                {
                    ["node-16"] = new()
                    {
                        NombrePieza = "Primer molar superior derecho",
                        Tratamientos = [new OdontogramaTratamientoPayload
                        {
                            Key = "caries",
                            Obs = "Lesión oclusal"
                        }]
                    }
                }
            },
            idProfesional: null);

        Assert.True(result.Success);
        var registro = await db.RegistrosOdontograma.SingleAsync();
        Assert.Equal("16", registro.NumeroFdi);
        Assert.Equal("caries", registro.Estado);
        Assert.Equal("Lesión oclusal", registro.Observacion);
        var historia = await db.HistoriasClinicas.SingleAsync();
        using var estado = JsonDocument.Parse(historia.ObservacionesGenerales!);
        Assert.Equal(
            "16",
            estado.RootElement.GetProperty("mapeoFDI").GetProperty("node-16").GetString());
    }

    [Fact]
    public async Task FinalizarConsultaAsync_GuardaNotaYMarcaLaCitaComoAtendida()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        await using var db = new AppDbContext(options);
        var paciente = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "123456",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        var profesional = new Profesional
        {
            IdProfesional = 7,
            Nombres = "Ana",
            Apellidos = "Profesional",
            RegistroMedico = "RM-FINALIZAR-TEST",
            Estado = "activo"
        };
        var enConsulta = new EstadoCita { NombreEstado = "En consulta" };
        var atendida = new EstadoCita { NombreEstado = "Atendida" };
        db.AddRange(paciente, profesional, enConsulta, atendida);
        await db.SaveChangesAsync();

        var cita = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            IdEstado = enConsulta.IdEstado,
            Estado = enConsulta.NombreEstado,
            FechaHora = ColombiaClock.Now.AddMinutes(-15)
        };
        db.Citas.Add(cita);
        await db.SaveChangesAsync();

        var result = await CreateService(db).FinalizarConsultaAsync(
            new FinalizarConsultaRequest
            {
                PacienteId = paciente.IdPaciente,
                CitaId = cita.IdCita,
                Nota = new NotaClinicaGuardarRequest
                {
                    Diagnostico = "Evaluación general",
                    Procedimiento = "Consulta registrada"
                }
            },
            idProfesional: profesional.IdProfesional,
            doctorNombre: "Profesional de prueba");

        Assert.True(result.Success, result.Message);
        Assert.Equal("Atendida", (await db.Citas.FindAsync(cita.IdCita))?.Estado);
        var nota = await db.NotasClinicas.SingleAsync(n => n.IdCita == cita.IdCita);
        Assert.Equal("Evaluación general", nota.Diagnostico);
        Assert.Equal("Consulta registrada", nota.Procedimiento);
        Assert.Single(await db.HistoriasClinicas.Where(h => h.IdPaciente == paciente.IdPaciente).ToListAsync());
    }

    [Fact]
    public async Task FinalizarConsultaAsync_CorrigeInasistenciaSoloAlProfesionalAsignado()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        await using var db = new AppDbContext(options);
        var paciente = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "654321",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        var profesionalAsignado = new Profesional
        {
            IdProfesional = 7,
            Nombres = "Ana",
            Apellidos = "Profesional",
            RegistroMedico = "RM-INASISTENCIA-TEST",
            Estado = "activo"
        };
        var otroProfesional = new Profesional
        {
            IdProfesional = 8,
            Nombres = "Luis",
            Apellidos = "Profesional",
            RegistroMedico = "RM-OTRO-TEST",
            Estado = "activo"
        };
        var noAsistio = new EstadoCita { NombreEstado = "No asistió" };
        var atendida = new EstadoCita { NombreEstado = "Atendida" };
        db.AddRange(paciente, profesionalAsignado, otroProfesional, noAsistio, atendida);
        await db.SaveChangesAsync();

        var cita = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesionalAsignado.IdProfesional,
            IdEstado = noAsistio.IdEstado,
            Estado = noAsistio.NombreEstado,
            FechaHora = ColombiaClock.Now.AddDays(-1)
        };
        db.Citas.Add(cita);
        await db.SaveChangesAsync();

        var request = new FinalizarConsultaRequest
        {
            PacienteId = paciente.IdPaciente,
            CitaId = cita.IdCita,
            Nota = new NotaClinicaGuardarRequest
            {
                Diagnostico = "Caries dental",
                Procedimiento = "Restauración"
            }
        };
        var service = CreateService(db);

        var denied = await service.FinalizarConsultaAsync(
            request,
            otroProfesional.IdProfesional,
            "Profesional no asignado");

        Assert.False(denied.Success);
        Assert.Equal("No asistió", (await db.Citas.FindAsync(cita.IdCita))?.Estado);
        Assert.Empty(await db.NotasClinicas.Where(n => n.IdCita == cita.IdCita).ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CitaService(db, NullLogger<CitaService>.Instance).CambiarEstadoAsync(
                cita.IdCita,
                "Atendida",
                ct: default,
                permitirCorreccionInasistencia: true,
                idProfesionalActor: otroProfesional.IdProfesional));

        var result = await service.FinalizarConsultaAsync(
            request,
            profesionalAsignado.IdProfesional,
            "Profesional asignado");

        Assert.True(result.Success, result.Message);
        Assert.Equal("Atendida", (await db.Citas.FindAsync(cita.IdCita))?.Estado);
        Assert.Contains(
            "Inasistencia corregida",
            (await db.CitasHistorialEstado.SingleAsync(h => h.IdCita == cita.IdCita)).Motivo);
    }

    [Fact]
    public async Task GuardarOdontogramaApiAsync_InactiveHistoryReturnsConflictWithoutReactivation()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        var paciente = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "654321",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        db.Pacientes.Add(paciente);
        await db.SaveChangesAsync();
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow.AddYears(-1),
            Activa = false
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var result = await CreateService(db).GuardarOdontogramaApiAsync(
            paciente.IdPaciente,
            new OdontogramaGuardarRequest
            {
                PacienteId = paciente.IdPaciente,
                MapeoFDI = new Dictionary<string, string>(),
                Registros = new Dictionary<string, OdontogramaRegistroPayload>()
            },
            idProfesional: null);

        Assert.False(result.Success);
        Assert.Equal(409, result.ErrorStatusCode);
        Assert.False(historia.Activa);
    }

    [Fact]
    public async Task GuardarOdontogramaInternoAsync_RemappingMovesCurrentStateAndRetainsOldHistory()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        var paciente = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Prueba",
            Documento = "654321",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        db.Pacientes.Add(paciente);
        await db.SaveChangesAsync();

        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow.AddYears(-1),
            Activa = true,
            ObservacionesGenerales = JsonSerializer.Serialize(new
            {
                mapeoFDI = new Dictionary<string, string> { ["node-a"] = "11" }
            })
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var fechaAnterior = DateTime.UtcNow.AddDays(-1);
        db.RegistrosOdontograma.Add(new RegistroOdontograma
        {
            IdHistoria = historia.IdHistoria,
            NumeroFdi = "11",
            Estado = "caries",
            Observacion = "Lesión",
            FechaRegistro = fechaAnterior
        });
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var result = await service.GuardarOdontogramaInternoAsync(
            paciente.IdPaciente,
            new OdontogramaGuardarRequest
            {
                PacienteId = paciente.IdPaciente,
                MapeoFDI = new Dictionary<string, string> { ["node-a"] = "12" },
                Registros = new Dictionary<string, OdontogramaRegistroPayload>
                {
                    ["node-a"] = new()
                    {
                        NombrePieza = "Incisivo lateral",
                        Tratamientos = [new OdontogramaTratamientoPayload
                        {
                            Key = "caries",
                            Obs = "Lesión"
                        }]
                    }
                }
            },
            idProfesional: null);

        Assert.True(result.Success);
        var registros = await db.RegistrosOdontograma
            .OrderBy(registro => registro.FechaRegistro)
            .ToListAsync();
        Assert.Collection(registros,
            registro =>
            {
                Assert.Equal("11", registro.NumeroFdi);
                Assert.Equal("caries", registro.Estado);
            },
            registro =>
            {
                Assert.Equal("12", registro.NumeroFdi);
                Assert.Equal("caries", registro.Estado);
            },
            registro =>
            {
                Assert.Equal("11", registro.NumeroFdi);
                Assert.Equal("sin_registro", registro.Estado);
            });

        using var estado = JsonDocument.Parse((await db.HistoriasClinicas.SingleAsync()).ObservacionesGenerales!);
        Assert.Equal("12", estado.RootElement.GetProperty("mapeoFDI").GetProperty("node-a").GetString());
        var historialMapeos = estado.RootElement.GetProperty("mapeoFDIHistorial");
        Assert.Equal(2, historialMapeos.GetArrayLength());
        Assert.Equal("11", historialMapeos[0].GetProperty("mapeoFDI").GetProperty("node-a").GetString());
        Assert.Equal("12", historialMapeos[1].GetProperty("mapeoFDI").GetProperty("node-a").GetString());

        var remapeoPosterior = await service.GuardarOdontogramaInternoAsync(
            paciente.IdPaciente,
            new OdontogramaGuardarRequest
            {
                PacienteId = paciente.IdPaciente,
                MapeoFDI = new Dictionary<string, string> { ["node-a"] = "13" },
                Registros = new Dictionary<string, OdontogramaRegistroPayload>
                {
                    ["node-a"] = new()
                    {
                        NombrePieza = "Canino",
                        Tratamientos = [new OdontogramaTratamientoPayload { Key = "caries" }]
                    }
                }
            },
            idProfesional: null);

        Assert.True(remapeoPosterior.Success);
        using var estadoPosterior = JsonDocument.Parse((await db.HistoriasClinicas.SingleAsync()).ObservacionesGenerales!);
        var historialPosterior = estadoPosterior.RootElement.GetProperty("mapeoFDIHistorial");
        Assert.Equal(3, historialPosterior.GetArrayLength());
        Assert.Equal("13", historialPosterior[2].GetProperty("mapeoFDI").GetProperty("node-a").GetString());
    }

    [Fact]
    public async Task ProfesionalPuedeAccederPacienteAsync_AllowsAssignedPatientAndPatientWithAppointment()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new AppDbContext(options);
        var profesional = new Profesional { IdUsuario = 7, Nombres = "Ana", Apellidos = "Odontóloga" };
        var pacienteAsignado = new Paciente { Nombres = "Luis", Apellidos = "Asignado", IdProfesionalAsignado = 1 };
        var pacienteConCita = new Paciente { Nombres = "Sara", Apellidos = "Cita" };
        var pacienteSinRelacion = new Paciente { Nombres = "No", Apellidos = "Asignado" };

        db.Profesionales.Add(profesional);
        db.Pacientes.AddRange(pacienteAsignado, pacienteConCita, pacienteSinRelacion);
        await db.SaveChangesAsync();
        db.Citas.Add(new Cita
        {
            IdPaciente = pacienteConCita.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.UtcNow.AddDays(10),
            Estado = "Programada"
        });
        await db.SaveChangesAsync();

        var service = CreateService(db);

        Assert.True(await service.ProfesionalPuedeAccederPacienteAsync(pacienteAsignado.IdPaciente, 7));
        Assert.True(await service.ProfesionalPuedeAccederPacienteAsync(pacienteConCita.IdPaciente, 7));
        Assert.False(await service.ProfesionalPuedeAccederPacienteAsync(pacienteSinRelacion.IdPaciente, 7));
    }
}
