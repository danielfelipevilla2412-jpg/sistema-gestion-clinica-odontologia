/**
 * ============================================
 * SmileTrack — Módulo: Gestión de Citas
 * Componente: ICitaService (Interfaz de Servicio)
 * ============================================
 * Archivo: Services/GestionDeCitas/ICitaService.cs
 *
 * PROPÓSITO Y JUSTIFICACIÓN:
 * Contrato principal que define los métodos de negocio para la gestión integral de citas.
 * Establece la abstracción desacoplada de la capa de persistencia para permitir inyección
 * de dependencias, pruebas unitarias y consistencia operativa entre MVC y API Controllers.
 *
 * REGLAS DE NEGOCIO PRINCIPALES:
 * - Operaciones CRUD con validación de conflictos en profesional, paciente y consultorio.
 * - Cálculo de KPIs de dashboard de citas en tiempo real.
 * - Soporte para operaciones administrativas (cancelación, reagendamiento) y solicitudes móviles.
 *
 * DEPENDENCIAS TÉCNICAS:
 * - Cita, CitasKpiDto, CitaFormDto, CancellationToken
 * ============================================
 */

using SmileTrack_MVC.Models.DTOs;
using SmileTrack_MVC.Models.DTOs.GestionDeCitas;
using SmileTrack_MVC.Models.Entities;
using SmileTrack_MVC.Models.Shared;

namespace SmileTrack_MVC.Services;

/// <summary>
/// Contrato base para la lógica de negocio de citas.
/// La implementación concreta debe encapsular validaciones, ownership y persistencia.
/// </summary>
public interface ICitaService
{
    Task<CitasKpiDto> ObtenerKpisGestionAsync(
        DateTime fechaReferencia,
        CancellationToken ct = default);

    Task<(List<Cita> Items, int TotalRecords)> ObtenerAsync(
        int page,
        int pageSize,
        string? role,
        int? idPaciente = null,
        int? idProfesional = null,
        int? idUsuario = null,
        string? search = null,
        string? estado = null,
        DateTime? fecha = null,
        CancellationToken ct = default);

