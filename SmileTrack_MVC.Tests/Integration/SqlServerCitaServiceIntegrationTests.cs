using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using SmileTrack_MVC.Services.GestionDeProfesionales;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Exceptions;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.DTOs;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Services;
using SmileTrack_MVC.Services.GestionDeCitas;
using Xunit;

namespace SmileTrack_MVC.Tests.Integration;

[AttributeUsage(AttributeTargets.Method)]
public sealed class SqlServerIntegrationFactAttribute : FactAttribute
{
    public SqlServerIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("SMILETRACK_TEST_SQLSERVER_CONNECTION")) ||
            Environment.GetEnvironmentVariable("SMILETRACK_ALLOW_SQLSERVER_INTEGRATION_TESTS") != "1")
        {
            Skip = "Requires explicit opt-in and a disposable local SQL Server database.";
        }
    }
}

[Collection("SmileTrack SQL Server")]
public sealed class SqlServerCitaServiceIntegrationTests
{
    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task ConfirmarYAsignarCitaAsync_NoConfirmaDosCitasSimultaneasConElMismoProfesional()
        => ProbarAgendaSqlAsync(FlujoAgenda.ConfirmacionConcurrente);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task CrearAsync_RevierteCitaAvisoYRecordatorio_AnteFalloDespuesDeGuardar()
        => ProbarAgendaSqlAsync(FlujoAgenda.Crear);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task ActualizarAsync_RevierteFranjaYProgramacion_AnteFalloDespuesDeGuardar()
        => ProbarAgendaSqlAsync(FlujoAgenda.Reagendar);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task AgendarCitaPacienteAsync_ConfirmaSoloUnaCitaParaLaMismaFranja()
        => ProbarAgendaSqlAsync(FlujoAgenda.AgendamientoDirecto);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task CancelarAsync_AsignaFranjaAlPrimerCandidatoCompatibleYNotifica()
        => ProbarAgendaSqlAsync(FlujoAgenda.ListaEspera);

    [SqlServerIntegrationFact]
    public Task Ausencia_RevierteUnFalloSql_YReasignaAlReintentar()
        => ProbarAgendaSqlAsync(FlujoAgenda.Ausencia);

    [SqlServerIntegrationFact]
    public Task CierreAutomatico_RegistraInasistenciaHistorialYAuditoriaUnaVez()
        => ProbarAgendaSqlAsync(FlujoAgenda.Cierre);

    private enum FlujoAgenda
    {
        ConfirmacionConcurrente, Crear, Reagendar, AgendamientoDirecto, ListaEspera, Ausencia, Cierre
    }

