using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Helpers;
using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Models.Entities;

namespace SmileTrack_MVC.Services.Facturacion;

public sealed class FacturacionService : IFacturacionService
{
    private readonly AppDbContext _db;
    private readonly IFacturacionQueryService _queries;

    public FacturacionService(AppDbContext db)
        : this(db, new FacturacionQueryService(db))
    {
    }

    public FacturacionService(AppDbContext db, IFacturacionQueryService queries)
    {
        _db = db;
        _queries = queries;
    }

    public Task<IReadOnlyList<FacturaListItemDto>> ListarAsync(
        string? buscar,
        string? estado,
        DateTime? desde,
        DateTime? hasta,
        CancellationToken ct) =>
        _queries.ListarAsync(buscar, estado, desde, hasta, null, null, ct);

    public Task<IReadOnlyList<FacturaListItemDto>> ListarAsync(
        string? buscar,
        string? estado,
        DateTime? desde,
        DateTime? hasta,
        int? idCita,
        int? idProfesional,
        CancellationToken ct) =>
        _queries.ListarAsync(buscar, estado, desde, hasta, idCita, idProfesional, ct);

    public Task<IReadOnlyList<FacturaListItemDto>> ListarPorPacienteAsync(int idPaciente, CancellationToken ct) =>
        _queries.ListarPorPacienteAsync(idPaciente, ct);

    public Task<FacturaDto?> ObtenerAsync(int id, CancellationToken ct) =>
        _queries.ObtenerAsync(id, ct);

    public Task<FacturaDto?> ObtenerPorPacienteAsync(int id, int idPaciente, CancellationToken ct) =>
        _queries.ObtenerPorPacienteAsync(id, idPaciente, ct);

    public async Task<FacturaDto> CrearDesdeCitaAsync(int idCita, int idUsuario, CancellationToken ct)
    {
        var cita = await _db.Citas
            .Include(x => x.Servicio)
            .Include(x => x.EstadoCita)
            .FirstOrDefaultAsync(x => x.IdCita == idCita, ct)
            ?? throw new InvalidOperationException("No se encontró la cita indicada.");

        if (EstadoCitaHelper.Normalize(cita.EstadoCita?.NombreEstado ?? cita.Estado) != "atendida")
            throw new InvalidOperationException("Solo se pueden facturar citas atendidas o completadas.");

        if (cita.Servicio is null || !cita.IdServicio.HasValue)
            throw new InvalidOperationException("La cita no tiene un servicio con precio asociado.");

        var facturaActivaExiste = await _db.Facturas.AnyAsync(
            x => x.IdCita == idCita && x.Estado.ToLower() != "anulada",
            ct);
        if (facturaActivaExiste)
            throw new InvalidOperationException("La cita ya tiene una factura activa.");

        var precio = cita.Servicio.Precio;
        var factura = new Factura
        {
            NumeroFactura = await NuevoNumeroAsync(ct),
            FechaFactura = ColombiaClock.Now,
            Subtotal = precio,
            Total = precio,
            Estado = "pendiente",
            IdPaciente = cita.IdPaciente,
            IdCita = cita.IdCita,
            IdProfesional = cita.IdProfesional,
            GeneradaPor = idUsuario,
            Detalles =
            [
                new DetalleFactura
                {
                    IdServicio = cita.IdServicio,
                    Descripcion = cita.Servicio.Nombre,
                    Cantidad = 1,
                    PrecioUnitario = precio,
                    SubtotalLinea = precio
                }
            ]
        };

        _db.Facturas.Add(factura);
        AgregarNotificacion(
            factura.IdPaciente,
            factura.IdCita,
            "Factura creada",
            $"Se creó la factura {factura.NumeroFactura} por {FormatoMonto(factura.Total)}.");
        await _db.SaveChangesAsync(ct);
        AgregarAuditoria(idUsuario, factura.IdFactura, "INSERT", null, $"Factura {factura.NumeroFactura} creada desde la cita {idCita}.");
        await _db.SaveChangesAsync(ct);
        return (await ObtenerAsync(factura.IdFactura, ct))!;
    }

