/**
 * ============================================
 * SmileTrack — Módulo: Gestión de Profesionales
 * Componente: GestionProfesionalesController
 * ============================================
 * Archivo: Controllers/GestionDeProfesionales/ProfesionalesController.cs
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Controlador MVC responsable de la gestión integral del cuerpo profesional (odontólogos,
 * especialistas y auxiliares). Administra la interfaz de usuario para el registro, edición,
 * consulta de perfiles y reportes clínicos de profesionales de la clínica.
 *
 * REGLAS DE NEGOCIO PRINCIPALES:
 * - Requiere rol "Administrador" para la edición/creación de perfiles y asignación de credenciales.
 * - Validación estricta de Registro Médico único y formato de correo corporativo/teléfono.
 * - Sincronización automática de credenciales de usuario (Hash de contraseña vía BCrypt/Helper)
 *   para garantizar la integridad entre la entidad Profesional y la entidad Usuario de acceso.
 * - Integración con IProfesionalService para separar la persistencia de la lógica de presentación.
 *
 * DEPENDENCIAS TÉCNICAS:
 * - AppDbContext, IProfesionalService, ProfesionalEstadoHelper, ILogger
 * ============================================
 */

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.Shared;
using SmileTrack_MVC.Models.ViewModels;
using SmileTrack_MVC.Services;
using System.Globalization;
using System.Text.Json;

namespace SmileTrack_MVC.Controllers;