    private static async Task ProbarAgendaSqlAsync(FlujoAgenda flujo)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("SMILETRACK_TEST_SQLSERVER_CONNECTION")
            ?? throw new InvalidOperationException("The SQL Server integration connection is missing.");
        EnsureLocalConnection(connectionString);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(3),
                errorNumbersToAdd: null))
            .Options;
        string suffix = Guid.NewGuid().ToString("N");
        var pacientes = new[]
        {
            new Paciente
            {
                TipoDocumento = "CC",
                Documento = $"A{suffix[..19]}",
                Nombres = $"SQLIT-A-{suffix[..8]}",
                Apellidos = "Concurrency",
                FechaNacimiento = new DateTime(1990, 1, 1),
                FechaRegistro = ColombiaClock.Today,
                Estado = "activo"
            },
            new Paciente
            {
                TipoDocumento = "CC",
                Documento = $"B{suffix[..19]}",
                Nombres = $"SQLIT-B-{suffix[..8]}",
                Apellidos = "Concurrency",
                FechaNacimiento = new DateTime(1990, 1, 1),
                FechaRegistro = ColombiaClock.Today,
                Estado = "activo"
            }
        };
        var profesional = new Profesional
        {
            Nombres = $"SQLIT-{suffix[..8]}",
            Apellidos = "Concurrency",
            RegistroMedico = $"SQLIT-{suffix}",
            Estado = "activo"
        };
        var especialidad = new Especialidad { Nombre = $"Odontología General {suffix[..8]}" };
        var servicio = new Servicio
        {
            Nombre = $"SQLIT-{suffix[..8]}",
            Precio = 1m,
            Estado = "activo",
            Categoria = "general",
            DuracionMinutos = 30
        };
        var consultorio = new Consultorio
        {
            Nombre = $"SQLIT-{suffix[..8]}",
            Estado = "disponible"
        };
        var sustituto = new Profesional
        {
            Nombres = $"SQLIT-S-{suffix[..8]}",
            Apellidos = "Pruebas",
            RegistroMedico = $"SQLITS-{suffix}",
            Estado = "activo"
        };
        Cita[] citas = [];

        try
        {
            DateTime fechaHora = ProximoLunes().AddDays(7).AddHours(9);
            string diaSemana = fechaHora.DayOfWeek switch
            {
                DayOfWeek.Monday => "Lunes",
                DayOfWeek.Tuesday => "Martes",
                DayOfWeek.Wednesday => "Miercoles",
                DayOfWeek.Thursday => "Jueves",
                DayOfWeek.Friday => "Viernes",
                DayOfWeek.Saturday => "Sabado",
                _ => "Domingo"
            };

            await using (var db = new AppDbContext(options))
            {
                var estadoSolicitada = await db.EstadosCita
                    .AsNoTracking()
                    .SingleAsync(e => e.NombreEstado == "Solicitada");
                db.AddRange(pacientes);
                db.AddRange(profesional, especialidad);
                await db.SaveChangesAsync();

                servicio.IdEspecialidad = especialidad.IdEspecialidad;
                db.AddRange(servicio, consultorio);
                await db.SaveChangesAsync();

                db.ProfesionalServicios.Add(new ProfesionalServicio
                {
                    IdProfesional = profesional.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    Activo = true
                });
                db.HorariosProfesional.Add(new HorarioProfesional
                {
                    IdProfesional = profesional.IdProfesional,
                    DiaSemana = diaSemana,
                    HoraInicio = new TimeOnly(8, 0),
                    HoraFin = new TimeOnly(18, 0),
                    Activo = true
                });
                if (flujo == FlujoAgenda.ConfirmacionConcurrente)
                {
                    citas = pacientes.Select(p => new Cita
                    {
                        IdPaciente = p.IdPaciente,
                        IdServicio = servicio.IdServicio,
                        IdEstado = estadoSolicitada.IdEstado,
                        Estado = estadoSolicitada.NombreEstado,
                        FechaHora = fechaHora.AddDays(1),
                        FechaCreacion = ColombiaClock.Now
                    }).ToArray();
                    db.Citas.AddRange(citas);
                }
                await db.SaveChangesAsync();
            }

            if (flujo == FlujoAgenda.Ausencia)
            {
                await using var db = new AppDbContext(options);
                db.Profesionales.Add(sustituto);
                await db.SaveChangesAsync();
                db.ProfesionalEspecialidades.Add(new Profesional_Especialidad
                {
                    IdProfesional = sustituto.IdProfesional,
                    IdEspecialidad = especialidad.IdEspecialidad
                });
                db.ProfesionalServicios.Add(new ProfesionalServicio
                {
                    IdProfesional = sustituto.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    Activo = true
                });
                db.HorariosProfesional.Add(new HorarioProfesional
                {
                    IdProfesional = sustituto.IdProfesional,
                    DiaSemana = diaSemana,
                    HoraInicio = new TimeOnly(8, 0),
                    HoraFin = new TimeOnly(18, 0),
                    Activo = true
                });
                var cita = new Cita
                {
                    IdPaciente = pacientes[0].IdPaciente,
                    IdProfesional = profesional.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    IdConsultorio = consultorio.IdConsultorio,
                    FechaHora = fechaHora,
                    Estado = "Confirmada",
                    DuracionMinutos = 30
                };
                db.Citas.Add(cita);
                await db.SaveChangesAsync();

                var opcionesFallo = new DbContextOptionsBuilder<AppDbContext>(options)
                    .AddInterceptors(new ForzarFalloDeNotificacion()).Options;
                await using (var fallo = new AppDbContext(opcionesFallo))
                {
                    var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
                        new ProfesionalAusenciaService(fallo).RegistrarAusenciaConReasignacionAsync(
                            profesional.IdProfesional, fechaHora, fechaHora, "incapacidad"));
                    Assert.Equal(547, Assert.IsType<SqlException>(error.InnerException).Number);
                }

                await using (var lectura = new AppDbContext(options))
                {
                    Assert.False(await lectura.AusenciasProfesional.AnyAsync(a => a.IdProfesional == profesional.IdProfesional));
                    var intacta = await lectura.Citas.SingleAsync(c => c.IdCita == cita.IdCita);
                    Assert.Equal(profesional.IdProfesional, intacta.IdProfesional);
                    Assert.False(await lectura.Notificaciones.AnyAsync(n => n.IdCita == cita.IdCita));
                    Assert.False(await lectura.CitasHistorialEstado.AnyAsync(h =>
                        h.IdCita == cita.IdCita && h.Motivo!.StartsWith("Reasignada")));
                }

                var resultado = await new ProfesionalAusenciaService(db).RegistrarAusenciaConReasignacionAsync(
                    profesional.IdProfesional, fechaHora, fechaHora, "incapacidad");
                Assert.Equal(1, resultado.TotalReasignadas);
                Assert.Equal(0, resultado.TotalCanceladas);
                await using var verificacion = new AppDbContext(options);
                var asignada = await verificacion.Citas.SingleAsync(c => c.IdCita == cita.IdCita);
                Assert.Equal(sustituto.IdProfesional, asignada.IdProfesional);
                Assert.Equal(fechaHora, asignada.FechaHora);
                Assert.Equal(1, await verificacion.AusenciasProfesional.CountAsync(a => a.IdProfesional == profesional.IdProfesional));
                Assert.Equal(1, await verificacion.Notificaciones.CountAsync(n => n.IdCita == cita.IdCita && n.Tipo == "cambio_profesional"));
                Assert.Equal(1, await verificacion.CitasHistorialEstado.CountAsync(h =>
                    h.IdCita == cita.IdCita && h.Motivo!.StartsWith("Reasignada")));
                return;
            }

            if (flujo == FlujoAgenda.Cierre)
            {
                await using var db = new AppDbContext(options);
                var corte = ColombiaClock.Today;
                Assert.False(await db.Citas.AnyAsync(c => c.FechaHora < corte),
                    "Usa una base de pruebas sin citas anteriores al corte. El proceso opera sobre todas ellas.");
                var cita = new Cita
                {
                    IdPaciente = pacientes[0].IdPaciente,
                    IdProfesional = profesional.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    IdConsultorio = consultorio.IdConsultorio,
                    FechaHora = corte.AddDays(-1).AddHours(10),
                    Estado = "Confirmada",
                    DuracionMinutos = 30
                };
                db.Citas.Add(cita);
                await db.SaveChangesAsync();
                var servicios = new ServiceCollection();
                servicios.AddScoped(_ => new AppDbContext(options));
                servicios.AddScoped<ICitaService>(sp => new CitaService(
                    sp.GetRequiredService<AppDbContext>(), NullLogger<CitaService>.Instance));
                using var provider = servicios.BuildServiceProvider();
                var worker = new CitasVencidasBackgroundService(
                    provider.GetRequiredService<IServiceScopeFactory>(),
                    NullLogger<CitasVencidasBackgroundService>.Instance);
                var cerrar = typeof(CitasVencidasBackgroundService).GetMethod("CerrarCitasVencidasAsync",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(cerrar);
                await (Task)cerrar.Invoke(worker, new object[] { corte, CancellationToken.None })!;
                await (Task)cerrar.Invoke(worker, new object[] { corte, CancellationToken.None })!;

                await using var verificacion = new AppDbContext(options);
                var cerrada = await verificacion.Citas.SingleAsync(c => c.IdCita == cita.IdCita);
                Assert.Equal("no_asistida", EstadoCitaHelper.Normalize(cerrada.Estado));
                Assert.Contains(await verificacion.CitasHistorialEstado.Where(h => h.IdCita == cita.IdCita).ToListAsync(),
                    h => EstadoCitaHelper.Normalize(h.EstadoTexto) == "no_asistida");
                Assert.Equal(1, await verificacion.Auditorias.CountAsync(a => a.TablaAfectada == "Cita"
                    && a.IdRegistro == cita.IdCita && a.IpOrigen == nameof(CitasVencidasBackgroundService)));
                return;
            }

            if (flujo == FlujoAgenda.AgendamientoDirecto)
            {
                async Task<Cita?> IntentarAgendarAsync(Paciente paciente)
                {
                    await using var db = new AppDbContext(options);
                    var service = new CitaService(db, NullLogger<CitaService>.Instance);
                    try
                    {
                        return await service.AgendarCitaPacienteAsync(paciente.IdPaciente,
                            new CitaSolicitudPacienteDto
                            {
                                IdServicio = servicio.IdServicio,
                                IdProfesional = profesional.IdProfesional,
                                Fecha = fechaHora.Date,
                                HoraInicio = fechaHora.TimeOfDay
                            });
                    }
                    catch (CitaConflictException)
                    {
                        return null;
                    }
                }

                var resultados = await Task.WhenAll(pacientes.Select(IntentarAgendarAsync));
                var confirmada = Assert.Single(resultados.OfType<Cita>());
                await using var db = new AppDbContext(options);
                var ids = pacientes.Select(p => p.IdPaciente).ToArray();
                var guardada = await db.Citas.SingleAsync(c => ids.Contains(c.IdPaciente));
                Assert.Equal(confirmada.IdCita, guardada.IdCita);
                Assert.Equal("Confirmada", guardada.Estado);
                Assert.Equal(profesional.IdProfesional, guardada.IdProfesional);
                Assert.True(guardada.IdConsultorio is > 0);
                Assert.Equal(fechaHora, guardada.FechaHora);
                return;
            }

            if (flujo == FlujoAgenda.ListaEspera)
            {
                await using var db = new AppDbContext(options);
                var service = new CitaService(db, NullLogger<CitaService>.Instance);
                var cita = await service.CrearAsync(new CitaApiRequest
                {
                    IdPaciente = pacientes[0].IdPaciente,
                    IdProfesional = profesional.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    IdConsultorio = consultorio.IdConsultorio,
                    FechaHora = fechaHora,
                    Estado = "Confirmada"
                });
                ListaEsperaCita Entrada(int pacienteId, DateTime inicio, DateTime registro) => new()
                {
                    IdPaciente = pacienteId,
                    IdServicio = servicio.IdServicio,
                    IdProfesionalPreferido = profesional.IdProfesional,
                    FechaDeseadaInicio = inicio,
                    FechaDeseadaFin = inicio.AddHours(2),
                    FechaRegistro = registro
                };

                var fueraDeRango = Entrada(pacientes[1].IdPaciente, fechaHora.AddDays(1), fechaHora.AddDays(-3));
                var primera = Entrada(pacientes[1].IdPaciente, fechaHora, fechaHora.AddDays(-2));
                var segunda = Entrada(pacientes[0].IdPaciente, fechaHora, fechaHora.AddDays(-1));
                db.ListaEsperaCitas.AddRange(fueraDeRango, primera, segunda);
                await db.SaveChangesAsync();

                Assert.True(await service.CancelarAsync(cita.IdCita, "Motivo de prueba"));
                await using var verificacion = new AppDbContext(options);
                var ids = new[] { fueraDeRango.IdListaEspera, primera.IdListaEspera, segunda.IdListaEspera };
                var entradas = await verificacion.ListaEsperaCitas.Where(e => ids.Contains(e.IdListaEspera)).ToListAsync();
                var asignada = Assert.Single(entradas, e => e.IdCitaAsignada.HasValue);
                Assert.Equal("asignada", asignada.Estado);
                Assert.Equal(primera.IdListaEspera, asignada.IdListaEspera);
                Assert.All(entradas.Where(e => e.IdListaEspera != primera.IdListaEspera),
                    e => Assert.Equal("pendiente", e.Estado));
                var nuevaCita = await verificacion.Citas.SingleAsync(c => c.IdCita == asignada.IdCitaAsignada);
                Assert.Equal(pacientes[1].IdPaciente, nuevaCita.IdPaciente);
                Assert.Equal(fechaHora, nuevaCita.FechaHora);
                Assert.Equal("Confirmada", nuevaCita.Estado);
                Assert.Equal(1, await verificacion.Notificaciones.CountAsync(n =>
                    n.IdCita == nuevaCita.IdCita && n.Tipo == "lista_espera_asignada"));
                return;
            }

            if (flujo != FlujoAgenda.ConfirmacionConcurrente)
            {
                await ProbarReversionDeGuardadoAsync(
                    options, pacientes[0].IdPaciente, profesional.IdProfesional, servicio.IdServicio,
                    consultorio.IdConsultorio, fechaHora, reagendar: flujo == FlujoAgenda.Reagendar);
                return;
            }

            var errores = new System.Collections.Concurrent.ConcurrentBag<string>();
            async Task<bool> ConfirmarAsync(Cita cita)
            {
                await using var db = new AppDbContext(options);
                var service = new CitaService(db, NullLogger<CitaService>.Instance);
                try
                {
                    var result = await service.ConfirmarYAsignarCitaAsync(
                        cita.IdCita,
                        new CitaConfirmacionAsignacionDto
                        {
                            IdCita = cita.IdCita,
                            IdProfesional = profesional.IdProfesional,
                            IdConsultorio = consultorio.IdConsultorio,
                            Fecha = fechaHora.Date,
                            HoraInicio = fechaHora.TimeOfDay
                        });
                    return result is not null;
                }
                catch (CitaConflictException ex)
                {
                    errores.Add($"Cita {cita.IdCita}: {ex.Message}");
                    return false;
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"La confirmación concurrente de la cita {cita.IdCita} falló: {ex.Message}",
                        ex);
                }
            }

            bool[] results = await Task.WhenAll(citas.Select(ConfirmarAsync));
            Assert.True(results.Any(confirmed => confirmed),
                $"Ninguna confirmación fue aceptada. Errores: {string.Join(" | ", errores)}");

            await using (var verification = new AppDbContext(options))
            {
                Assert.Equal(1, await verification.Citas.CountAsync(c =>
                    citas.Select(x => x.IdCita).Contains(c.IdCita) && c.Estado == "Confirmada"));
                Assert.Equal(1, await verification.Citas.CountAsync(c =>
                    citas.Select(x => x.IdCita).Contains(c.IdCita) && c.Estado == "Solicitada"));
            }
        }
        finally
        {
            await LimpiarAgendaSqlAsync(
                options,
                pacientes.Select(p => p.IdPaciente).ToArray(),
                profesional.IdProfesional,
                sustituto.IdProfesional,
                especialidad.IdEspecialidad,
                servicio.IdServicio,
                consultorio.IdConsultorio);
        }
    }

    private static async Task ProbarReversionDeGuardadoAsync(
        DbContextOptions<AppDbContext> options,
        int idPaciente,
        int idProfesional,
        int idServicio,
        int idConsultorio,
        DateTime fechaOriginal,
        bool reagendar)
    {
        string marca = $"SqlIT-{Guid.NewGuid():N}";
        var solicitud = new CitaApiRequest
        {
            IdPaciente = idPaciente,
            IdProfesional = idProfesional,
            IdServicio = idServicio,
            IdConsultorio = idConsultorio,
            FechaHora = fechaOriginal,
            Estado = "Confirmada"
        };
        Cita? original = null;
        if (reagendar)
        {
            await using var db = new AppDbContext(options);
            var service = new CitaService(db, NullLogger<CitaService>.Instance);
            original = await service.CrearAsync(solicitud);
        }

        var fallo = new DbContextOptionsBuilder<AppDbContext>(options)
            .AddInterceptors(new FalloDespuesDeGuardar(guardadoObjetivo: reagendar ? 1 : 2))
            .Options;
        await using (var db = new AppDbContext(fallo))
        {
            var service = new CitaService(db, NullLogger<CitaService>.Instance);
            await Assert.ThrowsAsync<FalloGuardadoSimulado>(() => EjecutarAsync(service));
        }

        await using (var db = new AppDbContext(options))
        {
            Assert.False(await db.Auditorias.AnyAsync(a => a.IpOrigen == marca));
            if (original is null)
            {
                Assert.False(await db.Citas.AnyAsync(c => c.IdPaciente == idPaciente));
                Assert.False(await db.Notificaciones.AnyAsync(n => n.IdPaciente == idPaciente));
            }
            else
            {
                var cita = await db.Citas.SingleAsync(c => c.IdCita == original.IdCita);
                Assert.Equal(fechaOriginal, cita.FechaHora);
                Assert.Equal(original.ProgramacionId, cita.ProgramacionId);
                Assert.False(await db.CitasHistorialEstado.AnyAsync(h =>
                    h.IdCita == cita.IdCita && h.Motivo == "Reagenda de prueba"));
                var recordatorio = await db.RecordatoriosCita.SingleAsync(r => r.IdCita == cita.IdCita);
                Assert.Equal(original.ProgramacionId, recordatorio.ProgramacionId);
                Assert.Equal("pendiente", recordatorio.Estado);
            }
        }

        int idCita;
        await using (var db = new AppDbContext(options))
        {
            var service = new CitaService(db, NullLogger<CitaService>.Instance);
            var cita = await EjecutarAsync(service);
            Assert.NotNull(cita);
            idCita = cita.IdCita;
        }

        await using (var db = new AppDbContext(options))
        {
            var cita = await db.Citas.SingleAsync(c => c.IdPaciente == idPaciente);
            Assert.Equal(idCita, cita.IdCita);
            Assert.Equal(reagendar ? fechaOriginal.AddHours(2) : fechaOriginal, cita.FechaHora);
            Assert.Single(await db.Auditorias.Where(a => a.IpOrigen == marca).ToListAsync(),
                a => a.IdRegistro == idCita && a.Accion == (reagendar ? "UPDATE" : "INSERT"));
            var recordatorios = await db.RecordatoriosCita.Where(r => r.IdCita == idCita).ToListAsync();
            Assert.Single(recordatorios, r => r.Estado == "pendiente" && r.ProgramacionId == cita.ProgramacionId);
            if (original is not null)
            {
                Assert.NotEqual(original.ProgramacionId, cita.ProgramacionId);
                Assert.Single(await db.CitasHistorialEstado.Where(h => h.IdCita == idCita).ToListAsync(),
                    h => h.Motivo == "Reagenda de prueba");
                Assert.Single(recordatorios, r => r.Estado == "cancelado" && r.ProgramacionId == original.ProgramacionId);
            }
            else
            {
                Assert.Contains(await db.CitasHistorialEstado.Where(h => h.IdCita == idCita).ToListAsync(),
                    h => h.Motivo == "Cita creada");
                Assert.Single(await db.Notificaciones.Where(n => n.IdCita == idCita).ToListAsync(),
                    n => n.Tipo == "confirmacion");
            }
        }

        async Task<Cita?> EjecutarAsync(CitaService service)
        {
            if (original is null)
                return await service.CrearAsync(solicitud, ipOrigen: marca);

            return await service.ActualizarAsync(original.IdCita, new CitaApiUpdateDto
            {
                IdCita = original.IdCita,
                IdPaciente = idPaciente,
                IdProfesional = idProfesional,
                IdServicio = idServicio,
                IdConsultorio = idConsultorio,
                FechaHora = fechaOriginal.AddHours(2)
            }, ipOrigen: marca, motivoHistorial: "Reagenda de prueba");
        }
    }

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task CambiarEstadoAsync_RollsBackAuditAndHistoryOnForeignKeyFailure_ThenPersistsThem()
        => VerificarRollbackYReintentoAsync(OperacionCita.Confirmar);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task CancelarAsync_RevierteUnFalloDespuesDelGuardado_YPermiteReintentar()
        => VerificarRollbackYReintentoAsync(OperacionCita.Cancelar);

    [SqlServerIntegrationFact]
    [Trait("Category", "Integration")]
    public Task RechazarSolicitudAsync_RevierteElAviso_YPermiteReintentarSinDuplicados()
        => VerificarRollbackYReintentoAsync(OperacionCita.Rechazar);

    private enum OperacionCita { Confirmar, Cancelar, Rechazar }

    private static async Task VerificarRollbackYReintentoAsync(OperacionCita operacion)
    {
        var (estadoInicial, estadoEsperado, tipoAviso) = operacion switch
        {
            OperacionCita.Confirmar => ("Programada", "Confirmada", "cambio_estado"),
            OperacionCita.Cancelar => ("Programada", "Cancelada", "cancelacion"),
            OperacionCita.Rechazar => ("Solicitada", "Rechazada", "cita_rechazada"),
            _ => throw new ArgumentOutOfRangeException(nameof(operacion))
        };
        string connectionString =
            Environment.GetEnvironmentVariable("SMILETRACK_TEST_SQLSERVER_CONNECTION")
            ?? throw new InvalidOperationException("The SQL Server integration connection is missing.");
        EnsureLocalConnection(connectionString);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(3),
                errorNumbersToAdd: null))
            .Options;
        string suffix = Guid.NewGuid().ToString("N");
        string auditMarker = $"SqlIT-{suffix}";
        var paciente = new Paciente
        {
            TipoDocumento = "CC",
            Documento = $"T{suffix[..19]}",
            Nombres = $"SQLIT-{suffix[..12]}",
            Apellidos = suffix[..8],
            FechaNacimiento = new DateTime(1990, 1, 1),
            FechaRegistro = ColombiaClock.Today,
            Estado = "activo"
        };
        var profesional = new Profesional
        {
            Nombres = $"SQLIT-{suffix[..12]}",
            Apellidos = suffix[..8],
            RegistroMedico = $"SQLIT-{suffix}",
            Estado = "activo"
        };
        var servicio = new Servicio
        {
            Nombre = $"SQLIT-{suffix[..12]}",
            Precio = 1m,
            Estado = "activo",
            Categoria = "general",
            DuracionMinutos = 30
        };
        var consultorio = new Consultorio
        {
            Nombre = $"SQLIT-{suffix[..12]}",
            Estado = "disponible"
        };
        Cita? cita = null;
        int initialHistoryCount = 0;
        int initialAuditCount = 0;

        try
        {
            int idEstadoEsperado;
            await using (var db = new AppDbContext(options))
            {
                var estadoCatalogo = await db.EstadosCita
                    .AsNoTracking()
                    .SingleOrDefaultAsync(e => e.NombreEstado == estadoEsperado);
                Assert.NotNull(estadoCatalogo);
                idEstadoEsperado = estadoCatalogo.IdEstado;

                db.AddRange(paciente, profesional, servicio, consultorio);
                await db.SaveChangesAsync();

                cita = new Cita
                {
                    IdPaciente = paciente.IdPaciente,
                    IdProfesional = operacion == OperacionCita.Rechazar ? null : profesional.IdProfesional,
                    IdServicio = servicio.IdServicio,
                    IdConsultorio = operacion == OperacionCita.Rechazar ? null : consultorio.IdConsultorio,
                    FechaHora = ColombiaClock.Now.AddDays(10),
                    Estado = estadoInicial,
                    DuracionMinutos = 30,
                    FechaCreacion = ColombiaClock.Now
                };
                db.Citas.Add(cita);
                await db.SaveChangesAsync();

                if (operacion != OperacionCita.Confirmar)
                {
                    db.RecordatoriosCita.Add(new RecordatorioCita
                    {
                        IdCita = cita.IdCita,
                        ProgramacionId = cita.ProgramacionId,
                        Estado = "pendiente",
                        ProgramadoPara = cita.FechaHora.AddHours(-24),
                        ProximoIntentoEn = cita.FechaHora.AddHours(-24),
                        CreadoEn = ColombiaClock.Now
                    });
                    await db.SaveChangesAsync();
                }
            }

            await using (var verification = new AppDbContext(options))
            {
                initialHistoryCount = await verification.CitasHistorialEstado
                    .CountAsync(h => h.IdCita == cita.IdCita);
                initialAuditCount = await verification.Auditorias
                    .CountAsync(a => a.TablaAfectada == "Cita" &&
                                     a.IdRegistro == cita.IdCita &&
                                     a.IpOrigen == auditMarker);
            }

            await using (var db = new AppDbContext(options))
            {
                var service = new CitaService(db, NullLogger<CitaService>.Instance);
                if (operacion != OperacionCita.Confirmar)
                {
                    var failureOptions = new DbContextOptionsBuilder<AppDbContext>(options)
                        .AddInterceptors(new FalloDespuesDeGuardar())
                        .Options;
                    await using var failureDb = new AppDbContext(failureOptions);
                    var failureService = new CitaService(failureDb, NullLogger<CitaService>.Instance);
                    await Assert.ThrowsAsync<FalloGuardadoSimulado>(() =>
                        EjecutarAsync(failureService, cita.IdCita));
                }
                else
                {
                    await Assert.ThrowsAsync<DbUpdateException>(() =>
                        service.CambiarEstadoAsync(
                            cita.IdCita,
                            "Confirmada",
                            idUsuarioActor: int.MaxValue,
                            ipOrigen: auditMarker));
                }
            }

            await using (var verification = new AppDbContext(options))
            {
                var unchanged = await verification.Citas
                    .AsNoTracking()
                    .SingleAsync(c => c.IdCita == cita.IdCita);
                Assert.Equal(estadoInicial, unchanged.Estado);
                var historyAfterFailure = await verification.CitasHistorialEstado
                    .Where(h => h.IdCita == cita.IdCita)
                    .ToListAsync();
                Assert.Equal(initialHistoryCount, historyAfterFailure.Count);
                Assert.DoesNotContain(historyAfterFailure, h => h.EstadoTexto == estadoEsperado);
                Assert.Equal(initialAuditCount, await verification.Auditorias
                    .Where(a => a.TablaAfectada == "Cita" &&
                                a.IdRegistro == cita.IdCita &&
                                a.IpOrigen == auditMarker)
                    .CountAsync());
                Assert.False(await verification.Notificaciones.AnyAsync(n => n.IdCita == cita.IdCita));
                if (operacion != OperacionCita.Confirmar)
                {
                    var recordatorio = await verification.RecordatoriosCita.SingleAsync(r => r.IdCita == cita.IdCita);
                    Assert.Equal("pendiente", recordatorio.Estado);
                    Assert.NotNull(recordatorio.ProximoIntentoEn);
                }
            }

            await using (var db = new AppDbContext(options))
            {
                var service = new CitaService(db, NullLogger<CitaService>.Instance);
                await EjecutarAsync(service, cita.IdCita);
                if (operacion != OperacionCita.Confirmar)
                {
                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        EjecutarAsync(service, cita.IdCita));
                }
            }

            await using (var verification = new AppDbContext(options))
            {
                var updated = await verification.Citas
                    .AsNoTracking()
                    .SingleAsync(c => c.IdCita == cita.IdCita);
                Assert.Equal(estadoEsperado, updated.Estado);
                Assert.Equal(idEstadoEsperado, updated.IdEstado);
                Assert.Contains(
                    await verification.CitasHistorialEstado
                        .Where(h => h.IdCita == cita.IdCita)
                        .ToListAsync(),
                    h => h.EstadoTexto == estadoEsperado);
                Assert.Single(
                    await verification.Auditorias
                        .Where(a => a.TablaAfectada == "Cita" &&
                                    a.IdRegistro == cita.IdCita &&
                                    a.IpOrigen == auditMarker)
                        .ToListAsync(),
                    a => a.Accion == "UPDATE");
                Assert.Single(
                    await verification.Notificaciones
                        .Where(n => n.IdCita == cita.IdCita)
                        .ToListAsync(),
                    n => n.Tipo == tipoAviso && n.Estado == "enviada");
                if (operacion != OperacionCita.Confirmar)
                {
                    var recordatorio = await verification.RecordatoriosCita.SingleAsync(r => r.IdCita == cita.IdCita);
                    Assert.Equal("cancelado", recordatorio.Estado);
                    Assert.Null(recordatorio.ProximoIntentoEn);
                }
            }
        }
        finally
        {
            await CleanupAsync(
                options,
                cita?.IdCita,
                paciente.IdPaciente,
                profesional.IdProfesional,
                servicio.IdServicio,
                consultorio.IdConsultorio);
        }

        async Task EjecutarAsync(CitaService service, int idCita)
        {
            switch (operacion)
            {
                case OperacionCita.Confirmar:
                    Assert.NotNull(await service.CambiarEstadoAsync(idCita, estadoEsperado, ipOrigen: auditMarker));
                    break;
                case OperacionCita.Cancelar:
                    Assert.True(await service.CancelarAsync(idCita, "Motivo de prueba", ipOrigen: auditMarker));
                    break;
                case OperacionCita.Rechazar:
                    Assert.NotNull(await service.RechazarSolicitudAsync(idCita, "Motivo de prueba", ipOrigen: auditMarker));
                    break;
            }
        }
    }

    private sealed class ForzarFalloDeNotificacion : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var aviso = eventData.Context!.ChangeTracker.Entries<Notificacion>()
                .Single(n => n.State == EntityState.Added).Entity;
            aviso.Estado = "estado_invalido";
            return new ValueTask<InterceptionResult<int>>(result);
        }
    }

    private sealed class FalloGuardadoSimulado : Exception { }

    private sealed class FalloDespuesDeGuardar(int guardadoObjetivo = 1) : SaveChangesInterceptor
    {
        private int _guardados;
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
            => ++_guardados == guardadoObjetivo
                ? throw new FalloGuardadoSimulado()
                : new ValueTask<int>(result);
    }

    private static void EnsureLocalConnection(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        string server = builder.DataSource
            .Replace("tcp:", string.Empty, StringComparison.OrdinalIgnoreCase);
        int comma = server.IndexOf(',');
        if (comma >= 0)
            server = server[..comma];
        int instanceSeparator = server.IndexOf('\\');
        if (instanceSeparator >= 0)
            server = server[..instanceSeparator];

        bool isLocal = server is "." or "(local)" or "localhost" or "127.0.0.1" ||
                       string.Equals(server, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
        if (!isLocal)
            throw new InvalidOperationException("SQL Server integration tests only accept a local database.");
    }

    private static DateTime ProximoLunes()
    {
        DateTime fecha = ColombiaClock.Today.AddDays(1);
        while (fecha.DayOfWeek != DayOfWeek.Monday)
            fecha = fecha.AddDays(1);
        return fecha;
    }

    private static async Task LimpiarAgendaSqlAsync(
        DbContextOptions<AppDbContext> options,
        int[] pacienteIds,
        int profesionalId,
        int sustitutoId,
        int especialidadId,
        int servicioId,
        int consultorioId)
    {
        await using var db = new AppDbContext(options);
        db.ListaEsperaCitas.RemoveRange(await db.ListaEsperaCitas
            .Where(e => pacienteIds.Contains(e.IdPaciente)).ToListAsync());
        var existingCitaIds = await db.Citas.Where(c => pacienteIds.Contains(c.IdPaciente))
            .Select(c => c.IdCita).ToArrayAsync();
        if (existingCitaIds.Length > 0)
        {
            db.RecordatoriosCita.RemoveRange(await db.RecordatoriosCita.Where(r =>
                existingCitaIds.Contains(r.IdCita)).ToListAsync());
            db.Notificaciones.RemoveRange(await db.Notificaciones.Where(n =>
                n.IdCita.HasValue && existingCitaIds.Contains(n.IdCita.Value)).ToListAsync());
            db.CitasHistorialEstado.RemoveRange(await db.CitasHistorialEstado.Where(h =>
                existingCitaIds.Contains(h.IdCita)).ToListAsync());
            db.Auditorias.RemoveRange(await db.Auditorias.Where(a =>
                a.TablaAfectada == "Cita" && a.IdRegistro.HasValue &&
                existingCitaIds.Contains(a.IdRegistro.Value)).ToListAsync());
            db.Citas.RemoveRange(await db.Citas.Where(c => existingCitaIds.Contains(c.IdCita)).ToListAsync());
        }

        int[] profesionales = [profesionalId, sustitutoId];
        db.AusenciasProfesional.RemoveRange(await db.AusenciasProfesional
            .Where(a => profesionales.Contains(a.IdProfesional)).ToListAsync());
        db.HorariosProfesional.RemoveRange(await db.HorariosProfesional
            .Where(h => profesionales.Contains(h.IdProfesional)).ToListAsync());
        db.ProfesionalServicios.RemoveRange(await db.ProfesionalServicios
            .Where(ps => profesionales.Contains(ps.IdProfesional)).ToListAsync());
        db.ProfesionalEspecialidades.RemoveRange(await db.ProfesionalEspecialidades
            .Where(pe => profesionales.Contains(pe.IdProfesional)).ToListAsync());
        db.Profesionales.RemoveRange(await db.Profesionales
            .Where(p => profesionales.Contains(p.IdProfesional)).ToListAsync());
        var servicio = await db.Servicios.FindAsync(servicioId);
        if (servicio is not null) db.Servicios.Remove(servicio);
        var especialidad = await db.Especialidades.FindAsync(especialidadId);
        if (especialidad is not null) db.Especialidades.Remove(especialidad);
        var consultorio = await db.Consultorios.FindAsync(consultorioId);
        if (consultorio is not null) db.Consultorios.Remove(consultorio);
        db.Pacientes.RemoveRange(await db.Pacientes.Where(p => pacienteIds.Contains(p.IdPaciente)).ToListAsync());
        await db.SaveChangesAsync();
    }

    private static async Task CleanupAsync(
        DbContextOptions<AppDbContext> options,
        int? idCita,
        int idPaciente,
        int idProfesional,
        int idServicio,
        int idConsultorio)
    {
        await using var db = new AppDbContext(options);
        if (idCita is > 0)
        {
            int citaId = idCita.Value;
            db.RecordatoriosCita.RemoveRange(
                await db.RecordatoriosCita.Where(r => r.IdCita == citaId).ToListAsync());
            db.Notificaciones.RemoveRange(
                await db.Notificaciones.Where(n => n.IdCita == citaId).ToListAsync());
            db.CitasHistorialEstado.RemoveRange(
                await db.CitasHistorialEstado.Where(h => h.IdCita == citaId).ToListAsync());
            db.Auditorias.RemoveRange(
                await db.Auditorias
                    .Where(a => a.TablaAfectada == "Cita" && a.IdRegistro == citaId)
                    .ToListAsync());

            var cita = await db.Citas.FindAsync(citaId);
            if (cita is not null)
                db.Citas.Remove(cita);
        }

        if (idConsultorio > 0)
        {
            var consultorio = await db.Consultorios.FindAsync(idConsultorio);
            if (consultorio is not null)
                db.Consultorios.Remove(consultorio);
        }

        if (idServicio > 0)
        {
            var servicio = await db.Servicios.FindAsync(idServicio);
            if (servicio is not null)
                db.Servicios.Remove(servicio);
        }

        if (idProfesional > 0)
        {
            var profesional = await db.Profesionales.FindAsync(idProfesional);
            if (profesional is not null)
                db.Profesionales.Remove(profesional);
        }

        if (idPaciente > 0)
        {
            var paciente = await db.Pacientes.FindAsync(idPaciente);
            if (paciente is not null)
                db.Pacientes.Remove(paciente);
        }

        await db.SaveChangesAsync();
    }
}