    public async Task<FacturaDto> CrearAsync(CrearFacturaRequest request, int idUsuario, CancellationToken ct)
    {
        await ValidarPaciente(request.IdPaciente, ct);
        if (request.IdProfesional.HasValue && !await _db.Profesionales.AnyAsync(p => p.IdProfesional == request.IdProfesional.Value && p.Estado == "activo", ct))
            throw new InvalidOperationException("El profesional seleccionado no es válido.");
        ValidarDetalles(request.Detalles);
        var detalles = request.Detalles.Select(d => new DetalleFactura { IdServicio = d.IdServicio, Descripcion = d.Descripcion.Trim(), Cantidad = d.Cantidad, PrecioUnitario = d.PrecioUnitario, Descuento = d.Descuento, SubtotalLinea = d.Cantidad * (d.PrecioUnitario - d.Descuento) }).ToList();
        var subtotal = detalles.Sum(x => x.Cantidad * x.PrecioUnitario);
        var descuento = detalles.Sum(x => x.Cantidad * x.Descuento);
        var total = detalles.Sum(x => x.SubtotalLinea);
        var f = new Factura { NumeroFactura = await NuevoNumeroAsync(ct), FechaFactura = ColombiaClock.Now, Subtotal = subtotal, Descuento = descuento, Total = total, Estado = "pendiente", IdPaciente = request.IdPaciente, IdCita = request.IdCita, IdProfesional = request.IdProfesional, Notas = Clean(request.Notas), GeneradaPor = idUsuario, MontoPagado = 0, Detalles = detalles };
        _db.Facturas.Add(f);
        AgregarNotificacion(f.IdPaciente, f.IdCita, "Factura creada", $"Se creó la factura {f.NumeroFactura} por {FormatoMonto(f.Total)}.");
        await _db.SaveChangesAsync(ct);
        AgregarAuditoria(idUsuario, f.IdFactura, "INSERT", null, $"Factura {f.NumeroFactura} creada.");
        await _db.SaveChangesAsync(ct);
        return (await ObtenerAsync(f.IdFactura, ct))!;
    }