public partial class GestionProfesionalesController(
    AppDbContext context,
    ILogger<GestionProfesionalesController> logger,
    IProfesionalService profesionalService,
    IWebHostEnvironment environment) : Controller
{
    private readonly AppDbContext _context = context;
    private readonly ILogger<GestionProfesionalesController> _logger = logger;
    private readonly IProfesionalService _profesionalService = profesionalService;
    private readonly IWebHostEnvironment _environment = environment;
    private static readonly HashSet<string> TiposCredencial = new(StringComparer.Ordinal)
    {
        "Certificado médico", "Título de especialidad", "Estudios complementarios", "Registro profesional"
    };

    private const string MensajeErrorFallback =
        "Ocurrió un error inesperado al cargar la página. Por favor intente nuevamente. Si el problema persiste, contacte al soporte.";

    private static bool EsTelefonoValido(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono)) return true;
        string digitsOnly = new string(telefono.Where(char.IsDigit).ToArray());
        return digitsOnly.Length is >= 7 and <= 15;
    }

    [HttpGet]
    [Authorize(Roles = "Administrador")]
    [Route("gestion-de-profesionales/st-adm-07-gestion-profesionales")]
    public async Task<IActionResult> Stadm07GestionProfesionales([FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? search = null, [FromQuery] string? especialidad = null, [FromQuery] string? estado = null, CancellationToken ct = default)
    {
        try
        {
            await CargarDatosProfesionales(BuildReturnUrl(), new PaginationQuery
            {
                Page = page,
                PageSize = pageSize,
                Search = search,
                Estado = estado,
                Profesional = especialidad
            }, ct);
            ViewData["CredencialesProfesionales"] = await _context.CredencialesProfesionales
                .AsNoTracking()
                .Include(d => d.Profesional)
                .OrderByDescending(d => d.FechaSubida)
                .ToListAsync(ct);
            return View("~/Views/Gestion_De_Profesionales/st-adm-07-gestion-profesionales/index.cshtml");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cargando Stadm07GestionProfesionales (pagina={Pagina}, search={Search})", page, search);
            TempData["ErrorValidacion"] = MensajeErrorFallback;
            return View("~/Views/Gestion_De_Profesionales/st-adm-07-gestion-profesionales/index.cshtml");
        }
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Recepcionista")]
    [Route("gestion-de-profesionales/ausencias/datos")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ListarAusenciasRecepcion(CancellationToken ct)
    {
        var data = await _context.AusenciasProfesional.AsNoTracking()
            .OrderBy(a => a.FechaInicio).ThenBy(a => a.IdAusencia)
            .Select(a => new
            {
                a.IdAusencia, a.IdProfesional, a.Tipo, a.FechaInicio, a.FechaFin, a.Observaciones,
                profesional = a.Profesional == null ? "Sin asignar" : a.Profesional.Nombres + " " + a.Profesional.Apellidos
            }).ToListAsync(ct);

        return Ok(new { data, hoy = DateOnly.FromDateTime(SmileTrack_MVC.Helpers.ColombiaClock.Today) });
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Recepcionista")]
    [Route("gestion-de-profesionales/ausencias")]
    public async Task<IActionResult> AusenciasProfesionales(CancellationToken ct = default)
    {
        try
        {
            ViewData["ProfesionalesAusencias"] = await _context.Profesionales
                .AsNoTracking()
                .OrderBy(p => p.Apellidos)
                .ThenBy(p => p.Nombres)
                .ToListAsync(ct);

            return View("~/Views/Gestion_De_Profesionales/st-rec-07-ausencias/index.cshtml");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cargando la gestión de ausencias profesionales.");
            TempData["ErrorValidacion"] = MensajeErrorFallback;
            return View("~/Views/Gestion_De_Profesionales/st-rec-07-ausencias/index.cshtml");
        }
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Profesional")]
    [Route("gestion-de-profesionales/st-adm-14-reportes-clinicos")]
    public async Task<IActionResult> Stadm14ReportesClinicos([FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string? search = null, [FromQuery] string? profesional = null, [FromQuery] string? mes = null, CancellationToken ct = default)
    {
        // ── A6: Control de acceso por rol para reportes clínicos (RN-18) ────
        // Profesional solo puede ver sus propios datos.
        // Si no tiene fila asociada en la tabla Profesionales, se deniega.
        int? idProfesionalForzado = null;
        if (User.IsInRole("Profesional"))
        {
            string? userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdStr, out int userId))
            {
                TempData["ErrorValidacion"] = "No fue posible identificar al profesional autenticado.";
                return View("~/Views/Gestion_De_Profesionales/st-adm-14-reportes-clinicos/index.cshtml");
            }

            var profCheck = await _context.Profesionales.AsNoTracking()
                .FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);

            if (profCheck is null)
            {
                TempData["ErrorValidacion"] = "Su cuenta no está vinculada a un profesional activo. Contacte al administrador.";
                return View("~/Views/Gestion_De_Profesionales/st-adm-14-reportes-clinicos/index.cshtml");
            }

            // Forzar filtro al propio profesional; ignorar cualquier ?profesional= externo
            idProfesionalForzado = profCheck.IdProfesional;
            profesional = null;
        }

        try
        {
            if (User.IsInRole("Profesional"))
                ViewData["ProfesionalesReportes"] = new List<string>();
            else
                await CargarDatosProfesionales(BuildReturnUrl(), null, ct);
            await CargarDatosReportesClinicos(page, pageSize, search, profesional, mes, idProfesionalForzado, ct);
            return View("~/Views/Gestion_De_Profesionales/st-adm-14-reportes-clinicos/index.cshtml");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cargando Stadm14ReportesClinicos (pagina={Pagina}, mes={Mes})", page, mes);
            TempData["ErrorValidacion"] = MensajeErrorFallback;
            return View("~/Views/Gestion_De_Profesionales/st-adm-14-reportes-clinicos/index.cshtml");
        }
    }

    [HttpGet]
    [Authorize(Roles = "Profesional,Administrador")]
    [Route("gestion-de-profesionales/st-odo-01-dashboard")]
    public async Task<IActionResult> Stodo01Dashboard(CancellationToken ct = default)
    {
        try
        {
            string? userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(userIdStr, out int userId))
            {
                var profesional = await _context.Profesionales.FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);
                if (profesional != null)
                {
                    var hoy = ColombiaClock.Today;
                    var ahora = ColombiaClock.Now;
                    var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
                    var finMes = inicioMes.AddMonths(1);

                    var citasDelMes = await _context.Citas
                        .Include(c => c.Paciente)
                        .Include(c => c.Servicio)
                        .Include(c => c.Consultorio)
                        .Where(c => c.IdProfesional == profesional.IdProfesional && c.FechaHora >= inicioMes && c.FechaHora < finMes)
                        .AsNoTracking()
                        .ToListAsync(ct);

                    ViewData["OdoPacientesActivos"] = citasDelMes.Select(c => c.IdPaciente).Distinct().Count();
                    ViewData["OdoCitasHoy"] = citasDelMes.Count(c => c.FechaHora.Date == hoy);

                    // Atendidas SOLO de hoy: alimenta la tarjeta "Citas atendidas" y la barra de
                    // progreso del día (evita que el progreso supere 100%). El valor mensual
                    // OdoCitasAtendidas se reserva para el panel "Tus citas del mes".
                    ViewData["OdoCitasAtendidasHoy"] = citasDelMes.Count(c =>
                        c.FechaHora.Date == hoy && EstadoCitaHelper.Normalize(c.Estado) == "atendida");

                    // Es una estimación a precio de catálogo, no una factura ni un pago.
                    decimal valorEstimadoServiciosMes = citasDelMes
                        .Where(c => EstadoCitaHelper.Normalize(c.Estado) == "atendida" && c.Servicio != null)
                        .Sum(c => c.Servicio!.Precio);
                    ViewData["OdoIngresosMes"] = valorEstimadoServiciosMes;

                    ViewData["OdoCitasAtendidas"] = citasDelMes.Count(c => EstadoCitaHelper.Normalize(c.Estado) == "atendida");
                    // Solo cuentan como "programadas" las citas que todavía no han pasado; las
                    // vencidas que siguen en espera ya no deben inflar el KPI.
                    ViewData["OdoCitasProgramadas"] = citasDelMes.Count(c =>
                        c.FechaHora >= ahora &&
                        EstadoCitaHelper.Normalize(c.Estado) == "programada");
                    ViewData["OdoCitasCanceladas"] = citasDelMes.Count(c => EstadoCitaHelper.Normalize(c.Estado) == "cancelada");
                    ViewData["OdoCitasNoAsistio"] = citasDelMes.Count(c => EstadoCitaHelper.Normalize(c.Estado) == "no_asistida");
                    ViewData["OdoTotalCitasMes"] = citasDelMes.Count;

                    // "Próximas citas de hoy": se excluyen las que ya pasaron de hora.
                    ViewData["OdoProximasCitas"] = citasDelMes
                        .Where(c =>
                            c.FechaHora.Date == hoy &&
                            c.FechaHora >= ahora &&
                            EstadoCitaHelper.Normalize(c.Estado) is "programada" or "confirmada")
                        .OrderBy(c => c.FechaHora)
                        .Take(4)
                        .ToList();

                    ViewData["OdoUltimosPacientes"] = citasDelMes
                        .Where(c => EstadoCitaHelper.Normalize(c.Estado) == "atendida")
                        .OrderByDescending(c => c.FechaHora)
                        .Take(3)
                        .ToList();

                    // Valor estimado de servicios atendidos a precio de catálogo; no mide facturación ni recaudo.
                    var inicioPeriodo = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-2);

                    var citasPeriodo = await _context.Citas
                        .AsNoTracking()
                        .Include(c => c.Servicio)
                        .Where(c =>
                            c.IdProfesional == profesional.IdProfesional &&
                            c.FechaHora >= inicioPeriodo &&
                            c.FechaHora < finMes)
                        .ToListAsync(ct);

                    var revenueMonths = Enumerable.Range(0, 3)
                        .Select(offset => inicioPeriodo.AddMonths(offset))
                        .Select(monthStart =>
                        {
                            var nextMonth = monthStart.AddMonths(1);
                            var amount = citasPeriodo
                                .Where(c =>
                                    c.FechaHora >= monthStart &&
                                    c.FechaHora < nextMonth &&
                                    (
                                        c.Estado?.Trim().ToLowerInvariant() == "atendida" ||
                                        c.Estado?.Trim().ToLowerInvariant() == "finalizada" ||
                                        c.Estado?.Trim().ToLowerInvariant() == "completada" ||
                                        c.Estado?.Trim().ToLowerInvariant() == "realizada"
                                    ))
                                .Sum(c => c.Servicio?.Precio ?? 0m);

                            // Se serializan en minúscula para que coincidan con las claves
                            // que consume renderRevenueChart() en el cliente (item.mes / item.valor).
                            return new
                            {
                                mes = monthStart.ToString("MMMM", new System.Globalization.CultureInfo("es-CO")),
                                mesNumero = monthStart.Month,
                                anio = monthStart.Year,
                                valor = amount
                            };
                        })
                        .ToList();

                    ViewData["OdoRevenueMonthsJson"] =
                        System.Text.Json.JsonSerializer.Serialize(revenueMonths);

                    ViewData["OdoFechaActual"] = hoy;

                    // ═══════════════════════════════════════════════════════════════
                    // NUEVAS CONSULTAS PARA MEJORAS DEL DASHBOARD
                    // ═══════════════════════════════════════════════════════════════

                    // 1. PRÓXIMA CITA URGENTE (con datos del paciente incluidos)
                    var proximaCitaUrgente = citasDelMes
                        .Where(c =>
                            c.FechaHora >= ahora &&
                            EstadoCitaHelper.Normalize(c.Estado) is "programada" or "confirmada")
                        .OrderBy(c => c.FechaHora)
                        .FirstOrDefault();

                    ViewData["OdoProximaCitaUrgente"] = proximaCitaUrgente;

                    // 2. CITAS PENDIENTES DE CONFIRMAR (estado "Agendada" o "programada")
                    //    Solo las que aún no han pasado: una cita vencida ya no está pendiente.
                    var citasPendientesConfirmar = citasDelMes.Count(c =>
                        c.FechaHora >= ahora &&
                        EstadoCitaHelper.Normalize(c.Estado) == "programada");

                    ViewData["CitasPendientesConfirmar"] = citasPendientesConfirmar;

                    // 3. PACIENTES EN ESPERA (citas de hoy en estado "Confirmada" y hora ya pasada)
                    var pacientesEnEspera = citasDelMes.Count(c =>
                        c.FechaHora.Date == hoy &&
                        c.FechaHora <= ahora &&
                        EstadoCitaHelper.Normalize(c.Estado) == "confirmada");

                    ViewData["PacientesEnEspera"] = pacientesEnEspera;

                    // 4. HISTORIAS CLÍNICAS PENDIENTES (citas atendidas hoy sin notas)
                    var historiasPendientes = citasDelMes.Count(c =>
                        c.FechaHora.Date == hoy &&
                        EstadoCitaHelper.Normalize(c.Estado) == "atendida" &&
                        string.IsNullOrWhiteSpace(c.Notas));

                    ViewData["HistoriasPendientes"] = historiasPendientes;

                    // 5. RENDIMIENTO DEL DÍA (cálculo de tasa de asistencia)
                    var citasHoyTotal = citasDelMes.Count(c => c.FechaHora.Date == hoy);
                    var citasHoyAtendidas = citasDelMes.Count(c =>
                        c.FechaHora.Date == hoy &&
                        EstadoCitaHelper.Normalize(c.Estado) == "atendida");
                    
                    var tasaAsistencia = citasHoyTotal > 0 
                        ? (int)Math.Round((double)citasHoyAtendidas / citasHoyTotal * 100) 
                        : 0;

                    ViewData["TasaAsistenciaHoy"] = tasaAsistencia;

                    // 6. ÚLTIMA ATENCIÓN DEL PACIENTE DE LA PRÓXIMA CITA (para contexto)
                    if (proximaCitaUrgente != null)
                    {
                        var atencionesPrevias = await _context.Citas
                            .Include(c => c.Servicio)
                            .AsNoTracking()
                            .Where(c =>
                                c.IdPaciente == proximaCitaUrgente.IdPaciente &&
                                c.IdProfesional == profesional.IdProfesional &&
                                c.FechaHora < proximaCitaUrgente.FechaHora)
                            .ToListAsync(ct);
                        var ultimaAtencionPaciente = atencionesPrevias
                            .Where(c => EstadoCitaHelper.Normalize(c.Estado) == "atendida")
                            .OrderByDescending(c => c.FechaHora)
                            .FirstOrDefault();

                        ViewData["UltimaAtencionProximaCita"] = ultimaAtencionPaciente;
                    }
                }
            }

            return View("~/Views/Gestion_De_Profesionales/st-odo-01-dashboard/index.cshtml");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cargando Stodo01Dashboard para profesional {Usuario}", User.Identity?.Name ?? "anonimo");
            TempData["ErrorValidacion"] = MensajeErrorFallback;
            return View("~/Views/Gestion_De_Profesionales/st-odo-01-dashboard/index.cshtml");
        }
    }

    [HttpGet]
    [Authorize(Roles = "Profesional,Administrador")]
    [Route("api/profesionales/dashboard-stats")]
    public async Task<IActionResult> DashboardStats(CancellationToken ct = default)
    {
        // Endpoint de auto-refresco del dashboard (st-odo-01). Devuelve, en minúscula,
        // los dos contadores que el cliente actualiza cada 5 minutos.
        if (!int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Unauthorized();

        var profesional = await _context.Profesionales.AsNoTracking()
            .FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);
        if (profesional is null)
            return Ok(new { citasHoy = 0, citasAtendidas = 0 });

        var hoy = ColombiaClock.Today;
        var manana = hoy.AddDays(1);

        var citasHoy = await _context.Citas.AsNoTracking()
            .Where(c => c.IdProfesional == profesional.IdProfesional &&
                        c.FechaHora >= hoy && c.FechaHora < manana)
            .ToListAsync(ct);

        return Ok(new
        {
            citasHoy = citasHoy.Count,
            citasAtendidas = citasHoy.Count(c => EstadoCitaHelper.Normalize(c.Estado) == "atendida")
        });
    }

    [HttpGet]
    [Authorize(Roles = "Profesional,Administrador")]
    [Route("gestion-de-profesionales/st-odo-09-perfil-profesional")]
    public async Task<IActionResult> Stodo09PerfilProfesional(CancellationToken ct = default)
    {
        try
        {
            string? userIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(userIdStr, out int userId))
            {
                var profesional = await _context.Profesionales
                    .Include(p => p.Usuario)
                    .Include(p => p.Especialidades)
                    .ThenInclude(pe => pe.Especialidad)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);

                ViewData["LoggedProfesional"] = profesional;
                ViewData["CredencialesProfesional"] = profesional is null
                    ? new List<CredencialProfesional>()
                    : await _context.CredencialesProfesionales.AsNoTracking()
                        .Where(d => d.IdProfesional == profesional.IdProfesional)
                        .OrderByDescending(d => d.FechaSubida)
                        .ToListAsync(ct);
                ViewData["ServiciosProfesional"] = profesional is null
                    ? new List<ProfesionalServicio>()
                    : await _context.ProfesionalServicios.AsNoTracking()
                        .Include(ps => ps.Servicio)
                        .ThenInclude(s => s!.Especialidad)
                        .Where(ps => ps.IdProfesional == profesional.IdProfesional
                            && ps.Activo
                            && ps.Servicio != null
                            && ps.Servicio.Estado == "activo")
                        .OrderBy(ps => ps.Servicio!.Nombre)
                        .ToListAsync(ct);
            }

            return View("~/Views/Gestion_De_Profesionales/st-odo-09-perfil-profesional/index.cshtml");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cargando Stodo09PerfilProfesional");
            TempData["ErrorValidacion"] = MensajeErrorFallback;
            return View("~/Views/Gestion_De_Profesionales/st-odo-09-perfil-profesional/index.cshtml");
        }
    }

    [HttpPost]
    [Authorize(Roles = "Profesional")]
    [ValidateAntiForgeryToken]
    [Route("gestion-de-profesionales/perfil-profesional/actualizar")]
    public async Task<IActionResult> ActualizarPerfilProfesional(
        [FromForm] string? nombres,
        [FromForm] string? apellidos,
        [FromForm] string? telefono,
        [FromForm] string? correo,
        [FromForm] string? descripcion,
        [FromForm] string? categoria,
        CancellationToken ct = default)
    {
        if (!int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Challenge();

        var profesional = await _context.Profesionales
            .Include(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);
        if (profesional is null)
            return Forbid();

        nombres = nombres?.Trim();
        apellidos = apellidos?.Trim();
        telefono = telefono?.Trim();
        correo = correo?.Trim();
        descripcion = descripcion?.Trim();
        categoria = categoria?.Trim();

        if (string.IsNullOrWhiteSpace(nombres) || nombres.Length > 100 ||
            string.IsNullOrWhiteSpace(apellidos) || apellidos.Length > 100)
        {
            TempData["ErrorValidacion"] = "Nombres y apellidos son obligatorios.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }
        if (telefono?.Length > 30 || descripcion?.Length > 255 || categoria?.Length > 100)
        {
            TempData["ErrorValidacion"] = "Uno o más datos exceden la longitud permitida.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }
        if (!string.IsNullOrWhiteSpace(correo) &&
            (correo.Length > 150 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo)))
        {
            TempData["ErrorValidacion"] = "El correo electrónico no es válido.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        profesional.Nombres = nombres;
        profesional.Apellidos = apellidos;
        profesional.Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono;
        profesional.Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion;
        profesional.Categoria = string.IsNullOrWhiteSpace(categoria) ? null : categoria;
        if (profesional.Usuario is not null && !string.IsNullOrWhiteSpace(correo))
            profesional.Usuario.Correo = correo;

        await _context.SaveChangesAsync(ct);
        TempData["Mensaje"] = "Información profesional actualizada correctamente.";
        return RedirectToAction(nameof(Stodo09PerfilProfesional));
    }

    [HttpPost]
    [Authorize(Roles = "Profesional")]
    [ValidateAntiForgeryToken]
    [Route("gestion-de-profesionales/credenciales/subir")]
    public async Task<IActionResult> SubirCredencialProfesional(
        IFormFile? archivo,
        string? tipo,
        CancellationToken ct = default)
    {
        if (!int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Forbid();

        var profesional = await _context.Profesionales
            .Include(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.IdUsuario == userId, ct);
        if (profesional is null)
            return NotFound();

        if (archivo is null || archivo.Length is <= 0 or > 10_485_760 ||
            string.IsNullOrWhiteSpace(tipo) || !TiposCredencial.Contains(tipo) ||
            Path.GetFileName(archivo.FileName).Length > 255)
        {
            TempData["ErrorValidacion"] = "Selecciona un tipo de credencial y un archivo PDF o imagen de hasta 10 MB.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        string extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        string contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => string.Empty
        };
        if (contentType.Length == 0)
        {
            TempData["ErrorValidacion"] = "Solo se permiten archivos PDF, JPG, JPEG o PNG.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        await using var source = archivo.OpenReadStream();
        var header = new byte[8];
        int read = await source.ReadAsync(header, ct);
        bool validSignature = extension switch
        {
            ".pdf" => read >= 5 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D,
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            _ => false
        };
        if (!validSignature)
        {
            TempData["ErrorValidacion"] = "El contenido del archivo no coincide con un PDF o una imagen válida.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        source.Position = 0;
        string fileName = $"{Guid.NewGuid():N}{extension}";
        string relativePath = Path.Combine("private_uploads", "credenciales-profesionales", profesional.IdProfesional.ToString(), fileName);
        string fullPath = Path.Combine(_environment.ContentRootPath, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        try
        {
            await using (var destination = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await source.CopyToAsync(destination, ct);

            _context.CredencialesProfesionales.Add(new CredencialProfesional
            {
                IdProfesional = profesional.IdProfesional,
                SubidoPor = userId,
                Tipo = tipo,
                NombreOriginal = Path.GetFileName(archivo.FileName),
                RutaPrivada = relativePath,
                ContentType = contentType,
                TamanoBytes = archivo.Length,
                EstadoRevision = "pendiente",
                FechaSubida = ColombiaClock.Now
            });
            profesional.CredencialesAprobadas = false;
            profesional.Estado = "inactivo";
            await _context.SaveChangesAsync(ct);
            TempData["Mensaje"] = "Documento cargado. El administrador revisará tus credenciales antes de activar tu perfil.";
        }
        catch
        {
            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
            throw;
        }

        return RedirectToAction(nameof(Stodo09PerfilProfesional));
    }

    [HttpPost]
    [Authorize(Roles = "Profesional")]
    [ValidateAntiForgeryToken]
    [Route("gestion-de-profesionales/credenciales/{id:int}/eliminar")]
    public async Task<IActionResult> EliminarCredencialProfesional(int id, CancellationToken ct = default)
    {
        if (!int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Forbid();

        var documento = await _context.CredencialesProfesionales
            .Include(d => d.Profesional)
            .FirstOrDefaultAsync(d => d.IdCredencial == id, ct);
        if (documento is null)
            return NotFound();
        if (documento.Profesional?.IdUsuario != userId)
            return Forbid();
        string estadoRevision = documento.EstadoRevision?.Trim().ToLowerInvariant() ?? string.Empty;
        if (estadoRevision is not ("pendiente" or "rechazado"))
        {
            TempData["ErrorValidacion"] = "Solo puedes eliminar credenciales pendientes o rechazadas. Las aprobadas deben ser retiradas por un administrador.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        string credentialsRoot = Path.GetFullPath(
            Path.Combine(_environment.ContentRootPath, "private_uploads", "credenciales-profesionales", documento.IdProfesional.ToString())) +
            Path.DirectorySeparatorChar;
        string fullPath = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, documento.RutaPrivada));
        if (!fullPath.StartsWith(credentialsRoot, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError("La ruta privada de la credencial {IdCredencial} salió de su directorio permitido.", id);
            return BadRequest();
        }

        string? quarantinePath = null;
        try
        {
            if (System.IO.File.Exists(fullPath))
            {
                quarantinePath = $"{fullPath}.{Guid.NewGuid():N}.deleting";
                System.IO.File.Move(fullPath, quarantinePath);
            }
            else
            {
                _logger.LogWarning("No se encontró el archivo de la credencial {IdCredencial}; se eliminará su registro huérfano.", id);
            }

            _context.CredencialesProfesionales.Remove(documento);
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            if (quarantinePath is not null && System.IO.File.Exists(quarantinePath))
            {
                try
                {
                    System.IO.File.Move(quarantinePath, fullPath);
                }
                catch (IOException restoreError)
                {
                    _logger.LogError(restoreError, "No se pudo restaurar el archivo de credencial {IdCredencial} después de fallar la eliminación.", id);
                }
                catch (UnauthorizedAccessException restoreError)
                {
                    _logger.LogError(restoreError, "No se pudo restaurar el archivo de credencial {IdCredencial} después de fallar la eliminación.", id);
                }
            }

            _logger.LogError(ex, "No se pudo eliminar la credencial profesional {IdCredencial}.", id);
            TempData["ErrorValidacion"] = "No se pudo eliminar la credencial. Intenta nuevamente o contacta al administrador.";
            return RedirectToAction(nameof(Stodo09PerfilProfesional));
        }

        if (quarantinePath is not null)
        {
            try
            {
                System.IO.File.Delete(quarantinePath);
            }
            catch (IOException ex)
            {
                _logger.LogError(ex, "La credencial {IdCredencial} se retiró, pero el archivo privado en cuarentena no pudo eliminarse.", id);
                TempData["Mensaje"] = "Credencial retirada de tu perfil. El archivo interno quedó pendiente de limpieza y fue reportado al administrador.";
                return RedirectToAction(nameof(Stodo09PerfilProfesional));
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "La credencial {IdCredencial} se retiró, pero no se pudo limpiar el archivo privado en cuarentena.", id);
                TempData["Mensaje"] = "Credencial retirada de tu perfil. El archivo interno quedó pendiente de limpieza y fue reportado al administrador.";
                return RedirectToAction(nameof(Stodo09PerfilProfesional));
            }
        }

        TempData["Mensaje"] = "Credencial eliminada correctamente.";
        return RedirectToAction(nameof(Stodo09PerfilProfesional));
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Profesional")]
    [Route("gestion-de-profesionales/credenciales/{id:int}/archivo")]
    public async Task<IActionResult> DescargarCredencialProfesional(int id, CancellationToken ct = default)
    {
        var documento = await _context.CredencialesProfesionales
            .Include(d => d.Profesional)
            .FirstOrDefaultAsync(d => d.IdCredencial == id, ct);
        if (documento is null)
            return NotFound();

        if (User.IsInRole("Profesional") && !User.IsInRole("Administrador") &&
            (!int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int userId) ||
             documento.Profesional?.IdUsuario != userId))
            return Forbid();

        string credentialsRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "private_uploads", "credenciales-profesionales")) + Path.DirectorySeparatorChar;
        string fullPath = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, documento.RutaPrivada));
        if (!fullPath.StartsWith(credentialsRoot, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
            return NotFound();

        return PhysicalFile(fullPath, documento.ContentType, documento.NombreOriginal);
    }

    [HttpPost]
    [Authorize(Roles = "Administrador")]
    [ValidateAntiForgeryToken]
    [Route("gestion-de-profesionales/credenciales/{id:int}/revisar")]
    public async Task<IActionResult> RevisarCredencialProfesional(
        int id,
        string? decision,
        string? observacion,
        CancellationToken ct = default)
    {
        string estado = decision?.Trim().ToLowerInvariant() ?? string.Empty;
        if (estado is not ("aprobado" or "rechazado"))
            return BadRequest();

        var documento = await _context.CredencialesProfesionales
            .Include(d => d.Profesional)
                .ThenInclude(p => p!.Usuario)
            .FirstOrDefaultAsync(d => d.IdCredencial == id, ct);
        if (documento?.Profesional is null)
            return NotFound();

        documento.EstadoRevision = estado;
        documento.ObservacionRevision = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        documento.RevisadoPor = int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out int reviewerId)
            ? reviewerId
            : null;
        documento.FechaRevision = ColombiaClock.Now;

        var profesional = documento.Profesional;
        var credenciales = await _context.CredencialesProfesionales
            .Where(d => d.IdProfesional == profesional.IdProfesional)
            .ToListAsync(ct);
        bool tieneCredencialesPendientes = credenciales.Any(d =>
            string.Equals(d.EstadoRevision?.Trim(), "pendiente", StringComparison.OrdinalIgnoreCase));
        bool tieneCredencialesAprobadas = credenciales.Any(d =>
            string.Equals(d.EstadoRevision?.Trim(), "aprobado", StringComparison.OrdinalIgnoreCase));
        bool puedeActivarse = tieneCredencialesAprobadas && !tieneCredencialesPendientes;

        profesional.CredencialesAprobadas = puedeActivarse;
        profesional.Estado = puedeActivarse ? "activo" : "inactivo";
        if (puedeActivarse)
        {
            if (profesional.Usuario is not null)
                profesional.Usuario.Estado = "activo";

            var bloqueos = await _context.BloqueosProfesional
                .Where(b => b.IdProfesional == profesional.IdProfesional && b.Motivo == "Profesional inactivo / desactivado")
                .ToListAsync(ct);
            _context.BloqueosProfesional.RemoveRange(bloqueos);
        }

        await _context.SaveChangesAsync(ct);
        TempData["Mensaje"] = puedeActivarse
            ? estado == "aprobado"
                ? "Credencial aprobada. Hay una credencial aprobada y no quedan revisiones pendientes; el profesional puede activarse."
                : "Credencial rechazada. Se conserva otra credencial aprobada y no quedan revisiones pendientes."
            : tieneCredencialesPendientes
                ? "La credencial fue revisada, pero quedan credenciales pendientes. Aprueba o rechaza todas antes de reactivar el perfil."
                : "No hay credenciales aprobadas. El profesional debe cargar una nueva credencial y esperar su aprobación para poder reactivarse.";
        return RedirectToAction(nameof(Stadm07GestionProfesionales));
    }

    // ─── CRUD MIGRADO A LA API ──────────────────────────────────────────────
    // Las operaciones GuardarProfesional (POST/PUT) y EliminarProfesional (DELETE/PATCH)
    // fueron eliminadas en la Fase 2E porque el frontend ahora consume directamente
    // ProfesionalesApiController.cs.

    private async Task CargarDatosReportesClinicos(int page, int pageSize, string? search = null, string? profesional = null, string? mes = null, int? idProfesionalForzado = null, CancellationToken ct = default)
    {
        try
        {
            var hoy = ColombiaClock.Today;
            var ahora = ColombiaClock.Now;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var finMes = inicioMes.AddMonths(1);
            if (!string.IsNullOrWhiteSpace(mes) &&
                DateTime.TryParseExact(mes, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var filterMonth))
            {
                inicioMes = new DateTime(filterMonth.Year, filterMonth.Month, 1);
                finMes = inicioMes.AddMonths(1);
            }
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 500);

            var citasQuery = _context.Citas
                .Where(c => c.Paciente != null)
                .AsNoTracking()
                .AsQueryable();

            // A6: si viene idProfesionalForzado (rol Profesional) lo usamos directamente;
            // si no (rol Administrador), permitir filtro por nombre desde el parámetro.
            if (idProfesionalForzado.HasValue)
            {
                citasQuery = citasQuery.Where(c => c.IdProfesional == idProfesionalForzado.Value);
            }
            else if (User.IsInRole("Profesional"))
            {
                // Fallback de seguridad: si llegamos aquí sin idProfesionalForzado siendo
                // Profesional, es un escenario no esperado — filtramos por 0 (sin resultados).
                citasQuery = citasQuery.Where(c => c.IdProfesional == 0);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string searchTerm = search.Trim();
                var ignorarTildes = _context.Database.IsSqlServer();
                citasQuery = citasQuery.Where(c =>
                    (c.Paciente!.Nombres != null && (ignorarTildes ? EF.Functions.Collate(c.Paciente.Nombres, "Latin1_General_100_CI_AI") : c.Paciente.Nombres).Contains(searchTerm)) ||
                    (c.Paciente.Apellidos != null && (ignorarTildes ? EF.Functions.Collate(c.Paciente.Apellidos, "Latin1_General_100_CI_AI") : c.Paciente.Apellidos).Contains(searchTerm)) ||
                    (c.Paciente.Documento != null && c.Paciente.Documento.Contains(searchTerm))
                );
            }

            if (!string.IsNullOrWhiteSpace(profesional))
            {
                string profTerm = profesional.Trim();
                citasQuery = citasQuery.Where(c =>
                    c.Profesional != null && (
                        ((c.Profesional.Nombres ?? "") + " " + (c.Profesional.Apellidos ?? "")).Contains(profTerm) ||
                        (c.Profesional.Usuario != null && ((c.Profesional.Usuario.Nombre ?? "") + " " + (c.Profesional.Usuario.Apellidos ?? "")).Contains(profTerm))
                    )
                );
            }

            citasQuery = citasQuery.Where(c => c.FechaHora >= inicioMes && c.FechaHora < finMes);

            var totalReales = await citasQuery
                .Select(c => c.IdPaciente)
                .Distinct()
                .CountAsync(ct);

            var totalPages = (int)Math.Ceiling(totalReales / (double)pageSize);
            page = totalPages == 0 ? 1 : Math.Min(page, totalPages);

            var pagePacienteIds = await citasQuery
                .GroupBy(c => c.IdPaciente)
                .Select(g => new
                {
                    IdPaciente = g.Key,
                    UltimaFecha = g.Max(c => c.FechaHora)
                })
                .OrderByDescending(g => g.UltimaFecha)
                .ThenByDescending(g => g.IdPaciente)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(g => g.IdPaciente)
                .ToListAsync(ct);

            var citasDeLaPagina = pagePacienteIds.Count == 0
                ? new List<Cita>()
                : await citasQuery
                    .Where(c => pagePacienteIds.Contains(c.IdPaciente))
                    .Include(c => c.Paciente)
                    .Include(c => c.Profesional)
                        .ThenInclude(p => p!.Usuario)
                    .Include(c => c.Servicio)
                    .OrderBy(c => c.IdPaciente)
                    .ThenByDescending(c => c.FechaHora)
                    .ThenByDescending(c => c.IdCita)
                    .ToListAsync(ct);

            var ultimaCitaPorPaciente = citasDeLaPagina
                .GroupBy(c => c.IdPaciente)
                .ToDictionary(g => g.Key, g => g.First());
            var citasUnicasPorPaciente = pagePacienteIds
                .Where(ultimaCitaPorPaciente.ContainsKey)
                .Select(idPaciente => ultimaCitaPorPaciente[idPaciente])
                .ToList();

            // ── Cargar últimas notas clínicas por paciente (fuente real: tabla Nota_Clinica) ──
            var idsPacientes = citasUnicasPorPaciente.Select(c => c.IdPaciente).ToList();
            Dictionary<int, (string? Diagnostico, string? Procedimiento, string? ProfesionalNombre)> ultimasNotas = new();
            Dictionary<int, int> citasPorPaciente = new();
            Dictionary<int, DateTime> proximasCitasPorPaciente = new();

            if (idsPacientes.Count > 0)
            {
                citasPorPaciente = await citasQuery
                    .Where(c => idsPacientes.Contains(c.IdPaciente))
                    .GroupBy(c => c.IdPaciente)
                    .Select(g => new { IdPaciente = g.Key, Total = g.Count() })
                    .ToDictionaryAsync(g => g.IdPaciente, g => g.Total, ct);

                var citasFuturasQuery = _context.Citas
                    .AsNoTracking()
                    .Where(c => idsPacientes.Contains(c.IdPaciente)
                        && c.FechaHora >= ahora
                        && (c.Estado == null || !new[] { "cancelada", "cancelado" }.Contains(c.Estado.ToLower()))
                        && (c.EstadoCita == null || !new[] { "cancelada", "cancelado" }.Contains(c.EstadoCita.NombreEstado.ToLower())));
                if (idProfesionalForzado.HasValue)
                    citasFuturasQuery = citasFuturasQuery.Where(c => c.IdProfesional == idProfesionalForzado.Value);
                else if (!string.IsNullOrWhiteSpace(profesional))
                {
                    string profesionalFiltro = profesional.Trim();
                    citasFuturasQuery = citasFuturasQuery.Where(c =>
                        c.Profesional != null &&
                        (((c.Profesional.Nombres ?? "") + " " + (c.Profesional.Apellidos ?? "")).Contains(profesionalFiltro) ||
                         (c.Profesional.Usuario != null &&
                          ((c.Profesional.Usuario.Nombre ?? "") + " " + (c.Profesional.Usuario.Apellidos ?? "")).Contains(profesionalFiltro))));
                }

                var citasFuturas = await citasFuturasQuery
                    .GroupBy(c => c.IdPaciente)
                    .Select(g => new { IdPaciente = g.Key, FechaHora = g.Min(c => c.FechaHora) })
                    .ToDictionaryAsync(g => g.IdPaciente, g => g.FechaHora, ct);
                proximasCitasPorPaciente = citasFuturas;

                IQueryable<NotaClinica> notasClinicasQuery = _context.NotasClinicas
                    .AsNoTracking()
                    .Where(n => idsPacientes.Contains(n.HistoriaClinica!.IdPaciente) &&
                                n.Fecha >= inicioMes &&
                                n.Fecha < finMes &&
                                n.Estado != "Preparación");
                if (idProfesionalForzado.HasValue)
                    notasClinicasQuery = notasClinicasQuery.Where(n => n.IdProfesional == idProfesionalForzado.Value);

                var notasQuery = await notasClinicasQuery
                    .Include(n => n.HistoriaClinica)
                    .Include(n => n.Profesional)
                        .ThenInclude(p => p!.Usuario)
                    .OrderByDescending(n => n.Fecha)
                    .ThenByDescending(n => n.IdNota)
                    .ToListAsync(ct);

                ultimasNotas = notasQuery
                    .Where(n => n.HistoriaClinica != null)
                    .GroupBy(n => n.HistoriaClinica!.IdPaciente)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                        {
                            var nota = g.First();
                            var profesionalNota = nota.Profesional;
                            var profesionalNombre = profesionalNota == null
                                ? null
                                : profesionalNota.Usuario != null
                                    ? $"{profesionalNota.Usuario.Nombre} {profesionalNota.Usuario.Apellidos}".Trim()
                                    : $"{profesionalNota.Nombres} {profesionalNota.Apellidos}".Trim();

                            return (nota.Diagnostico, nota.Procedimiento, ProfesionalNombre: profesionalNombre);
                        }
                    );
            }

            var pagedCitas = new PagedResult<Cita>
            {
                    Page = page,
                    PageSize = pageSize,
                    TotalCount = totalReales,
                    Items = citasUnicasPorPaciente
            };

            var profesionalesOptions = idProfesionalForzado.HasValue
                ? new List<string>()
                : await _context.Profesionales
                    .Where(p => p.Estado == "activo")
                    .Select(p => (p.Nombres ?? "") + " " + (p.Apellidos ?? ""))
                    .Select(n => n.Trim())
                    .Where(n => n.Length > 0)
                    .Distinct()
                    .OrderBy(name => name)
                    .ToListAsync(ct);

            var reportes = pagedCitas.Items.Select(cita =>
            {
                var nacimiento = cita.Paciente?.FechaNacimiento;
                int edad = nacimiento.HasValue
                    ? hoy.Year - nacimiento.Value.Year - (hoy < nacimiento.Value.AddYears(hoy.Year - nacimiento.Value.Year) ? 1 : 0)
                    : 0;

                ultimasNotas.TryGetValue(cita.IdPaciente, out var nota);
                citasPorPaciente.TryGetValue(cita.IdPaciente, out var totalCitasPaciente);
                proximasCitasPorPaciente.TryGetValue(cita.IdPaciente, out var proximaCita);

                var profesionalCitaNombre = cita.Profesional is null
                    ? null
                    : !string.IsNullOrWhiteSpace(cita.Profesional.Usuario?.Nombre) || !string.IsNullOrWhiteSpace(cita.Profesional.Usuario?.Apellidos)
                        ? $"{cita.Profesional.Usuario?.Nombre} {cita.Profesional.Usuario?.Apellidos}".Trim()
                        : $"{cita.Profesional.Nombres} {cita.Profesional.Apellidos}".Trim();

                string diagnostico = !string.IsNullOrWhiteSpace(nota.Diagnostico)
                    ? nota.Diagnostico!
                    : "Sin diagnóstico registrado";

                string procedimiento = !string.IsNullOrWhiteSpace(nota.Procedimiento)
                    ? nota.Procedimiento!
                    : !string.IsNullOrWhiteSpace(cita.Servicio?.Nombre)
                        ? cita.Servicio.Nombre
                        : !string.IsNullOrWhiteSpace(cita.MotivoConsulta)
                            ? cita.MotivoConsulta.Trim()
                            : "—";

                string? alerta = !string.IsNullOrWhiteSpace(cita.Notas)
                    ? cita.Notas.Trim()
                    : !string.IsNullOrWhiteSpace(cita.MotivoConsulta)
                        ? $"Motivo de consulta: {cita.MotivoConsulta.Trim()}"
                        : null;

                return new ReporteClinicoViewModel
                {
                    Id = cita.IdCita,
                    NombrePaciente = $"{cita.Paciente?.Nombres} {cita.Paciente?.Apellidos}".Trim(),
                    Documento = cita.Paciente?.Documento ?? string.Empty,
                    Edad = edad,
                    UltimaConsulta = cita.FechaHora,
                    Diagnostico = diagnostico,
                    Procedimiento = procedimiento,
                    ProfesionalNombre = !string.IsNullOrWhiteSpace(nota.ProfesionalNombre)
                        ? nota.ProfesionalNombre!
                        : !string.IsNullOrWhiteSpace(profesionalCitaNombre)
                            ? profesionalCitaNombre
                            : "Sin profesional",
                    ProximaCita = proximaCita == default ? null : proximaCita,
                    Alerta = alerta,
                    Avatar = string.Concat((cita.Paciente?.Nombres ?? "P").Take(2).Select(ch => char.ToUpperInvariant(ch))),
                    Color = totalCitasPaciente % 2 == 0 ? "green" : "blue"
                };
            }).ToList();

            var pagedReportes = new PagedResult<ReporteClinicoViewModel>
            {
                Page = pagedCitas.Page,
                PageSize = pagedCitas.PageSize,
                TotalCount = pagedCitas.TotalCount,
                Items = reportes
            };

            ViewData["ReportesClinicos"] = reportes;
            ViewData["ReportesClinicosPage"] = pagedReportes;
            ViewData["ProfesionalesReportes"] = profesionalesOptions;
            ViewData["TotalPacientesReportes"] = totalReales;

            var consultasQuery = citasQuery;
            int totalCitasMes = await consultasQuery.CountAsync(ct);
            ViewData["ConsultasMes"] = totalCitasMes;

            // Tasa de asistencia = citas atendidas sobre el total mensual.
            int citasAtendidasMes = await consultasQuery.CountAsync(
                c => c.FechaHora >= inicioMes && c.FechaHora < finMes
                  && (
                      (c.Estado != null && new[] { "atendida", "completada", "realizada", "finalizada" }.Contains(c.Estado.ToLower()))
                      || (c.EstadoCita != null && new[] { "atendida", "completada", "realizada", "finalizada" }.Contains(c.EstadoCita.NombreEstado.ToLower()))
                  ), ct);
            int tasaAsistencia = totalCitasMes > 0
                ? (int)Math.Round(citasAtendidasMes * 100.0 / totalCitasMes, 0)
                : 0;
            ViewData["TasaAsistencia"] = tasaAsistencia;
            ViewData["SatisfaccionPromedio"] = tasaAsistencia; // backward compat

            ViewData["SearchFilter"] = search;
            ViewData["ProfesionalFilter"] = profesional;
            ViewData["MesFilter"] = mes;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("CargarDatosReportesClinicos cancelado");
            InicializarViewDataReportesVacios();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error general en CargarDatosReportesClinicos. Se devuelven datos vacios.");
            InicializarViewDataReportesVacios();
            TempData["ErrorValidacion"] = MensajeErrorFallback;
        }
    }

    private void InicializarViewDataReportesVacios()
    {
        ViewData["ReportesClinicos"] = new List<ReporteClinicoViewModel>();
        ViewData["ReportesClinicosPage"] = PagedResult<ReporteClinicoViewModel>.Empty(1, 10);
        ViewData["ProfesionalesReportes"] = new List<string>();
        ViewData["TotalPacientesReportes"] = 0;
        ViewData["ConsultasMes"] = 0;
        ViewData["TasaAsistencia"] = 0;
        ViewData["SatisfaccionPromedio"] = 0; // backward compat
        ViewData["SearchFilter"] = string.Empty;
        ViewData["ProfesionalFilter"] = string.Empty;
        ViewData["MesFilter"] = string.Empty;
    }

    private async Task CargarDatosProfesionales(string returnUrl, PaginationQuery? query = null, CancellationToken ct = default)
    {
        try
        {
            var pagination = query ?? new PaginationQuery();
            var resultado = await _profesionalService.ObtenerVistaMVCAsync(pagination, ct);

            ViewData["StatTotal"] = resultado.Stats.StatTotal;
            ViewData["StatActivos"] = resultado.Stats.StatActivos;
            ViewData["StatVacaciones"] = resultado.Stats.StatVacaciones;
            ViewData["StatInactivos"] = resultado.Stats.StatInactivos;
            ViewData["Profesionales"] = resultado.Items;
            ViewData["ProfesionalesPage"] = resultado.Paginacion;
            ViewData["PaginationQuery"] = pagination;
            ViewData["SearchFilter"] = pagination.Search ?? string.Empty;
            ViewData["EspecialidadFilter"] = pagination.Profesional ?? string.Empty;
            ViewData["EstadoFilter"] = pagination.Estado ?? string.Empty;
            ViewData["Especialidades"] = await _context.Especialidades.AsNoTracking().OrderBy(e => e.Nombre).ToListAsync(ct);
            ViewData["ReturnUrl"] = returnUrl;

            ViewData["EditingProfesional"] = null;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("CargarDatosProfesionales cancelado");
            InicializarViewDataProfesionalesVacio(returnUrl);
        }
        catch (SqlException sqlex)
        {
            _logger.LogError(sqlex, "SqlException en CargarDatosProfesionales. Number={Number}", sqlex.Number);
            InicializarViewDataProfesionalesVacio(returnUrl);
            TempData["ErrorValidacion"] = MensajeErrorFallback;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error general en CargarDatosProfesionales. Se devuelven listas vacias.");
            InicializarViewDataProfesionalesVacio(returnUrl);
        }
    }

    private void InicializarViewDataProfesionalesVacio(string returnUrl)
    {
        ViewData["StatTotal"] = 0;
        ViewData["StatActivos"] = 0;
        ViewData["StatVacaciones"] = 0;
        ViewData["StatInactivos"] = 0;
        ViewData["Profesionales"] = new List<Profesional>();
        ViewData["ProfesionalesPage"] = PagedResult<Profesional>.Empty(1, 10);
        ViewData["PaginationQuery"] = new PaginationQuery();
        ViewData["SearchFilter"] = string.Empty;
        ViewData["EspecialidadFilter"] = string.Empty;
        ViewData["EstadoFilter"] = string.Empty;
        ViewData["Especialidades"] = new List<Especialidad>();
        ViewData["ReturnUrl"] = returnUrl;
        ViewData["EditingProfesional"] = null;
    }

    private static bool EsViolacionIndiceUnico(DbUpdateException dbex, out string? indiceAfectado)
    {
        indiceAfectado = null;
        var sqlEx = dbex.InnerException as SqlException ?? dbex.InnerException?.InnerException as SqlException;
        if (sqlEx == null) return false;
        if (sqlEx.Number is 2601 or 2627)
        {
            indiceAfectado = sqlEx.Message;
            return true;
        }
        return false;
    }

    private string BuildReturnUrl()
    {
        var queryString = HttpContext.Request.QueryString;
        return HttpContext.Request.Path + queryString;
    }

    private static bool EsViolacionIntegridadReferencial(DbUpdateException dbex)
    {
        var sqlEx = dbex.InnerException as SqlException ?? dbex.InnerException?.InnerException as SqlException;
        if (sqlEx == null) return false;
        return sqlEx.Number is 547 or 515;
    }
}
