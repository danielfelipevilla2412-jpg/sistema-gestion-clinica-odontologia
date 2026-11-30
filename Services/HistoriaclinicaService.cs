using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Api.HistoriasClinicas;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.ViewModels;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SmileTrack_MVC.Services;

/// <summary>
/// Yeray - Lógica de negocio de Historia Clínica, extraída de
/// HistoriaClinicaController para que la compartan las vistas MVC clásicas y
/// la API REST (api/v1/historias-clinicas), sin duplicar reglas.
///
/// Notas_Clinica y Control_Postoperatorio usan sus tablas como fuente única.
/// El JSON de Historia_Clinica conserva temporalmente el formulario clínico
/// legado y el mapeo del modelo 3D del odontograma.
/// </summary>
public sealed class HistoriaClinicaService : IHistoriaClinicaService
{
    private static readonly HashSet<string> EstadosOdontograma = new(StringComparer.OrdinalIgnoreCase)
    {
        "caries",
        "endodoncia",
        "sellante",
        "placa",
        "sano",
        "obturacion",
        "restauracion",
        "corona",
        "extraccion",
        "ausente",
        "implante",
        "fractura",
        "protesis"
    };

    private readonly AppDbContext _context;
    private readonly ILogger<HistoriaClinicaService> _logger;
    private readonly ICitaService _citaService;

    public HistoriaClinicaService(
        AppDbContext context,
        ILogger<HistoriaClinicaService> logger,
        ICitaService citaService)
    {
        _context = context;
        _logger = logger;
        _citaService = citaService;
    }

    // ═════════════════════════════════════════════════════════════════════
    // Lógica interna compartida (antes métodos privados del MVC controller)
    // ═════════════════════════════════════════════════════════════════════

    public async Task<HistoriaClinica> CrearHistoriaClinicaAsync(int pacienteId, CancellationToken ct = default)
    {
        var historiaExistente = await _context.HistoriasClinicas
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId, ct);
        if (historiaExistente is not null)
        {
            if (!historiaExistente.Activa)
            {
                historiaExistente.Activa = true;
                await _context.SaveChangesAsync(ct);
            }

            return historiaExistente;
        }

        var historia = new HistoriaClinica
        {
            IdPaciente = pacienteId,
            FechaApertura = DateTime.UtcNow,
            Activa = true,
            ObservacionesGenerales = string.Empty
        };

