using SmileTrack_MVC.Helpers;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public class EstadoCitaHelperTests
{
    [Fact]
    public void ResolveEstadoNombre_UsesFallbackForUnknownState()
    {
        var resultado = EstadoCitaHelper.ResolveEstadoNombre("", "programada");

        Assert.Equal("Programada", resultado);
    }

    [Fact]
    public void ResolveEstadoNombre_NormalizesCommonValues()
    {
        Assert.Equal("Confirmada", EstadoCitaHelper.ResolveEstadoNombre("confirmada"));
        Assert.Equal("Atendida", EstadoCitaHelper.ResolveEstadoNombre("ATENDIDA"));
        Assert.Equal("Cancelada", EstadoCitaHelper.ResolveEstadoNombre("cancelada"));
    }

    [Fact]
    public void Normalize_MapsEnSalaDeEsperaAliasesToCanonicalState()
    {
        Assert.Equal("en_sala_de_espera", EstadoCitaHelper.Normalize("En sala de espera"));
        Assert.Equal("en_sala_de_espera", EstadoCitaHelper.Normalize("sala de espera"));
        Assert.Equal("En sala de espera", EstadoCitaHelper.ResolveEstadoNombre("en_sala_de_espera"));
    }

    [Theory]
    [InlineData("agendada", "programada")]
    [InlineData("En consulta", "en_proceso")]
    [InlineData("finalizada", "atendida")]
    [InlineData("no asistió", "no_asistida")]
    [InlineData("En sala de espera", "en_sala_de_espera")]
    public void Normalize_ReturnsCanonicalAppointmentToken(string estado, string esperado)
    {
        Assert.Equal(esperado, EstadoCitaHelper.Normalize(estado));
    }

    [Theory]
    [InlineData("solicitada", "confirmada", true)]
    [InlineData("solicitada", "programada", true)]
    [InlineData("programada", "cancelada", false)]
    [InlineData("programada", "en_proceso", true)]
    [InlineData("confirmada", "en_sala_espera", true)]
    [InlineData("confirmada", "en_proceso", true)]
    [InlineData("en_sala_espera", "en_proceso", true)]
    [InlineData("en_proceso", "atendida", true)]
    [InlineData("confirmada", "cancelada", false)]
    public void IsTransitionAllowed_RespectsStateMachine(string actual, string siguiente, bool esperado)
    {
        Assert.Equal(esperado, EstadoCitaHelper.IsTransitionAllowed(actual, siguiente));
    }

    [Theory]
    [InlineData("Confirmada", "En sala de espera", false, true, false, false, true)]
    [InlineData("En sala de espera", "En atención", false, true, false, false, false)]
    [InlineData("En sala de espera", "En atención", false, false, true, false, true)]
    [InlineData("Programada", "Atendida", true, false, false, false, true)]
    [InlineData("Confirmada", "En sala de espera", false, false, false, true, true)]
    [InlineData("En sala de espera", "En atención", false, false, false, true, true)]
    [InlineData("Confirmada", "No asistió", false, false, false, true, false)]
    [InlineData("Programada", "No asistió", false, false, true, false, true)]
    [InlineData("En sala de espera", "Atendida", false, false, false, true, false)]
    public void PuedeTransicionarPorRol_EnforcesOperationalPermissions(
        string actual,
        string destino,
        bool administrador,
        bool recepcionista,
        bool profesional,
        bool auxiliar,
        bool esperado)
    {
        Assert.Equal(
            esperado,
            EstadoCitaHelper.PuedeTransicionarPorRol(
                actual,
                destino,
                administrador,
                recepcionista,
                profesional,
                auxiliar));
    }

    [Theory]
    [InlineData("Programada", false, true)]
    [InlineData("Confirmada", false, true)]
    [InlineData("Atendida", false, false)]
    [InlineData("Atendida", true, true)]
    public void PuedeCrearPorRol_LimitsNonAdminInitialStates(
        string estado,
        bool administrador,
        bool esperado)
    {
        Assert.Equal(esperado, EstadoCitaHelper.PuedeCrearPorRol(estado, administrador));
    }
}
