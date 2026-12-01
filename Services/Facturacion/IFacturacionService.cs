using SmileTrack_MVC.Models.Api.Facturacion;
using SmileTrack_MVC.Models.Entities;

namespace SmileTrack_MVC.Services.Facturacion;

public interface IFacturacionService
{
    Task<IReadOnlyList<FacturaListItemDto>> ListarAsync(string? buscar, string? estado, DateTime? desde, DateTime? hasta, CancellationToken ct);
    Task<IReadOnlyList<FacturaListItemDto>> ListarPorPacienteAsync(int idPaciente, CancellationToken ct);
    Task<FacturaDto?> ObtenerAsync(int id, CancellationToken ct);
    Task<FacturaDto?> ObtenerPorPacienteAsync(int id, int idPaciente, CancellationToken ct);
    Task<FacturaDto> CrearAsync(CrearFacturaRequest request, int idUsuario, CancellationToken ct);
    Task<FacturaDto> CrearDesdeCitaAsync(int idCita, int idUsuario, CancellationToken ct);
    Task<FacturaDto> CrearConPagoAsync(CrearFacturaConPagoRequest request, int idUsuario, CancellationToken ct);
    Task<FacturaDto?> ActualizarAsync(int id, ActualizarFacturaRequest request, int idUsuario, CancellationToken ct);
    Task<bool> EliminarAsync(int id, int idUsuario, CancellationToken ct);
    Task<IReadOnlyList<PagoDto>?> ListarPagosAsync(int id, CancellationToken ct);
    Task<FacturaDto?> RegistrarPagoAsync(int id, RegistrarPagoRequest request, int idUsuario, CancellationToken ct);
    Task<bool> ResolverPagoAsync(int id, int pagoId, EstadoPago resultado, int usuario, CancellationToken ct);
    Task<FacturaDto?> AnularAsync(int id, AnularFacturaRequest? request, int idUsuario, CancellationToken ct);
}
