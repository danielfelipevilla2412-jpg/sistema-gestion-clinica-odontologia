using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SmileTrack_MVC.Controllers;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using SmileTrack_MVC.Services;
using Xunit;

namespace SmileTrack_MVC.Tests.Controllers;

public class HistoriaClinicaStructuredDataTests
{
    [Fact]
    public async Task BuscarPacientesHistoria_FiltraPorNombreCompletoYAccesoProfesional()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);
        paciente.Nombres = "Samuel";
        paciente.Apellidos = "Torres";
        paciente.Documento = "987654";
        db.Pacientes.Add(new Paciente
        {
            Nombres = "Samuel",
            Apellidos = "Torres",
            Documento = "111222",
            FechaNacimiento = new DateTime(1988, 1, 1)
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<JsonResult>(
            await controller.BuscarPacientesHistoria("Samuel Torres", CancellationToken.None));

        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var pacientes = payload.RootElement.GetProperty("pacientes").EnumerateArray().ToArray();
        var pacienteEncontrado = Assert.Single(pacientes);
        Assert.Equal(paciente.IdPaciente, pacienteEncontrado.GetProperty("id").GetInt32());
        Assert.Equal("Samuel Torres", pacienteEncontrado.GetProperty("nombre").GetString());
    }

    [Fact]
    public async Task BuscarPacientesHistoria_SinTerminoListaPacientesVinculadosAlProfesional()
    {
        await using var db = await CrearBaseAsync();
        var (controller, pacienteAsignado, profesional) = CrearControlador(db);
        var pacienteConCita = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Con cita",
            Documento = "654321",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        var pacienteSinVinculo = new Paciente
        {
            Nombres = "Paciente",
            Apellidos = "Sin vínculo",
            Documento = "112233",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        db.Pacientes.AddRange(pacienteConCita, pacienteSinVinculo);
        await db.SaveChangesAsync();
        db.Citas.Add(new Cita
        {
            IdPaciente = pacienteConCita.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.UtcNow.AddDays(1),
            Estado = "Programada"
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<JsonResult>(
            await controller.BuscarPacientesHistoria(null, CancellationToken.None));

        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var root = payload.RootElement;
        var pacientes = root.GetProperty("pacientes").EnumerateArray().ToArray();
        Assert.Equal(2, pacientes.Length);
        Assert.Contains(pacientes, paciente =>
            paciente.GetProperty("id").GetInt32() == pacienteAsignado.IdPaciente);
        Assert.Contains(pacientes, paciente =>
            paciente.GetProperty("id").GetInt32() == pacienteConCita.IdPaciente);
        Assert.DoesNotContain(pacientes, paciente =>
            paciente.GetProperty("id").GetInt32() == pacienteSinVinculo.IdPaciente);
        Assert.False(root.GetProperty("hayMasPacientes").GetBoolean());
    }

    [Fact]
    public async Task Stodo03Historial_PreservaMapeoDeNodosYReconstruyeRegistros()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true,
            ObservacionesGenerales = JsonSerializer.Serialize(new
            {
                mapeoFDI = new Dictionary<string, string> { ["node-16"] = "16" }
            })
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        db.RegistrosOdontograma.Add(new RegistroOdontograma
        {
            IdHistoria = historia.IdHistoria,
            NumeroFdi = "16",
            NombrePieza = "Primer molar superior derecho",
            Estado = "caries",
            Observacion = "Lesión oclusal",
            FechaRegistro = DateTime.UtcNow,
            IdProfesional = profesional.IdProfesional
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(
            await controller.Stodo03Historial(paciente.IdPaciente, null, null));
        var model = Assert.IsType<HistorialPacienteViewModel>(result.Model);
        using var estado = JsonDocument.Parse(model.Odontograma.EstadoPersistido!);

        Assert.Equal(
            "16",
            estado.RootElement.GetProperty("mapeoFDI").GetProperty("node-16").GetString());
        Assert.Single(estado.RootElement.GetProperty("mapeoFDI").EnumerateObject());
        Assert.Equal(model.Odontograma.EstadoPersistido, model.Odontograma.ObservacionesGenerales);
        Assert.Equal(
            "caries",
            estado.RootElement.GetProperty("registros").GetProperty("node-16")
                .GetProperty("tratamientos")[0].GetProperty("key").GetString());
        Assert.Contains(model.LineaDeTiempo, item =>
            item.Categoria == "odontograma" && item.Descripcion.Contains("Lesión oclusal"));
    }

    [Fact]
    public async Task Stodo03Historial_MuestraEnMiniElEstadoActualDelFdiRemapeado()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true,
            ObservacionesGenerales = JsonSerializer.Serialize(new
            {
                mapeoFDI = new Dictionary<string, string> { ["node-a"] = "12" }
            })
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var fechaAnterior = DateTime.UtcNow.AddDays(-1);
        db.RegistrosOdontograma.AddRange(
            new RegistroOdontograma
            {
                IdHistoria = historia.IdHistoria,
                NumeroFdi = "11",
                Estado = "caries",
                FechaRegistro = fechaAnterior,
                IdProfesional = profesional.IdProfesional
            },
            new RegistroOdontograma
            {
                IdHistoria = historia.IdHistoria,
                NumeroFdi = "11",
                Estado = "sin_registro",
                FechaRegistro = DateTime.UtcNow,
                IdProfesional = profesional.IdProfesional
            },
            new RegistroOdontograma
            {
                IdHistoria = historia.IdHistoria,
                NumeroFdi = "12",
                Estado = "caries",
                Observacion = "Lesión",
                FechaRegistro = DateTime.UtcNow,
                IdProfesional = profesional.IdProfesional
            });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(
            await controller.Stodo03Historial(paciente.IdPaciente, null, null));
        var model = Assert.IsType<HistorialPacienteViewModel>(result.Model);
        using var estado = JsonDocument.Parse(model.Odontograma.EstadoPersistido!);

        Assert.False(estado.RootElement.GetProperty("registros").TryGetProperty("fdi-11", out _));
        Assert.Equal(
            "caries",
            estado.RootElement.GetProperty("registros").GetProperty("node-a")
                .GetProperty("tratamientos")[0].GetProperty("key").GetString());
        Assert.Equal("12", estado.RootElement.GetProperty("mapeoFDI").GetProperty("node-a").GetString());
    }

    [Fact]
    public async Task Stodo04Odontograma_ReconstruyePiezasTemporalesFDI()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        db.RegistrosOdontograma.Add(new RegistroOdontograma
        {
            IdHistoria = historia.IdHistoria,
            NumeroFdi = "55",
            NombrePieza = "Segundo molar superior temporal derecho",
            Estado = "caries",
            FechaRegistro = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(
            await controller.Stodo04Odontograma(paciente.IdPaciente, null, null));
        var model = Assert.IsType<OdontogramaViewModel>(result.Model);
        using var estado = JsonDocument.Parse(model.EstadoPersistido!);

        Assert.Equal(
            "55",
            estado.RootElement.GetProperty("mapeoFDI").GetProperty("fdi-55").GetString());
        Assert.Equal(
            "caries",
            estado.RootElement.GetProperty("registros").GetProperty("fdi-55")
                .GetProperty("tratamientos")[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task ObtenerOdontogramaHasta_DevuelveElMapeoFDIVigenteEnLaFecha()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);
        var fechaMapeoAnterior = new DateTime(2026, 1, 10, 12, 0, 0);
        var fechaMapeoNuevo = fechaMapeoAnterior.AddDays(1);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = fechaMapeoAnterior,
            Activa = true,
            ObservacionesGenerales = JsonSerializer.Serialize(new
            {
                mapeoFDI = new Dictionary<string, string> { ["node-a"] = "12" },
                mapeoFDIHistorial = new[]
                {
                    new
                    {
                        fecha = fechaMapeoAnterior,
                        mapeoFDI = new Dictionary<string, string> { ["node-a"] = "11" }
                    },
                    new
                    {
                        fecha = fechaMapeoNuevo,
                        mapeoFDI = new Dictionary<string, string> { ["node-a"] = "12" }
                    }
                }
            })
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await controller.ObtenerOdontogramaHasta(
            paciente.IdPaciente,
            DateOnly.FromDateTime(fechaMapeoAnterior)));
        using var response = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));

        Assert.Equal(
            "11",
            response.RootElement.GetProperty("mapeoFDI").GetProperty("node-a").GetString());
    }

    [Fact]
    public async Task Stodo03Historial_SinMapeoConservaCompatibilidadConIdentificadorFdi()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true,
            ObservacionesGenerales = "{}"
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        db.RegistrosOdontograma.Add(new RegistroOdontograma
        {
            IdHistoria = historia.IdHistoria,
            NumeroFdi = "16",
            NombrePieza = "Primer molar superior derecho",
            Estado = "caries",
            FechaRegistro = DateTime.UtcNow,
            IdProfesional = profesional.IdProfesional
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(
            await controller.Stodo03Historial(paciente.IdPaciente, null, null));
        var model = Assert.IsType<HistorialPacienteViewModel>(result.Model);
        using var estado = JsonDocument.Parse(model.Odontograma.EstadoPersistido!);

        Assert.Equal(
            "16",
            estado.RootElement.GetProperty("mapeoFDI").GetProperty("fdi-16").GetString());
        Assert.Equal(
            "caries",
            estado.RootElement.GetProperty("registros").GetProperty("fdi-16")
                .GetProperty("tratamientos")[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task Stodo03Historial_PreservaMapeoFdiSinteticoDeLaVistaActual()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true,
            ObservacionesGenerales = JsonSerializer.Serialize(new
            {
                mapeoFDI = new Dictionary<string, string> { ["fdi-16"] = "16" }
            })
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        db.RegistrosOdontograma.Add(new RegistroOdontograma
        {
            IdHistoria = historia.IdHistoria,
            NumeroFdi = "16",
            NombrePieza = "Primer molar superior derecho",
            Estado = "caries",
            FechaRegistro = DateTime.UtcNow,
            IdProfesional = profesional.IdProfesional
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(
            await controller.Stodo03Historial(paciente.IdPaciente, null, null));
        var model = Assert.IsType<HistorialPacienteViewModel>(result.Model);
        using var estado = JsonDocument.Parse(model.Odontograma.EstadoPersistido!);

        Assert.Equal(
            "16",
            estado.RootElement.GetProperty("mapeoFDI").GetProperty("fdi-16").GetString());
        Assert.Equal(
            "caries",
            estado.RootElement.GetProperty("registros").GetProperty("fdi-16")
                .GetProperty("tratamientos")[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task GuardarFormularioHistoria_GuardaConsultaRelacionadaSinCrearCita()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);
        db.DiagnosticosCie10.Add(new DiagnosticoCie10
        {
            Codigo = "K02.1",
            Descripcion = "Caries de la dentina",
            VersionCatalogo = "prueba",
            Fuente = "catálogo de pruebas"
        });
        await db.SaveChangesAsync();

        await controller.GuardarFormularioHistoria(new HistoriaFormularioGuardarRequest
        {
            PacienteId = paciente.IdPaciente,
            MotivoConsulta = "Dolor al masticar",
            AntecedentesMedicos = "Hipertensión controlada",
            Alergias = "Penicilina",
            SintomasSignos = ["Dolor", "Sensibilidad"],
            DiagnosticoPrincipalCodigo = "K021",
            EvolucionClinica = "Evaluación inicial"
        });

        var consulta = await db.ConsultasClinicas
            .Include(c => c.Sintomas)
            .Include(c => c.Diagnosticos)
            .SingleAsync();
        var historia = await db.HistoriasClinicas.SingleAsync();
        Assert.Equal(historia.IdHistoria, consulta.IdHistoria);
        Assert.Null(consulta.IdCita);
        Assert.Null(consulta.IdNota);
        Assert.Equal("Dolor al masticar", consulta.MotivoConsulta);
        Assert.Equal("Hipertensión controlada", consulta.AntecedentesMedicos);
        Assert.Equal("Penicilina", consulta.Alergias);
        Assert.Equal(2, consulta.Sintomas.Count);
        Assert.Contains(consulta.Diagnosticos, d => d.CodigoCie10 == "K02.1" && d.EsPrincipal);
        Assert.DoesNotContain("formularioHistoria", historia.ObservacionesGenerales);
    }

    [Fact]
    public async Task GuardarFormularioHistoria_RechazaCodigoCie10NoCargadoSinCrearHistoria()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);

        var result = await controller.GuardarFormularioHistoria(new HistoriaFormularioGuardarRequest
        {
            PacienteId = paciente.IdPaciente,
            DiagnosticoPrincipalCodigo = "K02.1"
        });

        Assert.IsType<UnprocessableEntityObjectResult>(result);
        Assert.Empty(await db.HistoriasClinicas.ToListAsync());
        Assert.Empty(await db.ConsultasClinicas.ToListAsync());
    }

    [Fact]
    public async Task GuardarPlanTratamiento_GuardaServicioEstadoYPiezaFdi()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var servicio = new Servicio
        {
            Nombre = "Restauración",
            Estado = "activo",
            Categoria = "operatoria"
        };
        db.Servicios.Add(servicio);
        await db.SaveChangesAsync();
        db.ProfesionalServicios.Add(new ProfesionalServicio
        {
            IdProfesional = profesional.IdProfesional,
            IdServicio = servicio.IdServicio,
            Activo = true
        });
        await db.SaveChangesAsync();

        var resultado = await controller.GuardarPlanTratamiento(new PlanTratamientoGuardarRequest
        {
            PacienteId = paciente.IdPaciente,
            ServicioId = servicio.IdServicio,
            NumeroFdi = "16",
            Estado = "propuesto",
            Observacion = "Valorar pieza temporal"
        });

        Assert.IsType<JsonResult>(resultado);
        var plan = await db.PlanesTratamiento.SingleAsync();
        Assert.Equal(paciente.IdPaciente, plan.HistoriaClinica!.IdPaciente);
        Assert.Equal(servicio.IdServicio, plan.IdServicio);
        Assert.Equal(profesional.IdProfesional, plan.IdProfesional);
        Assert.Equal("16", plan.NumeroFdi);
        Assert.Equal("propuesto", plan.Estado);
        Assert.Equal("Valorar pieza temporal", plan.Observacion);
    }

    // Yeray: Verifica que las sesiones se registren como eventos y que superar la estimación solo genere una advertencia.
    [Fact]
    public async Task RegistrarSesionPlan_PermiteSuperarEstimacionYAuditaElEvento()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var servicio = new Servicio { Nombre = "Control", Estado = "activo", Categoria = "operatoria" };
        db.Servicios.Add(servicio);
        await db.SaveChangesAsync();
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        var plan = new PlanTratamiento
        {
            IdHistoria = historia.IdHistoria,
            IdServicio = servicio.IdServicio,
            IdProfesional = profesional.IdProfesional,
            SesionesEstimadas = 0
        };
        db.PlanesTratamiento.Add(plan);
        await db.SaveChangesAsync();

        var cita = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            IdServicio = servicio.IdServicio,
            FechaHora = DateTime.Today.AddDays(-1).AddHours(9),
            Estado = "Atendida"
        };
        db.Citas.Add(cita);
        await db.SaveChangesAsync();

        var request = new PlanSesionRegistrarRequest { CitaId = cita.IdCita };
        var result = await controller.RegistrarSesionPlan(plan.IdPlan, request, CancellationToken.None);
        var duplicado = await controller.RegistrarSesionPlan(plan.IdPlan, request, CancellationToken.None);
        Assert.IsType<UnprocessableEntityObjectResult>(duplicado);

        Assert.IsType<JsonResult>(result);
        var sesion = await db.SesionesPlan.SingleAsync();
        Assert.Equal(plan.IdPlan, sesion.IdPlan);
        Assert.Equal(cita.IdCita, sesion.IdCita);
        Assert.Equal(cita.FechaHora.Date, sesion.FechaSesion);
        Assert.Equal(profesional.IdProfesional, sesion.IdProfesionalRegistro);
        Assert.False(sesion.Anulada);
        Assert.Contains("superan la estimación", (string?)result.GetType().GetProperty("Value")?.GetValue(result)?.GetType().GetProperty("message")?.GetValue(result.GetType().GetProperty("Value")?.GetValue(result)));
        Assert.Contains("Plan_Sesion", (await db.Auditorias.SingleAsync()).TablaAfectada);
    }

    // Yeray: Comprueba que anular conserva el evento, exige motivo y registra la corrección sin borrarlo.
    [Fact]
    public async Task AnularSesionPlan_ConservaRegistroYAuditaMotivo()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var servicio = new Servicio { Nombre = "Control", Estado = "activo", Categoria = "operatoria" };
        db.Servicios.Add(servicio);
        await db.SaveChangesAsync();
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();
        var plan = new PlanTratamiento
        {
            IdHistoria = historia.IdHistoria,
            IdServicio = servicio.IdServicio,
            IdProfesional = profesional.IdProfesional
        };
        db.PlanesTratamiento.Add(plan);
        await db.SaveChangesAsync();
        var sesion = new PlanSesion
        {
            IdPlan = plan.IdPlan,
            IdProfesionalRegistro = profesional.IdProfesional,
            FechaSesion = DateTime.UtcNow
        };
        db.SesionesPlan.Add(sesion);
        await db.SaveChangesAsync();

        var result = await controller.AnularSesionPlan(
            sesion.IdSesion,
            new PlanSesionAnularRequest { Motivo = "Registro duplicado" },
            CancellationToken.None);

        Assert.IsType<JsonResult>(result);
        var stored = await db.SesionesPlan.SingleAsync();
        Assert.True(stored.Anulada);
        Assert.Equal("Registro duplicado", stored.MotivoAnulacion);
        Assert.Equal(profesional.IdProfesional, stored.IdProfesionalAnula);
        var auditoria = await db.Auditorias.SingleAsync();
        Assert.Equal("UPDATE", auditoria.Accion);
        Assert.Equal("Plan_Sesion", auditoria.TablaAfectada);
    }

    [Fact]
    public async Task GuardarFormularioHistoria_VinculaConsultaConNotaYCitaProxima()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var citaConsulta = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.Now.AddDays(1),
            Estado = "programada"
        };
        var citaProxima = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.Now.AddDays(30),
            Estado = "programada"
        };
        db.Citas.AddRange(citaConsulta, citaProxima);
        db.DiagnosticosCie10.Add(new DiagnosticoCie10
        {
            Codigo = "K02.1",
            Descripcion = "Caries de la dentina",
            VersionCatalogo = "prueba",
            Fuente = "catálogo de pruebas"
        });
        await db.SaveChangesAsync();

        await controller.GuardarFormularioHistoria(new HistoriaFormularioGuardarRequest
        {
            PacienteId = paciente.IdPaciente,
            CitaId = citaConsulta.IdCita,
            ProximaCitaId = citaProxima.IdCita,
            DiagnosticoPrincipalCodigo = "K02.1",
            MotivoConsulta = "Control"
        });

        var consulta = await db.ConsultasClinicas.SingleAsync();
        Assert.Equal(citaConsulta.IdCita, consulta.IdCita);
        Assert.Equal(citaProxima.IdCita, consulta.IdProximaCita);
    }

    [Fact]
    public async Task ExportarHistoriaClinicaPdf_DevuelvePdfParaPacienteAsignado()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, _) = CrearControlador(db);
        db.HistoriasClinicas.Add(new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        });
        await db.SaveChangesAsync();

        var result = await controller.ExportarHistoriaClinicaPdf(paciente.IdPaciente, CancellationToken.None);

        var archivo = Assert.IsType<FileContentResult>(result);
        Assert.Equal("application/pdf", archivo.ContentType);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(archivo.FileContents, 0, 5));
    }

    [Fact]
    public async Task Stodo03Historial_CargaEvolucionDeCadaCitaAtendidaYOmiteLasNoAsistidas()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var citas = new[]
        {
            new Cita { IdPaciente = paciente.IdPaciente, IdProfesional = profesional.IdProfesional, FechaHora = DateTime.Today.AddDays(-4), Estado = "Atendida", MotivoConsulta = "Dolor" },
            new Cita { IdPaciente = paciente.IdPaciente, IdProfesional = profesional.IdProfesional, FechaHora = DateTime.Today.AddDays(-2), Estado = "Finalizada" },
            new Cita { IdPaciente = paciente.IdPaciente, IdProfesional = profesional.IdProfesional, FechaHora = DateTime.Today.AddDays(-1), Estado = "No asistió" }
        };
        db.Citas.AddRange(citas);
        await db.SaveChangesAsync();

        db.ConsultasClinicas.AddRange(
            new ConsultaClinica
            {
                IdHistoria = historia.IdHistoria,
                IdCita = citas[0].IdCita,
                MotivoConsulta = "Dolor al masticar",
                EnfermedadActual = "Molestia de tres días",
                AntecedentesMedicos = "Hipertensión controlada",
                Habitos = "Cepillado dos veces al día",
                Alergias = "Penicilina",
                EvolucionClinica = "Se realiza valoración",
                Prescripcion = "Control en una semana",
                Diagnosticos = [new DiagnosticoConsulta { Descripcion = "Caries dental", EsPrincipal = true }],
                Sintomas = [new SintomaConsulta { Descripcion = "Sensibilidad", Orden = 0 }]
            },
            new ConsultaClinica
            {
                IdHistoria = historia.IdHistoria,
                IdCita = citas[1].IdCita,
                EvolucionClinica = "Evolución de segunda cita"
            },
            new ConsultaClinica
            {
                IdHistoria = historia.IdHistoria,
                IdCita = citas[2].IdCita,
                EvolucionClinica = "No debe aparecer como atención"
            });
        db.NotasClinicas.Add(new NotaClinica
        {
            IdHistoria = historia.IdHistoria,
            IdCita = citas[0].IdCita,
            IdProfesional = profesional.IdProfesional,
            Diagnostico = "Caries dental",
            Procedimiento = "Restauración",
            Estado = "Realizado"
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await controller.Stodo03Historial(paciente.IdPaciente, null, null));
        var model = Assert.IsType<HistorialPacienteViewModel>(result.Model);

        Assert.Equal(2, model.EvolucionesPorCita.Count);
        Assert.Contains(model.EvolucionesPorCita, item => item.CitaId == citas[0].IdCita
            && item.MotivoConsulta == "Dolor al masticar"
            && item.EnfermedadActual == "Molestia de tres días"
            && item.AntecedentesMedicos == "Hipertensión controlada"
            && item.Habitos == "Cepillado dos veces al día"
            && item.Alergias == "Penicilina"
            && item.Diagnosticos.Contains("Caries dental")
            && item.Procedimientos.Contains("Restauración"));
        Assert.Contains(model.EvolucionesPorCita, item => item.CitaId == citas[1].IdCita
            && item.EvolucionClinica == "Evolución de segunda cita");
        Assert.DoesNotContain(model.EvolucionesPorCita, item => item.CitaId == citas[2].IdCita);
    }

    [Fact]
    public async Task StrecHistorialData_UsaUltimaAtencionContadoresNormalizadosYConsultaEstructurada()
    {
        await using var db = await CrearBaseAsync();
        var (controller, paciente, profesional) = CrearControlador(db);
        paciente.Estado = "ACTIVO";
        paciente.Alergias = "   ";
        profesional.Estado = "ACTIVO";
        var historia = new HistoriaClinica
        {
            IdPaciente = paciente.IdPaciente,
            FechaApertura = DateTime.UtcNow,
            Activa = true
        };
        db.HistoriasClinicas.Add(historia);
        await db.SaveChangesAsync();

        var citaAtendida = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.Today.AddDays(-3),
            Estado = "Finalizada"
        };
        var citaFutura = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.Today.AddDays(3),
            Estado = "Programada"
        };
        var citaSinAsistencia = new Cita
        {
            IdPaciente = paciente.IdPaciente,
            IdProfesional = profesional.IdProfesional,
            FechaHora = DateTime.Today.AddDays(-1),
            Estado = "No asistió"
        };
        db.Citas.AddRange(citaAtendida, citaFutura, citaSinAsistencia);
        await db.SaveChangesAsync();

        db.ConsultasClinicas.Add(new ConsultaClinica
        {
            IdHistoria = historia.IdHistoria,
            IdCita = citaAtendida.IdCita,
            MotivoConsulta = "Dolor dental",
            EnfermedadActual = "Molestia de tres días",
            EvolucionClinica = "Valoración y control",
            Prescripcion = "Control en una semana",
            Diagnosticos = [new DiagnosticoConsulta { Descripcion = "Caries dental", EsPrincipal = true }],
            Sintomas = [new SintomaConsulta { Descripcion = "Sensibilidad", Orden = 0 }]
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<JsonResult>(await controller.StrecHistorialData());
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var root = payload.RootElement;
        var stats = root.GetProperty("stats");
        var pacienteJson = root.GetProperty("items")[0];
        var atenciones = pacienteJson.GetProperty("consultas");

        Assert.Equal(1, stats.GetProperty("total").GetInt32());
        Assert.Equal(1, stats.GetProperty("activos").GetInt32());
        Assert.Equal(1, stats.GetProperty("odontologos").GetInt32());
        Assert.Equal(0, stats.GetProperty("alertas").GetInt32());
        Assert.Equal(citaAtendida.FechaHora.Date, DateTime.Parse(pacienteJson.GetProperty("ultimaConsulta").GetString()!).Date);
        Assert.Single(atenciones.EnumerateArray());
        Assert.Equal("Dolor dental", atenciones[0].GetProperty("motivoConsulta").GetString());
        Assert.Equal("Caries dental", atenciones[0].GetProperty("diagnostico").GetString());
        Assert.Equal("Valoración y control", atenciones[0].GetProperty("evolucionClinica").GetString());
    }

    private static async Task<AppDbContext> CrearBaseAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        var profesional = new Profesional
        {
            IdUsuario = 7,
            Nombres = "Ana",
            Apellidos = "Odontóloga",
            RegistroMedico = "RM-7"
        };
        var paciente = new Paciente
        {
            TipoDocumento = "CC",
            Documento = "123456",
            Nombres = "Luis",
            Apellidos = "Paciente",
            FechaNacimiento = new DateTime(1990, 1, 1)
        };
        db.Profesionales.Add(profesional);
        db.Pacientes.Add(paciente);
        await db.SaveChangesAsync();
        paciente.IdProfesionalAsignado = profesional.IdProfesional;
        await db.SaveChangesAsync();
        return db;
    }

    private static (HistoriaClinicaController Controller, Paciente Paciente, Profesional Profesional) CrearControlador(
        AppDbContext db)
    {
        var profesional = db.Profesionales.Single();
        var paciente = db.Pacientes.Single();
        var citaService = new CitaService(db, NullLogger<CitaService>.Instance);
        var historiaService = new HistoriaClinicaService(
            db,
            NullLogger<HistoriaClinicaService>.Instance,
            citaService);
        var controller = new HistoriaClinicaController(
            db,
            historiaService,
            new AuditoriaHistoriaClinicaService(db),
            new ConfigurationBuilder().Build(),
            NullLogger<HistoriaClinicaController>.Instance,
            new SmileTrack_MVC.Services.Perfiles.PerfilPacienteService(db));
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Role, "Profesional")
        ], "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        return (controller, paciente, profesional);
    }
}
