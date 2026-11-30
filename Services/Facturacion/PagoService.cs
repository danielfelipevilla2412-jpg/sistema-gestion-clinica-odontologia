using System.Globalization;
using SmileTrack_MVC.Models.Api.Facturacion;

namespace SmileTrack_MVC.Services.Facturacion;

public sealed class PagoService(IFacturacionService facturacion)
{
    public Task<FacturaDto?> RegistrarAsync(int factura, int usuario, Guid operacion,
        RegistroPago pago, bool simulacionHabilitada, CancellationToken ct)
    {
        if (!LeerImporte(pago.Monto, out var monto) || monto <= 0)
            throw new InvalidOperationException("Ingresa un importe positivo con máximo dos decimales.");

        string metodo;
        string detalle;
        var estado = EstadoPago.Aprobado;
        switch (pago.Metodo)
        {
            case MetodoPago.Efectivo:
                metodo = "efectivo";
                detalle = "";
                if (!string.IsNullOrWhiteSpace(pago.Recibido))
                {
                    if (!LeerImporte(pago.Recibido, out var recibido) || recibido < monto)
                        throw new InvalidOperationException("El efectivo recibido debe cubrir el abono.");
                    detalle = $"Recibido: {recibido:F2} COP. Cambio: {recibido - monto:F2} COP.";
                }
                break;
            case MetodoPago.Transferencia:
                metodo = "transferencia";
                if (string.IsNullOrWhiteSpace(pago.Comprobante) || string.IsNullOrWhiteSpace(pago.BancoOrigen) ||
                    string.IsNullOrWhiteSpace(pago.BancoDestino) || pago.FechaTransferencia is null)
                    throw new InvalidOperationException("Indica el comprobante, ambos bancos y la fecha.");
                if (pago.Resultado is not (EstadoPago.Aprobado or EstadoPago.Pendiente or EstadoPago.Rechazado))
                    throw new InvalidOperationException("Selecciona un estado válido.");
                estado = pago.Resultado;
                detalle = $"Comprobante: {pago.Comprobante.Trim()}. Origen: {pago.BancoOrigen.Trim()}. Destino: {pago.BancoDestino.Trim()}. Fecha: {pago.FechaTransferencia:yyyy-MM-dd}. Verificación manual.";
                break;
            case MetodoPago.Datafono:
                metodo = "tarjeta";
                if (pago.UltimosCuatro?.Length != 4 || !pago.UltimosCuatro.All(char.IsAsciiDigit) ||
                    pago.Franquicia is not ("Visa" or "Mastercard") || string.IsNullOrWhiteSpace(pago.Aprobacion))
                    throw new InvalidOperationException("Indica franquicia, últimos cuatro dígitos y código de aprobación.");
                detalle = $"Datáfono: {pago.Franquicia} •••• {pago.UltimosCuatro}. Aprobación: {pago.Aprobacion.Trim()}.";
                break;
            case MetodoPago.Simulacion when simulacionHabilitada:
                metodo = "tarjeta";
                if (pago.Resultado is not (EstadoPago.Aprobado or EstadoPago.Pendiente or EstadoPago.Rechazado))
                    throw new InvalidOperationException("Selecciona un resultado de simulación válido.");
                estado = pago.Resultado;
                detalle = "Simulación académica sin cobro real.";
                break;
            default:
                throw new InvalidOperationException("El método seleccionado no está habilitado.");
        }

        var observaciones = $"{detalle} {pago.Observaciones}".Trim();
        if (observaciones.Length > 500)
            throw new InvalidOperationException("Las observaciones exceden la longitud permitida.");

        return facturacion.RegistrarPagoAsync(factura, new RegistrarPagoRequest
        {
            MontoPagado = monto,
            MetodoPago = metodo,
            Referencia = (pago.Metodo == MetodoPago.Simulacion ? "SIM-" : "CAJ-") + operacion.ToString("N"),
            Observaciones = observaciones,
            EstadoRegistro = estado
        }, usuario, ct);
    }

    private static bool LeerImporte(string? texto, out decimal valor) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor)
        && valor <= 999999999m && decimal.Round(valor, 2) == valor;
}
