using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Matches;

public class MatchTests
{
    private static Match Crear(IEnumerable<ParticipantPerformance> participantes, TimeSpan? duracion = null,
        bool rendicionTemprana = false, bool conTimeline = true) =>
        Match.Create(new MatchId("LA2_1"), Queue.Flex, PatchVersion.Parse("16.22"), MatchBuilder.FechaBase,
            duracion ?? TimeSpan.FromMinutes(30), rendicionTemprana, conTimeline, participantes);

    [Fact]
    public void Una_partida_valida_expone_sus_datos()
    {
        var partida = MatchBuilder.Nueva().ConId("LA2_42").EnCola(Queue.Solo).ConParche("15.24.700.1").Build();

        partida.Id.Value.Should().Be("LA2_42");
        partida.Queue.Should().Be(Queue.Solo);
        partida.Patch.ToString().Should().Be("15.24");
        partida.Participants.Should().HaveCount(10);
        partida.IsRemake.Should().BeFalse();
        partida.HasTimeline.Should().BeTrue();
    }

    [Fact]
    public void Requiere_exactamente_10_participantes()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();
        participantes.RemoveAt(9);

        var accion = () => Crear(participantes);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Match.Participantes");
    }

    [Fact]
    public void Rechaza_ids_de_participante_repetidos()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();
        var original = participantes[9];
        participantes[9] = new ParticipantPerformance(1, original.PuuidHash, original.Team, original.Role,
            original.ChampionId, original.Win, original.Stats, original.Timeline);

        var accion = () => Crear(participantes);

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Requiere_5_participantes_por_equipo()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();
        var original = participantes[9];
        participantes[9] = new ParticipantPerformance(original.ParticipantId, original.PuuidHash, TeamSide.Blue,
            original.Role, original.ChampionId, original.Win, original.Stats, original.Timeline);

        var accion = () => Crear(participantes);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Match.Equipos");
    }

    [Fact]
    public void Exactamente_un_equipo_gana_y_todos_sus_integrantes_comparten_el_resultado()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();
        var original = participantes[9];
        participantes[9] = new ParticipantPerformance(original.ParticipantId, original.PuuidHash, original.Team,
            original.Role, original.ChampionId, !original.Win, original.Stats, original.Timeline);

        var accion = () => Crear(participantes);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Match.Resultado");
    }

    [Fact]
    public void Es_remake_si_termino_por_rendicion_temprana()
    {
        MatchBuilder.Nueva().Remake().Build().IsRemake.Should().BeTrue();
    }

    [Theory]
    [InlineData(299, true)]
    [InlineData(300, false)]
    public void Es_remake_si_dura_menos_de_5_minutos(int segundos, bool esRemake)
    {
        MatchBuilder.Nueva().ConDuracion(TimeSpan.FromSeconds(segundos)).Build().IsRemake.Should().Be(esRemake);
    }

    [Fact]
    public void Sin_timeline_ningun_participante_puede_tener_estadisticas_de_timeline()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();

        var accion = () => Crear(participantes, conTimeline: false);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Match.TimelineInconsistente");
        MatchBuilder.Nueva().SinTimeline().Build().HasTimeline.Should().BeFalse();
    }

    [Fact]
    public void Es_inmutable_frente_a_cambios_en_la_lista_original()
    {
        var participantes = MatchBuilder.Nueva().BuildParticipants();
        var partida = Crear(participantes);

        participantes.Clear();

        partida.Participants.Should().HaveCount(10);
    }

    [Fact]
    public void Encuentra_a_un_participante_por_su_hash()
    {
        var partida = MatchBuilder.Nueva().ConCuenta(Role.Jungle).Build();

        partida.FindParticipant(MatchBuilder.CuentaHash)!.Role.Should().Be(Role.Jungle);
        partida.FindParticipant(LeagueOfKnowledge.Domain.Accounts.PuuidHash.From(
            new LeagueOfKnowledge.Domain.Accounts.Puuid(new string('z', 78)))).Should().BeNull();
    }

    [Fact]
    public void La_duracion_debe_ser_positiva()
    {
        var accion = () => Crear(MatchBuilder.Nueva().BuildParticipants(), duracion: TimeSpan.Zero);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class ParticipantPerformanceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void El_id_de_participante_va_de_1_a_10(int participantId)
    {
        var accion = () => new ParticipantBuilder(participantId, TeamSide.Blue, Role.Mid).Build(gana: true);

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Rechaza_estadisticas_negativas()
    {
        var accion = () => new ParticipantBuilder(1, TeamSide.Blue, Role.Mid)
            .ConStats(s => s with { Deaths = -1 }).Build(gana: true);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("PerformanceStats.Invalidas");
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void La_participacion_en_kills_y_el_porcentaje_de_dano_van_de_0_a_1(double valor)
    {
        var kp = () => new ParticipantBuilder(1, TeamSide.Blue, Role.Mid)
            .ConStats(s => s with { KillParticipation = valor }).Build(gana: true);
        var dano = () => new ParticipantBuilder(1, TeamSide.Blue, Role.Mid)
            .ConStats(s => s with { TeamDamagePercentage = valor }).Build(gana: true);

        kp.Should().Throw<DomainValidationException>();
        dano.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Las_estadisticas_de_timeline_no_pueden_ser_negativas()
    {
        var accion = () => new LaneTimelineStats(GoldAt10: -1, GoldAt15: null, CsAt10: null, CsAt15: null, XpAt10: null, XpAt15: null);

        accion.Should().Throw<DomainValidationException>();
    }
}