    public async Task<FacturaDto> CrearConPagoAsync(CrearFacturaConPagoRequest request, int idUsuario, CancellationToken ct)
    {
        if (!string.Equals(request.MetodoPago?.Trim(), "efectivo", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Este método requiere una pasarela de pago configurada. Por ahora solo se pueden registrar pagos en efectivo.");

        ValidarDetalles(request.Detalles);

        var subtotal = request.Detalles.Sum(d => d.Cantidad * d.PrecioUnitario);
        var descuento = request.Detalles.Sum(d => d.Cantidad * d.Descuento);
        var total = subtotal - descuento;
        if (request.MontoPagado <= 0)
            throw new InvalidOperationException("El monto del abono debe ser mayor que cero.");
        if (request.MontoPagado > total)
            throw new InvalidOperationException(
                $"El monto del abono ({FormatoMonto(request.MontoPagado)}) supera el saldo pendiente ({FormatoMonto(total)}). Ajusta el valor e inténtalo de nuevo.");

        var fechaPago = ColombiaClock.Now;
        var referenciaPago = $"CAJ-{Guid.NewGuid():N}"[..36];
        var facturaId = await ExecuteInTransactionAsync(async () =>
        {
            var facturaExistenteId = await _db.PagosFacturas
                .AsNoTracking()
                .Where(p => p.Referencia == referenciaPago)
                .Select(p => p.IdFactura)
                .SingleOrDefaultAsync(ct);
            if (facturaExistenteId != 0)
                return facturaExistenteId;

            await ValidarPaciente(request.IdPaciente, ct);
            if (request.IdProfesional.HasValue &&
                !await _db.Profesionales.AnyAsync(
                    p => p.IdProfesional == request.IdProfesional.Value && p.Estado == "activo",
                    ct))
            {
                throw new InvalidOperationException("El profesional seleccionado no es válido.");
            }

            var detalles = request.Detalles.Select(d => new DetalleFactura
            {
                IdServicio = d.IdServicio,
                Descripcion = d.Descripcion.Trim(),
                Cantidad = d.Cantidad,
                PrecioUnitario = d.PrecioUnitario,
                Descuento = d.Descuento,
                SubtotalLinea = d.Cantidad * (d.PrecioUnitario - d.Descuento)
            }).ToList();
            var invoice = new Factura
            {
                NumeroFactura = await NuevoNumeroAsync(ct),
                FechaFactura = fechaPago,
                Subtotal = subtotal,
                Descuento = descuento,
                Total = total,
                Estado = request.MontoPagado == total ? "pagada" : "parcial",
                IdPaciente = request.IdPaciente,
                IdCita = request.IdCita,
                IdProfesional = request.IdProfesional,
                Notas = Clean(request.Notas),
                GeneradaPor = idUsuario,
                MontoPagado = request.MontoPagado,
                FechaPago = fechaPago,
                Detalles = detalles
            };
            invoice.Pagos.Add(new PagoFactura
            {
                Monto = request.MontoPagado,
                MetodoPago = "efectivo",
                Estado = "aprobado",
                Referencia = referenciaPago,
                RegistradoPor = idUsuario,
                FechaUtc = DateTime.UtcNow
            });

            _db.Facturas.Add(invoice);
            AgregarNotificacion(invoice.IdPaciente, invoice.IdCita, "Pago registrado", $"Se registró un pago de {FormatoMonto(request.MontoPagado)} para la factura {invoice.NumeroFactura}.");
            await _db.SaveChangesAsync(ct);
            AgregarAuditoria(idUsuario, invoice.IdFactura, "INSERT", null, $"Factura {invoice.NumeroFactura} y pago inicial creados.");
            await _db.SaveChangesAsync(ct);
            return invoice.IdFactura;
        }, ct);

        return (await ObtenerAsync(facturaId, ct))!;
    }

    public async Task<FacturaDto?> ActualizarAsync(int id, ActualizarFacturaRequest request, int idUsuario, CancellationToken ct)
    {
        await ValidarPaciente(request.IdPaciente, ct); ValidarDetalles(request.Detalles);
        var f = await _db.Facturas.Include(x => x.Detalles).FirstOrDefaultAsync(x => x.IdFactura == id, ct);
        if (f == null) return null;
        if (f.Estado is "pagada" or "anulada") throw new InvalidOperationException("Solo se pueden editar facturas pendientes o parciales.");
        var detalles = request.Detalles.Select(d => new DetalleFactura { IdFactura = id, IdServicio = d.IdServicio, Descripcion = d.Descripcion.Trim(), Cantidad = d.Cantidad, PrecioUnitario = d.PrecioUnitario, Descuento = d.Descuento, SubtotalLinea = d.Cantidad * (d.PrecioUnitario - d.Descuento) }).ToList();
        _db.DetallesFactura.RemoveRange(f.Detalles); f.Detalles = detalles; f.IdPaciente = request.IdPaciente; f.Notas = Clean(request.Notas); f.Subtotal = detalles.Sum(x => x.Cantidad * x.PrecioUnitario); f.Descuento = detalles.Sum(x => x.Cantidad * x.Descuento); f.Total = detalles.Sum(x => x.SubtotalLinea);
        if (f.MontoPagado > f.Total) throw new InvalidOperationException("El nuevo total no puede ser menor que lo ya pagado.");
        f.Estado = f.MontoPagado == 0 ? "pendiente" : f.MontoPagado >= f.Total ? "pagada" : "parcial";
        AgregarAuditoria(idUsuario, f.IdFactura, "UPDATE", null, $"Factura {f.NumeroFactura} actualizada.");
        await _db.SaveChangesAsync(ct); return await ObtenerAsync(id, ct);
    }

    public async Task<bool> EliminarAsync(int id, int idUsuario, CancellationToken ct)
    {
        var f = await _db.Facturas.Include(x => x.Detalles).FirstOrDefaultAsync(x => x.IdFactura == id, ct);
        if (f == null) return false;
        if (f.MontoPagado > 0 || f.Estado != "pendiente") throw new InvalidOperationException("Solo se pueden eliminar facturas pendientes sin pagos.");
        AgregarAuditoria(idUsuario, f.IdFactura, "DELETE", f.NumeroFactura, $"Factura {f.NumeroFactura} eliminada.");
        _db.Facturas.Remove(f); await _db.SaveChangesAsync(ct); return true;
    }

    public Task<IReadOnlyList<PagoDto>?> ListarPagosAsync(int id, CancellationToken ct) =>
        _queries.ListarPagosAsync(id, ct);

    public async Task<FacturaDto?> RegistrarPagoAsync(int id, RegistrarPagoRequest request, int idUsuario, CancellationToken ct)
    {
        var metodoPago = request.MetodoPago?.Trim().ToLowerInvariant();
        if (metodoPago is not ("efectivo" or "tarjeta" or "transferencia"))
            throw new InvalidOperationException("Este método requiere una pasarela de pago configurada. Usa efectivo, tarjeta o transferencia.");
        if (request.MontoPagado <= 0 || decimal.Round(request.MontoPagado, 2) != request.MontoPagado)
            throw new InvalidOperationException("El abono debe ser positivo y tener máximo dos decimales.");

        var estadoPago = request.EstadoRegistro switch
        {
            EstadoPago.Aprobado => "aprobado",
            EstadoPago.Pendiente => "pendiente",
            EstadoPago.Rechazado => "rechazado",
            _ => throw new InvalidOperationException("Estado de pago inválido.")
        };

        var referenciaPago = Clean(request.Referencia) ?? $"CAJ-{Guid.NewGuid():N}"[..36];
        var facturaId = await ExecuteInTransactionAsync<int?>(async () =>
        {
            var pagoExistente = await _db.PagosFacturas
                .AsNoTracking()
                .Where(p => p.Referencia == referenciaPago)
                .Select(p => new { p.IdFactura, p.Monto, p.MetodoPago, p.Estado })
                .SingleOrDefaultAsync(ct);
            if (pagoExistente is not null)
            {
                if (pagoExistente.IdFactura != id ||
                    pagoExistente.Monto != request.MontoPagado || pagoExistente.Estado != estadoPago ||
                    !string.Equals(pagoExistente.MetodoPago, metodoPago, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("La referencia del pago ya fue utilizada para otra operación.");
                }

                return id;
            }

            var f = await _db.Facturas.FirstOrDefaultAsync(x => x.IdFactura == id, ct);
            if (f == null) return null;
            if (f.Estado == "anulada") throw new InvalidOperationException("No se puede pagar una factura anulada.");
            if (f.Estado == "pagada") throw new InvalidOperationException("La factura ya está pagada.");
            var saldoPendiente = f.SaldoPendiente;
            if (request.MontoPagado > saldoPendiente)
                throw new InvalidOperationException(
                    $"El abono ingresado ({FormatoMonto(request.MontoPagado)}) supera el saldo pendiente ({FormatoMonto(saldoPendiente)}). Ajusta el valor e inténtalo de nuevo.");

            var pago = new PagoFactura
            {
                IdFactura = id,
                Monto = request.MontoPagado,
                FechaUtc = DateTime.UtcNow,
                Estado = estadoPago,
                MetodoPago = metodoPago,
                Referencia = referenciaPago,
                RegistradoPor = idUsuario,
                Observaciones = Clean(request.Observaciones)
            };
            _db.PagosFacturas.Add(pago);
            if (request.EstadoRegistro == EstadoPago.Aprobado)
            {
                f.MontoPagado += request.MontoPagado;
                f.FechaPago = pago.FechaUtc.ToLocalTime();
                f.Estado = (f.SaldoPendiente == 0 ? EstadoFactura.Pagada : EstadoFactura.Parcial)
                    .ToString().ToLowerInvariant();
            }
            string tituloNotificacion = estadoPago switch
            {
                "aprobado" => "Abono registrado",
                "pendiente" => "Abono pendiente de verificación",
                _ => "Pago rechazado"
            };
            AgregarNotificacion(
                f.IdPaciente,
                f.IdCita,
                tituloNotificacion,
                $"El pago de {FormatoMonto(request.MontoPagado)} para la factura {f.NumeroFactura} quedó {estadoPago}.");
            AgregarAuditoria(idUsuario, f.IdFactura, "UPDATE", null, $"Pago de {FormatoMonto(request.MontoPagado)} registrado con estado {estadoPago} para la factura {f.NumeroFactura}.");
            await _db.SaveChangesAsync(ct);
            return id;
        }, ct);

        return facturaId.HasValue ? await ObtenerAsync(facturaId.Value, ct) : null;
    }

    public async Task<bool> ResolverPagoAsync(int id, int pagoId, EstadoPago resultado, int usuario, CancellationToken ct)
    {
        if (resultado is not (EstadoPago.Aprobado or EstadoPago.Rechazado))
            throw new InvalidOperationException("Selecciona aprobación o rechazo.");

        return await ExecuteInTransactionAsync(async () =>
        {
            var pago = await _db.PagosFacturas.Include(p => p.Factura)
                .SingleOrDefaultAsync(p => p.IdFactura == id && p.IdPago == pagoId, ct);
            if (pago?.Factura is not { } factura) return false;

            var estado = resultado == EstadoPago.Aprobado ? "aprobado" : "rechazado";
            if (pago.Estado == estado) return true;
            if (pago.Estado != "pendiente")
                throw new InvalidOperationException("La operación ya tiene un resultado definitivo.");

            if (resultado == EstadoPago.Aprobado)
            {
                if (factura.Estado == "anulada" || pago.Monto <= 0 || pago.Monto > factura.SaldoPendiente)
                    throw new InvalidOperationException("La factura ya no admite este abono.");
                factura.MontoPagado += pago.Monto;
                factura.FechaPago = ColombiaClock.Now;
                factura.Estado = factura.SaldoPendiente == 0 ? "pagada" : "parcial";
            }

            pago.Estado = estado;
            string tituloNotificacion = resultado == EstadoPago.Aprobado
                ? "Abono confirmado"
                : "Pago rechazado";
            AgregarNotificacion(
                factura.IdPaciente,
                factura.IdCita,
                tituloNotificacion,
                $"El pago de {FormatoMonto(pago.Monto)} para la factura {factura.NumeroFactura} quedó {estado}.");
            AgregarAuditoria(usuario, id, "UPDATE", "pendiente", $"Pago {pago.Referencia} resuelto como {estado}.");
            await _db.SaveChangesAsync(ct);
            return true;
        }, ct);
    }

    public async Task<FacturaDto?> AnularAsync(int id, AnularFacturaRequest? request, int idUsuario, CancellationToken ct)
    {
        var f = await _db.Facturas.FirstOrDefaultAsync(x => x.IdFactura == id, ct); if (f == null) return null;
        if (f.Estado == "anulada") throw new InvalidOperationException("La factura ya está anulada.");
        var estadoAnterior = f.Estado;
        f.Estado = "anulada"; if (!string.IsNullOrWhiteSpace(request?.Motivo)) f.Notas = $"{f.Notas} | Anulada: {request.Motivo.Trim()}".Trim(' ', '|');
        AgregarAuditoria(idUsuario, f.IdFactura, "UPDATE", estadoAnterior, $"Factura {f.NumeroFactura} anulada.");
        await _db.SaveChangesAsync(ct); return await ObtenerAsync(id, ct);
    }

    private async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        if (!_db.Database.IsRelational())
            return await operation();

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            try
            {
                var result = await operation();
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }

                throw;
            }
        });
    }

    private async Task ValidarPaciente(int id, CancellationToken ct) { if (!await _db.Pacientes.AnyAsync(x => x.IdPaciente == id && x.Estado == "activo", ct)) throw new InvalidOperationException("El paciente seleccionado no es válido."); }
    private static void ValidarDetalles(IEnumerable<FacturaDetalleRequest> d) { if (!d.Any() || d.Any(x => x.Cantidad <= 0 || x.PrecioUnitario < 0 || x.Descuento < 0 || x.Descuento > x.PrecioUnitario || string.IsNullOrWhiteSpace(x.Descripcion))) throw new InvalidOperationException("La factura debe tener ítems válidos y descuentos no superiores al precio unitario."); }
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static string FormatoMonto(decimal monto) =>
        $"{monto.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("es-CO"))} COP";
    private void AgregarNotificacion(int idPaciente, int? idCita, string titulo, string contenido)
        => _db.Notificaciones.Add(new Notificacion
        {
            IdPaciente = idPaciente,
            IdCita = idCita,
            Tipo = "factura",
            Titulo = titulo,
            Contenido = contenido,
            Canal = "interno",
            Estado = "pendiente",
            FechaProgramada = DateTime.UtcNow,
            CreadaEn = DateTime.UtcNow
        });
    private void AgregarAuditoria(int idUsuario, int idFactura, string accion, string? datosAnteriores, string? descripcion)
        => _db.Auditorias.Add(new Auditoria
        {
            IdUsuario = idUsuario,
            TablaAfectada = "Factura",
            IdRegistro = idFactura,
            Accion = accion,
            DatosAnteriores = datosAnteriores,
            Descripcion = descripcion,
            Fecha = DateTime.UtcNow
        });
    private async Task<string> NuevoNumeroAsync(CancellationToken ct) { var year = ColombiaClock.Now.Year; var n = await _db.Facturas.CountAsync(x => x.FechaFactura.Year == year, ct) + 1; string v; do { v = $"FAC-{year}-{n:D5}"; n++; } while (await _db.Facturas.AnyAsync(x => x.NumeroFactura == v, ct)); return v; }
}