        _context.HistoriasClinicas.Add(historia);
        await _context.SaveChangesAsync(ct);
        return historia;
    }

    /// <summary>
    /// Guarda el odontograma: cada diente modificado se guarda como fila
    /// individual con trazabilidad real en Registro_Odontograma. Solo se conserva
    /// el mapeo de identificadores del modelo 3D en ObservacionesGenerales.
    /// </summary>
    /// <remarks>
    /// Yeray (2025) - TRAZABILIDAD: se usa request.CitaId para enlazar cada
    /// RegistroOdontograma con la cita en que se realizó el tratamiento.
    /// Si CitaId llega, debe pertenecer al paciente; no se descarta silenciosamente.
    /// </remarks>
    public async Task<(bool Success, string Message, int? HistoriaId)> GuardarOdontogramaInternoAsync(
        int pacienteId,
        OdontogramaGuardarRequest request,
        int? idProfesional,
        CancellationToken ct = default)
    {
        string? validationError = ValidarOdontograma(request);
        if (validationError is not null)
            return (false, validationError, null);

        var pacienteExiste = await _context.Pacientes.AnyAsync(p => p.IdPaciente == pacienteId, ct);
        if (!pacienteExiste)
            return (false, "El paciente indicado no existe.", null);

        // Una cita inválida no debe perder trazabilidad silenciosamente.
        int? citaIdValidado = null;
        if (request.CitaId.HasValue)
        {
            if (request.CitaId.Value <= 0)
                return (false, "La cita indicada no es válida.", null);

            bool citaValida = await _context.Citas
                .AnyAsync(c => c.IdCita == request.CitaId.Value && c.IdPaciente == pacienteId, ct);

            if (!citaValida)
                return (false, "La cita no pertenece al paciente indicado.", null);

            citaIdValidado = request.CitaId;
        }

        var historia = await _context.HistoriasClinicas
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId, ct);
        historia ??= await CrearHistoriaClinicaAsync(pacienteId, ct);
        if (!historia.Activa)
            return (false, "La historia clínica del paciente está inactiva.", null);

        JsonObject estadoActual;
        try
        {
            estadoActual = string.IsNullOrWhiteSpace(historia.ObservacionesGenerales)
                ? new JsonObject()
                : JsonNode.Parse(historia.ObservacionesGenerales) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            estadoActual = new JsonObject();
        }

        var mapeoAnterior = new Dictionary<string, string>(StringComparer.Ordinal);
        if (estadoActual["mapeoFDI"] is JsonObject mapeoAnteriorJson)
        {
            foreach (var (instanceId, numeroNode) in mapeoAnteriorJson)
            {
                string? numeroFdi = numeroNode?.ToString();
                if (!string.IsNullOrWhiteSpace(numeroFdi))
                    mapeoAnterior[instanceId] = numeroFdi;
            }
        }

        var numerosFdiRemapeados = mapeoAnterior
            .Where(asignacion => !request.MapeoFDI.TryGetValue(asignacion.Key, out var numeroNuevo)
                || !string.Equals(asignacion.Value, numeroNuevo, StringComparison.Ordinal))
            .Select(asignacion => asignacion.Value)
            .Where(numeroFdi => !request.MapeoFDI.Values.Contains(numeroFdi, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (var (instanceId, registroPieza) in request.Registros)
        {
            string numeroFdi = request.MapeoFDI[instanceId];

            // Solo el último tratamiento de cada pieza se guarda como estado actual
            var ultimo = registroPieza.Tratamientos.LastOrDefault();
            if (ultimo is null) continue;

            var registroExistente = await _context.RegistrosOdontograma
                .Where(r => r.IdHistoria == historia.IdHistoria && r.NumeroFdi == numeroFdi)
                .OrderByDescending(r => r.FechaRegistro)
                .FirstOrDefaultAsync(ct);

            bool estadoCambio = registroExistente is null
                || !string.Equals(registroExistente.Estado, ultimo.Key, StringComparison.OrdinalIgnoreCase);
            bool observacionCambio = !string.Equals(
                registroExistente?.Observacion ?? "",
                ultimo.Obs ?? "",
                StringComparison.Ordinal);
            bool otraCita = citaIdValidado.HasValue
                && registroExistente?.IdCita != citaIdValidado;

            DateTime fechaRegistro = registroExistente?.FechaRegistro ?? DateTime.UtcNow;
            if (estadoCambio || observacionCambio || otraCita)
            {
                fechaRegistro = DateTime.UtcNow;
                _context.RegistrosOdontograma.Add(new RegistroOdontograma
                {
                    IdHistoria = historia.IdHistoria,
                    NumeroFdi = numeroFdi,
                    NombrePieza = registroPieza.NombrePieza,
                    Estado = ultimo.Key ?? "sano",
                    Observacion = ultimo.Obs,
                    FechaRegistro = fechaRegistro,
                    IdProfesional = idProfesional,
                    // Yeray (2025): antes siempre null; ahora se usa la cita validada
                    IdCita = citaIdValidado
                });
            }

            ultimo.Fecha = fechaRegistro.ToString("O");
        }

        foreach (var numeroFdi in numerosFdiRemapeados)
        {
            var registroActual = await _context.RegistrosOdontograma
                .Where(registro => registro.IdHistoria == historia.IdHistoria && registro.NumeroFdi == numeroFdi)
                .OrderByDescending(registro => registro.FechaRegistro)
                .FirstOrDefaultAsync(ct);

            if (registroActual is null
                || string.Equals(registroActual.Estado, "sin_registro", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            DateTime fechaRegistro = DateTime.UtcNow;
            if (fechaRegistro <= registroActual.FechaRegistro)
                fechaRegistro = registroActual.FechaRegistro.AddTicks(1);
            _context.RegistrosOdontograma.Add(new RegistroOdontograma
            {
                IdHistoria = historia.IdHistoria,
                NumeroFdi = numeroFdi,
                Estado = "sin_registro",
                FechaRegistro = fechaRegistro,
                IdProfesional = idProfesional,
                IdCita = citaIdValidado
            });
        }

        // Keep dated map snapshots so historical views can resolve the model nodes
        // using the FDI assignment that was active on the selected date.
        bool mapeoCambio = mapeoAnterior.Count != request.MapeoFDI.Count
            || mapeoAnterior.Any(asignacion =>
                !request.MapeoFDI.TryGetValue(asignacion.Key, out var numeroNuevo)
                || !string.Equals(asignacion.Value, numeroNuevo, StringComparison.Ordinal));
        if (mapeoCambio)
        {
            var fechaMapeo = DateTime.UtcNow;
            var historialMapeos = estadoActual["mapeoFDIHistorial"] as JsonArray;
            if (historialMapeos is null)
            {
                historialMapeos = new JsonArray();
                estadoActual["mapeoFDIHistorial"] = historialMapeos;
            }

            if (historialMapeos.Count == 0 && mapeoAnterior.Count > 0)
            {
                var fechaAnterior = DateTime.TryParse(
                    estadoActual["mapeoFDIActualizadoEn"]?.ToString()
                        ?? estadoActual["actualizadoEn"]?.ToString(),
                    out var fechaActualizacion)
                    ? fechaActualizacion
                    : fechaMapeo;
                historialMapeos.Add(new JsonObject
                {
                    ["fecha"] = fechaAnterior,
                    ["mapeoFDI"] = JsonSerializer.SerializeToNode(mapeoAnterior)
                });
            }

            historialMapeos.Add(new JsonObject
            {
                ["fecha"] = fechaMapeo,
                ["mapeoFDI"] = JsonSerializer.SerializeToNode(request.MapeoFDI)
            });
            estadoActual["mapeoFDIActualizadoEn"] = fechaMapeo;
        }

        // El JSON conserva solo el mapeo del modelo 3D; los estados clínicos viven
        // en Registro_Odontograma.
        estadoActual["mapeoFDI"] = JsonSerializer.SerializeToNode(request.MapeoFDI);
        estadoActual.Remove("registros");
        estadoActual["actualizadoEn"] = DateTime.UtcNow;
        historia.ObservacionesGenerales = estadoActual.ToJsonString();

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al guardar el odontograma (pacienteId={PacienteId}).", pacienteId);
            return (false, "No fue posible guardar el odontograma.", null);
        }

        return (true, "Odontograma guardado correctamente.", historia.IdHistoria);
    }

    private static string? ValidarOdontograma(OdontogramaGuardarRequest request)
    {
        if (request.Registros is null || request.MapeoFDI is null)
            return "Los registros y el mapeo FDI son obligatorios.";

        if (request.Registros.Count > 52)
            return "El odontograma contiene más piezas de las permitidas.";

        var dientesMapeados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (instanceId, numeroFdi) in request.MapeoFDI)
        {
            if (string.IsNullOrWhiteSpace(instanceId) || !NumeroFdiHelper.EsValido(numeroFdi))
                return "El mapeo contiene un número FDI inválido.";

            if (!dientesMapeados.Add(numeroFdi))
                return "Un número FDI no puede asignarse a más de una pieza.";
        }

        foreach (var (instanceId, pieza) in request.Registros)
        {
            if (string.IsNullOrWhiteSpace(instanceId) || pieza is null)
                return "El odontograma contiene una pieza inválida.";

            if (!request.MapeoFDI.ContainsKey(instanceId))
                return "Asigna un número FDI a cada pieza antes de guardar.";

            if (pieza.NombrePieza?.Length > 150)
                return "El nombre de una pieza supera la longitud permitida.";

            if (pieza.Tratamientos is null)
                return "El historial de una pieza no es válido.";

            foreach (var tratamiento in pieza.Tratamientos)
            {
                if (tratamiento is null || string.IsNullOrWhiteSpace(tratamiento.Key)
                    || !EstadosOdontograma.Contains(tratamiento.Key))
                {
                    return "El odontograma contiene un estado clínico no permitido.";
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Registra una nota clínica: fila real en Nota_Clinica (fuente para la API)
    /// con vínculo opcional a una cita. Las notas se leen de esta tabla y no se
    /// duplican en ObservacionesGenerales.
    /// </summary>
    public async Task<(bool Success, string Message, NotaClinicaApiDto? Nota)> RegistrarNotaClinicaAsync(
        int pacienteId,
        NotaClinicaGuardarRequest request,
        int? idProfesional,
        string doctorNombre,
        CancellationToken ct = default)
    {
        if (request.CitaId is int citaId)
        {
            if (citaId <= 0 || !await _context.Citas.AnyAsync(
                    c => c.IdCita == citaId && c.IdPaciente == pacienteId,
                    ct))
            {
                return (false, "La cita no pertenece al paciente indicado.", null);
            }

            if (await _context.NotasClinicas.AnyAsync(n => n.IdCita == citaId, ct))
                return (false, "Esta cita ya tiene una nota registrada.", null);
        }

        var historia = await _context.HistoriasClinicas
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId && h.Activa, ct)
            ?? await CrearHistoriaClinicaAsync(pacienteId, ct);

        var entidad = new NotaClinica
        {
            IdHistoria = historia.IdHistoria,
            IdProfesional = idProfesional,
            IdCita = request.CitaId,
            Fecha = DateTime.UtcNow,
            Diagnostico = request.Diagnostico,
            Procedimiento = request.Procedimiento,
            ProximaCita = request.ProximaCita,
            Estado = "Realizado"
        };
        _context.NotasClinicas.Add(entidad);

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _logger.LogInformation(ex, "La cita ya tiene una nota clínica (citaId={CitaId}).", request.CitaId);
            return (false, "Esta cita ya tiene una nota registrada.", null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al registrar la nota clínica (pacienteId={PacienteId}).", pacienteId);
            return (false, "No fue posible registrar la nota clínica.", null);
        }

        var dto = new NotaClinicaApiDto
        {
            IdNota = entidad.IdNota,
            CitaId = entidad.IdCita,
            Fecha = entidad.Fecha,
            Doctor = doctorNombre,
            Diagnostico = entidad.Diagnostico,
            Procedimiento = entidad.Procedimiento,
            ProximaCita = entidad.ProximaCita,
            Estado = entidad.Estado
        };

        return (true, "Nota clínica registrada correctamente.", dto);
    }

    public async Task<(bool Success, string Message)> FinalizarConsultaAsync(
        FinalizarConsultaRequest request,
        int? idProfesional,
        string doctorNombre,
        CancellationToken ct = default)
    {
        var cita = await _context.Citas
            .AsNoTracking()
            .Where(c => c.IdCita == request.CitaId && c.IdPaciente == request.PacienteId)
            .Select(c => new { c.IdProfesional, c.Estado })
            .FirstOrDefaultAsync(ct);
        if (cita is null)
            return (false, "La cita no pertenece al paciente indicado.");
        if (idProfesional is not > 0 || cita.IdProfesional != idProfesional)
            return (false, "Solo el profesional asignado puede finalizar esta consulta.");
        if (EstadoCitaHelper.Normalize(cita.Estado) == "no_asistida"
            && string.IsNullOrWhiteSpace(request.Nota.Diagnostico)
            && string.IsNullOrWhiteSpace(request.Nota.Procedimiento))
        {
            return (false, "Registra el diagnóstico o procedimiento para corregir la inasistencia.");
        }

        int? idUsuarioActor = idProfesional is > 0
            ? await _context.Profesionales
                .AsNoTracking()
                .Where(p => p.IdProfesional == idProfesional.Value)
                .Select(p => p.IdUsuario)
                .FirstOrDefaultAsync(ct)
            : null;

        var executionStrategy = _context.Database.CreateExecutionStrategy();
        return await executionStrategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            try
            {
                request.Nota.PacienteId = request.PacienteId;
                request.Nota.CitaId = request.CitaId;
                var (notaOk, notaMessage, _) = await RegistrarNotaClinicaAsync(
                    request.PacienteId,
                    request.Nota,
                    idProfesional,
                    doctorNombre,
                    ct);
                if (!notaOk)
                {
                    await transaction.RollbackAsync(ct);
                    return (false, notaMessage);
                }

                var odontogramaRequest = new OdontogramaGuardarRequest
                {
                    PacienteId = request.PacienteId,
                    CitaId = request.CitaId,
                    Registros = request.Registros,
                    MapeoFDI = request.MapeoFDI
                };
                var (odontogramaOk, odontogramaMessage, _) = await GuardarOdontogramaInternoAsync(
                    request.PacienteId,
                    odontogramaRequest,
                    idProfesional,
                    ct);
                if (!odontogramaOk)
                {
                    await transaction.RollbackAsync(ct);
                    return (false, odontogramaMessage);
                }

                var citaActualizada = await _citaService.CambiarEstadoAsync(
                    request.CitaId,
                    "Atendida",
                    idUsuarioActor,
                    ct,
                    permitirCorreccionInasistencia: true,
                    idProfesionalActor: idProfesional);
                if (citaActualizada is null)
                {
                    await transaction.RollbackAsync(ct);
                    return (false, "No se encontró la cita para finalizar.");
                }

                await transaction.CommitAsync(ct);
                return (true, "Consulta finalizada y guardada correctamente.");
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync(ct);
                return (false, ex.Message);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(ct);
                _logger.LogError(ex,
                    "Error al finalizar la consulta (pacienteId={PacienteId}, citaId={CitaId}).",
                    request.PacienteId,
                    request.CitaId);
                return (false, "No fue posible finalizar la consulta.");
            }
        });
    }

    /// <summary>
    /// Registra el control postoperatorio de una cita: fila real en
    /// Control_Postoperatorio, relación 1 a 1 con Cita.
    /// </summary>
    public async Task<(bool Success, string Message)> RegistrarControlPostoperatorioAsync(
        ControlPostoperatorioGuardarRequest request,
        CancellationToken ct = default)
    {
        if (request.CitaId is null)
            return (false, "No se recibió la cita del control postoperatorio.");

        var cita = await _context.Citas.FirstOrDefaultAsync(c => c.IdCita == request.CitaId, ct);
        if (cita is null)
            return (false, "No se encontró la cita indicada.");

        await CrearHistoriaClinicaAsync(cita.IdPaciente, ct);

        string instruccionesJson = JsonSerializer.Serialize(
            (request.Instructions ?? []).Select(i => new { text = i.Text ?? "", @checked = i.Checked }));

        var controlExistente = await _context.ControlesPostoperatorios
            .FirstOrDefaultAsync(c => c.IdCita == request.CitaId, ct);

        if (controlExistente is null)
        {
            _context.ControlesPostoperatorios.Add(new ControlPostoperatorio
            {
                IdCita = request.CitaId.Value,
                Status = request.Status ?? "stable",
                InstruccionesJson = instruccionesJson,
                Observaciones = request.Observations ?? "",
                FechaRegistro = DateTime.UtcNow
            });
        }
        else
        {
            controlExistente.Status = request.Status ?? "stable";
            controlExistente.InstruccionesJson = instruccionesJson;
            controlExistente.Observaciones = request.Observations ?? "";
            controlExistente.FechaRegistro = DateTime.UtcNow;
        }

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al registrar el control postoperatorio (citaId={CitaId}).", request.CitaId);
            return (false, "No fue posible guardar el control postoperatorio.");
        }

        return (true, "Control postoperatorio guardado correctamente.");
    }

    // ═════════════════════════════════════════════════════════════════════
    // Endpoints de la API REST (api/v1/historias-clinicas)
    // ═════════════════════════════════════════════════════════════════════

    public async Task<HistoriaClinicaApiDto?> ObtenerHistoriaApiAsync(int pacienteId, CancellationToken ct = default)
    {
        var historia = await _context.HistoriasClinicas
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId && h.Activa, ct);

        if (historia is null) return null;

        var odontograma = await ObtenerOdontogramaApiAsync(pacienteId, ct);
        return MapearHistoriaDto(historia, odontograma);
    }

    public async Task<HistoriaClinicaApiOperationResult> CrearHistoriaApiAsync(int pacienteId, CancellationToken ct = default)
    {
        try
        {
            bool pacienteExiste = await _context.Pacientes.AnyAsync(p => p.IdPaciente == pacienteId, ct);
            if (!pacienteExiste)
                return HistoriaClinicaApiOperationResult.Fail("El paciente indicado no existe.", 404);

            var historia = await CrearHistoriaClinicaAsync(pacienteId, ct);
            var dto = MapearHistoriaDto(historia, []);

            return HistoriaClinicaApiOperationResult.Ok("Historia clínica creada correctamente.", dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en CrearHistoriaApiAsync (pacienteId={PacienteId}).", pacienteId);
            return HistoriaClinicaApiOperationResult.Fail("No fue posible crear la historia clínica.", 500);
        }
    }

    public async Task<List<NotaClinicaApiDto>> ObtenerNotasApiAsync(int pacienteId, CancellationToken ct = default)
    {
        var historia = await _context.HistoriasClinicas
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId && h.Activa, ct);

        if (historia is null) return [];

        return await _context.NotasClinicas
            .AsNoTracking()
            .Include(n => n.Profesional)
            .Where(n => n.IdHistoria == historia.IdHistoria &&
                        n.Estado != "Preparación")
            .OrderByDescending(n => n.Fecha)
            .Select(n => new NotaClinicaApiDto
            {
                IdNota = n.IdNota,
                CitaId = n.IdCita,
                Fecha = n.Fecha,
                Doctor = n.Profesional != null ? $"Dr(a). {n.Profesional.Nombres} {n.Profesional.Apellidos}" : null,
                Diagnostico = n.Diagnostico,
                Procedimiento = n.Procedimiento,
                ProximaCita = n.ProximaCita,
                Estado = n.Estado
            })
            .ToListAsync(ct);
    }

    public async Task<HistoriaClinicaApiOperationResult> CrearNotaApiAsync(
        int pacienteId,
        NotaClinicaApiCreateDto dto,
        int? idProfesional,
        string doctorNombre,
        CancellationToken ct = default)
    {
        try
        {
            bool pacienteExiste = await _context.Pacientes.AnyAsync(p => p.IdPaciente == pacienteId, ct);
            if (!pacienteExiste)
                return HistoriaClinicaApiOperationResult.Fail("El paciente indicado no existe.", 404);

            var request = new NotaClinicaGuardarRequest
            {
                PacienteId = pacienteId,
                Diagnostico = dto.Diagnostico,
                Procedimiento = dto.Procedimiento,
                ProximaCita = dto.ProximaCita
            };

            var (success, message, nota) = await RegistrarNotaClinicaAsync(pacienteId, request, idProfesional, doctorNombre, ct);

            return success
                ? HistoriaClinicaApiOperationResult.Ok(message, nota: nota)
                : HistoriaClinicaApiOperationResult.Fail(message, 500);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en CrearNotaApiAsync (pacienteId={PacienteId}).", pacienteId);
            return HistoriaClinicaApiOperationResult.Fail("No fue posible registrar la nota clínica.", 500);
        }
    }

    public async Task<List<OdontogramaPiezaApiDto>> ObtenerOdontogramaApiAsync(int pacienteId, CancellationToken ct = default)
    {
        var historia = await _context.HistoriasClinicas
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.IdPaciente == pacienteId && h.Activa, ct);

        if (historia is null) return [];

        var registros = await _context.RegistrosOdontograma
            .AsNoTracking()
            .Include(r => r.Profesional)
            .Where(r => r.IdHistoria == historia.IdHistoria)
            .OrderByDescending(r => r.FechaRegistro)
            .ToListAsync(ct);

        return registros
            .GroupBy(registro => registro.NumeroFdi, StringComparer.Ordinal)
            .Select(grupo => grupo.First())
            .Where(registro => !string.Equals(
                registro.Estado,
                "sin_registro",
                StringComparison.OrdinalIgnoreCase))
            .OrderBy(registro => registro.NumeroFdi, StringComparer.Ordinal)
            .Select(r => new OdontogramaPiezaApiDto
            {
                NumeroFdi = r.NumeroFdi,
                NombrePieza = r.NombrePieza,
                Estado = r.Estado,
                Observacion = r.Observacion,
                FechaRegistro = r.FechaRegistro,
                Profesional = r.Profesional != null ? $"Dr(a). {r.Profesional.Nombres} {r.Profesional.Apellidos}" : null
            })
            .ToList();
    }

    public async Task<HistoriaClinicaApiOperationResult> GuardarOdontogramaApiAsync(
        int pacienteId,
        OdontogramaGuardarRequest request,
        int? idProfesional,
        CancellationToken ct = default)
    {
        try
        {
            string? validationError = ValidarOdontograma(request);
            if (validationError is not null)
                return HistoriaClinicaApiOperationResult.Fail(validationError, 422);

            bool pacienteExiste = await _context.Pacientes.AnyAsync(p => p.IdPaciente == pacienteId, ct);
            if (!pacienteExiste)
                return HistoriaClinicaApiOperationResult.Fail("El paciente indicado no existe.", 404);

            request.PacienteId = pacienteId;
            var (success, message, historiaId) = await GuardarOdontogramaInternoAsync(pacienteId, request, idProfesional, ct);

            if (!success || historiaId is null)
                return HistoriaClinicaApiOperationResult.Fail(
                    message,
                    message == "La historia clínica del paciente está inactiva." ? 409 : 422);

            var odontograma = await ObtenerOdontogramaApiAsync(pacienteId, ct);
            var historia = await _context.HistoriasClinicas.AsNoTracking().FirstAsync(h => h.IdHistoria == historiaId, ct);

            return HistoriaClinicaApiOperationResult.Ok(message, MapearHistoriaDto(historia, odontograma));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en GuardarOdontogramaApiAsync (pacienteId={PacienteId}).", pacienteId);
            return HistoriaClinicaApiOperationResult.Fail("No fue posible guardar el odontograma.", 500);
        }
    }

    public async Task<HistoriaClinicaApiOperationResult> CambiarEstadoApiAsync(int idHistoria, bool activa, CancellationToken ct = default)
    {
        try
        {
            var historia = await _context.HistoriasClinicas.FirstOrDefaultAsync(h => h.IdHistoria == idHistoria, ct);
            if (historia is null)
                return HistoriaClinicaApiOperationResult.NotFound();

            historia.Activa = activa;
            await _context.SaveChangesAsync(ct);

            var odontograma = await ObtenerOdontogramaApiAsync(historia.IdPaciente, ct);
            return HistoriaClinicaApiOperationResult.Ok(
                $"La historia clínica fue {(activa ? "activada" : "desactivada")} correctamente.",
                MapearHistoriaDto(historia, odontograma));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en CambiarEstadoApiAsync (idHistoria={IdHistoria}).", idHistoria);
            return HistoriaClinicaApiOperationResult.Fail("No fue posible cambiar el estado de la historia clínica.", 500);
        }
    }

    // ═════════════════════════════════════════════════════════════════════
    // Ownership (rol Paciente)
    // ═════════════════════════════════════════════════════════════════════

    public async Task<bool> EsPropioPacienteAsync(int pacienteId, int idUsuario, CancellationToken ct = default)
    {
        return await _context.Pacientes
            .AnyAsync(p => p.IdPaciente == pacienteId && p.IdUsuario == idUsuario, ct);
    }

    public async Task<bool> ProfesionalPuedeAccederPacienteAsync(
        int pacienteId,
        int idUsuario,
        CancellationToken ct = default)
    {
        int? idProfesional = await _context.Profesionales
            .Where(p => p.IdUsuario == idUsuario)
            .Select(p => (int?)p.IdProfesional)
            .FirstOrDefaultAsync(ct);

        if (idProfesional is null)
            return false;

        return await _context.Pacientes
            .AnyAsync(p => p.IdPaciente == pacienteId
                && (p.IdProfesionalAsignado == idProfesional
                    || _context.Citas.Any(c =>
                        c.IdPaciente == p.IdPaciente
                        && c.IdProfesional == idProfesional)),
                ct);
    }

    public async Task<bool> ProfesionalPuedeAccederHistoriaAsync(
        int historiaId,
        int idUsuario,
        CancellationToken ct = default)
    {
        int? pacienteId = await _context.HistoriasClinicas
            .Where(h => h.IdHistoria == historiaId)
            .Select(h => (int?)h.IdPaciente)
            .FirstOrDefaultAsync(ct);

        return pacienteId.HasValue
            && await ProfesionalPuedeAccederPacienteAsync(pacienteId.Value, idUsuario, ct);
    }

    // ── Helpers privados ──────────────────────────────────────────────────

    private static HistoriaClinicaApiDto MapearHistoriaDto(HistoriaClinica historia, List<OdontogramaPiezaApiDto> odontograma) => new()
    {
        IdHistoria = historia.IdHistoria,
        IdPaciente = historia.IdPaciente,
        FechaApertura = historia.FechaApertura,
        Activa = historia.Activa,
        Odontograma = odontograma
    };
}