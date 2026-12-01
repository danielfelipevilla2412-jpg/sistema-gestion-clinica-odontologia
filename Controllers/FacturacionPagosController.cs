    using System.Security.Claims;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;
    using SmileTrack_MVC.Data;
    using SmileTrack_MVC.Models.Entities;
    using SmileTrack_MVC.Models.ViewModels;

    namespace SmileTrack_MVC.Controllers; 

    public class FacturacionPagosController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ILogger<FacturacionPagosController> _logger;


        public FacturacionPagosController(AppDbContext context, ILogger<FacturacionPagosController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        [Authorize(Roles = "Administrador,Recepcionista")]
        [Route("facturacion-y-pagos/st-adm-12-facturacion")]
        public async Task<IActionResult> Stadm12Facturacion()
        {
            var facturasDb = await _context.Facturas
                .AsNoTracking()
                .Include(f => f.Paciente)
                .Include(f => f.Detalles)
                .Include(f => f.Pagos)
                .OrderByDescending(f => f.FechaFactura)
                .ToListAsync();

            var pacientes = await _context.Pacientes.Where(p => p.Estado == "activo").OrderBy(p => p.Nombres).ToListAsync();
            var servicios = await _context.Servicios.Where(s => s.Estado == "activo").OrderBy(s => s.Nombre).ToListAsync();
            ViewData["Pacientes"] = pacientes;
            ViewData["Servicios"] = servicios;

            string[] colores = new[] { "blue", "green", "purple", "orange", "red" };
            var facturas = facturasDb.Select((f, idx) => new
            {
                id = f.IdFactura,
                number = f.NumeroFactura,
                patient = f.Paciente != null ? $"{f.Paciente.Nombres} {f.Paciente.Apellidos}" : "Paciente",
                doc = f.Paciente != null ? f.Paciente.Documento : "N/A",
                date = f.FechaFactura.ToString("yyyy-MM-dd"),
                subtotal = f.Subtotal,
                discount = f.Descuento,
                total = f.Total,
                paid = f.MontoPagado,
                pending = f.SaldoPendiente,
                fechaPago = f.FechaPago,
                status = f.Estado,
                service = string.Join(", ", f.Detalles.Select(d => d.Descripcion)),
                avatar = f.Paciente != null ? $"{f.Paciente.Nombres.FirstOrDefault()}{f.Paciente.Apellidos.FirstOrDefault()}".ToUpper() : "PA",
                color = colores[idx % colores.Length],
                history = f.Pagos.Select(p => new { date = p.FechaUtc.ToString("yyyy-MM-dd"), type = "pago" }).ToList()
            }).ToList();

            ViewData["FacturasJson"] = System.Text.Json.JsonSerializer.Serialize(facturas);
            return View("~/Views/Facturacion_Y_Pagos/st-adm-12-facturacion/gestionfacturacion.cshtml", facturas);
        }

        [HttpGet]
        [Authorize(Roles = "Recepcionista")]
        [Route("facturacion-y-pagos/st-rec-04-generar-factura")]
        public async Task<IActionResult> Strec04GenerarFactura()
        {
            var pacientes = await _context.Pacientes
                .AsNoTracking()
                .Where(p => p.Estado == "activo")
                .OrderBy(p => p.Nombres)
                .ThenBy(p => p.Apellidos)
                .Select(p => new Paciente
                {
                    IdPaciente = p.IdPaciente,
                    TipoDocumento = p.TipoDocumento,
                    Documento = p.Documento,
                    Nombres = p.Nombres,
                    Apellidos = p.Apellidos
                })
                .ToListAsync();
            var servicios = await _context.Servicios
                .AsNoTracking()
                .Where(s => s.Estado == "activo")
                .OrderBy(s => s.Nombre)
                .Select(s => new Servicio
                {
                    IdServicio = s.IdServicio,
                    Nombre = s.Nombre,
                    Descripcion = s.Descripcion,
                    Precio = s.Precio
                })
                .ToListAsync();
            var profesionales = await _context.Profesionales
                .AsNoTracking()
                .Where(p => p.Estado == "activo")
                .OrderBy(p => p.Nombres)
                .ThenBy(p => p.Apellidos)
                .Select(p => new Profesional
                {
                    IdProfesional = p.IdProfesional,
                    Nombres = p.Nombres,
                    Apellidos = p.Apellidos
                })
                .ToListAsync();

            ViewData["Pacientes"] = pacientes;
            ViewData["Servicios"] = servicios;
            ViewData["Profesionales"] = profesionales;
            return View("~/Views/Facturacion_Y_Pagos/st-rec-04-generar-factura/index.cshtml");
        }
    } 