    Task<PagedResult<Cita>> ObtenerListadoGestionAsync(
        PaginationQuery pagination,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<Cita?> ObtenerPorIdAsync(
        int id,
        CancellationToken ct = default);

    Task<Cita> CrearAsync(
        CitaApiRequest request,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    Task<Cita?> ActualizarAsync(
        int id,
        CitaApiUpdateDto request,
        CancellationToken ct = default,
        int? operadorId = null,
        string? ipOrigen = null,
        string? motivoHistorial = null);

    Task<Cita?> CambiarEstadoAsync(
        int id,
        string nuevoEstado,
        int? idUsuarioActor = null,
        CancellationToken ct = default,
        string? ipOrigen = null,
        bool permitirCorreccionInasistencia = false,
        int? idProfesionalActor = null);

    Task<Cita?> ActualizarNotasAsync(
        int id,
        string notas,
        CancellationToken ct = default);

    Task<bool> CancelarAsync(
        int id,
        TimeSpan? anticipacionMinima = null,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    Task<bool> CancelarAsync(
        int id,
        string? motivo,
        TimeSpan? anticipacionMinima = null,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    /// <summary>Reserva una cita programada a partir del horario y profesional elegidos por el paciente.</summary>
    Task<Cita> AgendarCitaPacienteAsync(
        int idPaciente,
        CitaSolicitudPacienteDto dto,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    Task<Cita> SolicitarCitaPacienteAsync(
        int idPaciente,
        CitaSolicitudPacienteDto dto,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    Task<ListaEsperaCita> RegistrarListaEsperaAsync(
        int idPaciente,
        ListaEsperaSolicitudDto dto,
        CancellationToken ct = default);

    /// <summary>
    /// Devuelve horas disponibles para el paciente, profesional, servicio y fecha seleccionados.
    /// </summary>
    Task<List<TimeSpan>> ObtenerHorariosDisponiblesPacienteAsync(
        int idPaciente,
        int idServicio,
        int idProfesional,
        DateTime fecha,
        CancellationToken ct = default);

    Task<List<TimeSpan>> ObtenerHorariosSolicitudPacienteAsync(
        int idPaciente,
        int idServicio,
        int? idProfesionalPreferido,
        DateTime fecha,
        CancellationToken ct = default);

    Task<List<ProfesionalDisponibleDto>> ObtenerProfesionalesPorServicioAsync(
        int idServicio,
        CancellationToken ct = default);

    /// <summary>Devuelve solicitudes antiguas que aún requieren resolución durante la transición.</summary>
    Task<List<Cita>> ObtenerSolicitudesPendientesAsync(
        CancellationToken ct = default);

    Task<Cita?> RechazarSolicitudAsync(
        int idCita,
        string motivo,
        int? idUsuarioActor = null,
        CancellationToken ct = default,
        string? ipOrigen = null);

    /// <summary>
    /// Obtiene la lista de profesionales activos que tienen disponibilidad en la fecha y horario solicitados,
    /// verificando que el horario esté dentro de su jornada laboral, no tengan ausencias ni bloqueos registrados,
    /// y no tengan citas solapadas.
    /// </summary>
    Task<List<ProfesionalDisponibleDto>> ObtenerProfesionalesDisponiblesAsync(
        DateTime fecha,
        TimeSpan horaInicio,
        int duracionMinutos = 60,
        int? idServicio = null,
        CancellationToken ct = default);

    /// <summary>
    /// Permite al recepcionista o administrador asignar un profesional, consultorio y hora definitiva
    /// a una cita solicitada o programada, pasando su estado a 'Confirmada' y notificando al paciente.
    /// </summary>
    Task<Cita?> ConfirmarYAsignarCitaAsync(
        int idCita,
        CitaConfirmacionAsignacionDto dto,
        CancellationToken ct = default,
        int? idUsuarioActor = null,
        string? ipOrigen = null);

    /// <summary>
    /// Envía recordatorios de cita por correo electrónico a los pacientes seleccionados.
    /// </summary>
    Task<(int Enviados, int Fallidos, List<int> IdsEnviados)> EnviarRecordatoriosAsync(
        List<int> idsCitas,
        string? mensajePersonalizado = null,
        CancellationToken ct = default);

    /// <summary>
    /// Validación de conflicto de horario para UN solo recurso (profesional).
    /// Mantenido por compatibilidad; use <see cref="VerificarConflictoCompletoAsync"/>
    /// para validación integral de los tres recursos.
    /// </summary>
    Task<bool> HayConflictoHorarioAsync(
        int? idProfesional,
        DateTime fechaHora,
        int? idCitaExcluir = null,
        CancellationToken ct = default);

    /// <summary>
    /// Verifica conflictos de horario en los tres recursos críticos:
    /// profesional, paciente y consultorio.
    /// Devuelve el primer conflicto encontrado (prioridad: profesional → paciente → consultorio).
    /// </summary>
    /// <param name="idProfesional">ID del profesional asignado.</param>
    /// <param name="idPaciente">ID del paciente.</param>
    /// <param name="idConsultorio">ID del consultorio.</param>
    /// <param name="fechaHora">Fecha y hora de inicio de la cita.</param>
    /// <param name="duracionMinutos">Duración de la cita en minutos (defecto: 60).</param>
    /// <param name="idCitaExcluir">ID de la cita actual a excluir al verificar actualizaciones.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<ConflictoCitaResult> VerificarConflictoCompletoAsync(
        int? idProfesional,
        int idPaciente,
        int? idConsultorio,
        DateTime fechaHora,
        int duracionMinutos = 60,
        int? idCitaExcluir = null,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene la duración de cita configurada en <c>Configuracion_General</c>
    /// (clave <c>cita_duracion_minutos</c>). Si no existe o no es un número válido,
    /// devuelve el fallback de 60 minutos.
    /// </summary>
    Task<int> ObtenerDuracionCitaMinutosAsync(CancellationToken ct = default);

    /// <summary>
    /// Valida que <paramref name="fechaHora"/> esté dentro del horario de atención
    /// de la clínica, leyendo los valores de <c>Configuracion_General</c>:
    /// <list type="bullet">
    ///   <item><c>horario_apertura</c> — hora de inicio (HH:mm, defecto 07:00)</item>
    ///   <item><c>horario_cierre</c>   — hora de cierre (HH:mm, defecto 18:00)</item>
    ///   <item><c>dias_atencion</c>    — días separados por coma (1=Lun…7=Dom, defecto 1-6)</item>
    /// </list>
    /// </summary>
    /// <returns>
    /// <c>(true, null)</c> si la fecha es válida;<br/>
    /// <c>(false, mensaje)</c> con el motivo si está fuera del horario permitido.
    /// </returns>
    Task<(bool EsValido, string? Mensaje)> ValidarHorarioClinicaAsync(
        DateTime fechaHora,
        int duracionMinutos = 60,
        CancellationToken ct = default);

    /// <summary>
    /// M7 (RF-24): Devuelve los candidatos de la lista de espera cuyo rango de fechas
    /// deseadas cubre la franja indicada, junto con los profesionales disponibles para
    /// esa misma franja. No modifica ninguna cita — la asignación requiere confirmación
    /// de recepción (CU-CIT-06).
    /// </summary>
    Task<List<SugerenciaListaEsperaDto>> ObtenerSugerenciasListaEsperaAsync(
        DateTime fechaHoraLiberada,
        int? idServicio,
        int? idProfesional,
        CancellationToken ct = default);

    Task<ListaEsperaCita> RegistrarListaEsperaAsync(
        int idPaciente,
        RegistrarListaEsperaDto request,
        CancellationToken ct = default);
}
