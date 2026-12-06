
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace SmileTrack_MVC.Services.Facturacion;

public class FacturaPdfService
{
    private readonly IFacturacionService _facturacion;

    public FacturaPdfService(
        IFacturacionService facturacion)
    {
        _facturacion = facturacion;
    }

    public async Task<byte[]?> GenerarPdfAsync(
        int id,
        CancellationToken ct)
    {
        var factura = await _facturacion
            .ObtenerAsync(id, ct);

        if (factura is null)
            return null;

        if (factura.MontoPagado <= 0 ||
            factura.Estado == "anulada")
        {
            return null;
        }

        var moneda =
            CultureInfo.GetCultureInfo("es-CO");

        string Cop(decimal valor) =>
            valor.ToString("N2", moneda) + " COP";

        QuestPDF.Settings.License =
            LicenseType.Community;

        return Document.Create(documento =>
            documento.Page(pagina =>
            {
                pagina.Margin(36);

                pagina.DefaultTextStyle(
                    estilo => estilo.FontSize(11));

                pagina.Header()
                    .Text($"SmileTrack · Comprobante académico {factura.Numero}")
                    .FontSize(18)
                    .Bold();

                pagina.Footer()
                    .AlignCenter()
                    .Text("Uso académico · Sin validez fiscal")
                    .FontSize(10);

                pagina.Content()
                    .PaddingTop(16)
                    .Column(columna =>
                    {
                        columna.Spacing(8);

                        columna.Item().Text(
                            $"Fecha: {factura.Fecha:dd/MM/yyyy} · Estado: {factura.Estado}");

                        columna.Item().Text(
                            $"Paciente: {factura.Paciente}");

                        foreach (var detalle in factura.Detalles)
                        {
                            columna.Item().Text(
                                $"{detalle.Cantidad} × {detalle.Descripcion} · {Cop(detalle.Subtotal)}");
                        }

                        columna.Item()
                            .Text($"Total: {Cop(factura.Total)}")
                            .Bold();

                        columna.Item().Text(
                            $"Abonado: {Cop(factura.MontoPagado)}");

                        columna.Item().Text(
                            $"Saldo pendiente: {Cop(factura.Pendiente)}");

                        if (factura.Pagos.Any(p =>
                            p.Referencia?.StartsWith(
                                "SIM-",
                                StringComparison.Ordinal) == true))
                        {
                            columna.Item()
                                .Text("Incluye pagos simulados para fines académicos.")
                                .Bold();
                        }
                    });
            })).GeneratePdf();
    }
}
