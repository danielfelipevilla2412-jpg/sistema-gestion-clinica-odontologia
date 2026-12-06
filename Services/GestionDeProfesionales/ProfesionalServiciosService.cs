using Microsoft.EntityFrameworkCore;
using SmileTrack_MVC.Data;
using SmileTrack_MVC.Models.Api.Profesionales;
using SmileTrack_MVC.Models.Entities;

namespace SmileTrack_MVC.Services.GestionDeProfesionales;

public sealed class ProfesionalServiciosService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    public async Task<ProfesionalApiOperationResult> ActualizarServiciosAsync(
        int id,
        IReadOnlyCollection<ServicioProfesionalAsignacionApiRequest> servicios,
        CancellationToken ct = default)
    {
        if (servicios is null)
            return ProfesionalApiOperationResult.Fail("Debe enviar la lista de servicios.", 422);

        var profesional = await _context.Profesionales.AsNoTracking()
            .Where(p => p.IdProfesional == id)
            .Select(p => new { p.Estado })
            .SingleOrDefaultAsync(ct);
        if (profesional is null)
            return ProfesionalApiOperationResult.NotFound();
        if (servicios.Count > 0 && profesional.Estado != "activo")
            return ProfesionalApiOperationResult.Fail("El profesional debe estar activo para guardar asignaciones.", 422);

        if (servicios.Any(s => s is null || s.IdServicio <= 0 || (s.PrecioPersonalizado is decimal precio &&
                (precio < 0 || precio > 999999999m || decimal.Round(precio, 2) != precio))) ||
            servicios.Select(s => s.IdServicio).Distinct().Count() != servicios.Count)
            return ProfesionalApiOperationResult.Fail("La lista de servicios contiene datos inválidos.", 422);

        var idsServicio = servicios.Select(s => s.IdServicio).ToArray();
        var catalogo = await _context.Servicios.AsNoTracking()
            .Where(s => idsServicio.Contains(s.IdServicio))
            .Select(s => new { s.IdServicio, s.Estado, s.IdEspecialidad })
            .ToListAsync(ct);

        if (catalogo.Count != idsServicio.Length || catalogo.Any(s => s.Estado != "activo"))
            return ProfesionalApiOperationResult.Fail("Uno o más servicios no existen o están inactivos.", 422);

        var especialidadesProfesional = await _context.ProfesionalEspecialidades.AsNoTracking()
            .Where(pe => pe.IdProfesional == id)
            .Select(pe => pe.IdEspecialidad)
            .ToListAsync(ct);

        if (catalogo.Any(s => !s.IdEspecialidad.HasValue ||
                             !especialidadesProfesional.Contains(s.IdEspecialidad.Value)))
            return ProfesionalApiOperationResult.Fail(
                "Uno o más servicios no tienen una especialidad compatible con el profesional.", 422);

        var existentes = await _context.ProfesionalServicios
            .Where(ps => ps.IdProfesional == id)
            .ToListAsync(ct);
        var existentesPorServicio = existentes.ToDictionary(ps => ps.IdServicio);
        var idsSolicitados = idsServicio.ToHashSet();

        foreach (var existente in existentes)
        {
            if (!idsSolicitados.Contains(existente.IdServicio))
                existente.Activo = false;
        }

        foreach (var solicitud in servicios)
        {
            if (existentesPorServicio.TryGetValue(solicitud.IdServicio, out var existente))
            {
                existente.PrecioPersonalizado = solicitud.PrecioPersonalizado;
                existente.Activo = solicitud.Activo;
            }
            else
            {
                _context.ProfesionalServicios.Add(new ProfesionalServicio
                {
                    IdProfesional = id,
                    IdServicio = solicitud.IdServicio,
                    PrecioPersonalizado = solicitud.PrecioPersonalizado,
                    Activo = solicitud.Activo
                });
            }
        }

        await _context.SaveChangesAsync(ct);
        return ProfesionalApiOperationResult.Ok("Servicios del profesional actualizados correctamente.");
    }

    public async Task<ProfesionalApiCollectionResult<ServicioProfesionalApiDto>> ObtenerServiciosAsync(
        int id,
        CancellationToken ct = default)
    {
        bool profesionalActivo = await _context.Profesionales.AsNoTracking()
            .AnyAsync(p => p.IdProfesional == id && p.Estado == "activo", ct);
        if (!profesionalActivo)
            return ProfesionalApiCollectionResult<ServicioProfesionalApiDto>.Fail(
                "Profesional no encontrado o inactivo.", 404);

        var servicios = await (
            from ps in _context.ProfesionalServicios.AsNoTracking()
            join servicio in _context.Servicios.AsNoTracking()
                on ps.IdServicio equals servicio.IdServicio
            where ps.IdProfesional == id
                && ps.Activo
                && servicio.Estado == "activo"
                && servicio.IdEspecialidad.HasValue
                && _context.ProfesionalEspecialidades.Any(pe =>
                    pe.IdProfesional == id &&
                    pe.IdEspecialidad == servicio.IdEspecialidad.Value)
            orderby servicio.Nombre
            select new ServicioProfesionalApiDto
            {
                IdProfesional = id,
                IdServicio = servicio.IdServicio,
                NombreServicio = servicio.Nombre,
                PrecioBase = servicio.Precio,
                PrecioPersonalizado = ps.PrecioPersonalizado,
                PrecioEfectivo = ps.PrecioPersonalizado ?? servicio.Precio,
                Activo = true
            }
        ).ToListAsync(ct);

        return ProfesionalApiCollectionResult<ServicioProfesionalApiDto>.Ok(servicios);
    }
}
