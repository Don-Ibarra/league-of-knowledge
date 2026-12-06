using System.Text.Json.Nodes;
using FluentAssertions;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure.Riot;

namespace LeagueOfKnowledge.Api.IntegrationTests.Riot;

public class MatchPayloadParserTests
{
    private readonly MatchPayloadParser _parser = new();

    public static TheoryData<string> Fixtures() => new(RiotFixtures.Esperados().Select(e => e.MatchId));

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Parsea_cada_partida_real_igual_que_el_mapeo_verificado_en_los_spikes(string matchId)
    {
        var esperada = RiotFixtures.Cargar(matchId);

        var partida = _parser.Parse(Leer("matches", matchId), Leer("timelines", matchId));

        (partida.Id, partida.Queue, partida.Patch, partida.StartedAt, partida.Duration, partida.IsRemake, partida.HasTimeline)
            .Should().Be((esperada.Id, esperada.Queue, esperada.Patch, esperada.StartedAt, esperada.Duration, esperada.IsRemake, true));
        partida.Participants.Should().HaveCount(10);
        foreach (var participante in partida.Participants)
        {
            var otro = esperada.Participants.Single(p => p.ParticipantId == participante.ParticipantId);
            (participante.PuuidHash, participante.Team, participante.Role, participante.ChampionId, participante.Win)
                .Should().Be((otro.PuuidHash, otro.Team, otro.Role, otro.ChampionId, otro.Win));
            participante.Stats.Should().Be(otro.Stats);
            participante.Timeline.Should().Be(otro.Timeline);
        }
    }

    [Fact]
    public void Los_fixtures_coinciden_con_el_manifiesto()
    {
        foreach (var esperado in RiotFixtures.Esperados())
        {
            var partida = _parser.Parse(Leer("matches", esperado.MatchId), Leer("timelines", esperado.MatchId));
            var cuenta = partida.FindParticipant(RiotFixtures.CuentaHash);

            ((int)partida.Queue, partida.IsRemake, cuenta!.Win).Should().Be((esperado.QueueId, esperado.EsRemake, esperado.Gano));
            cuenta.Role.Should().Be(Roles.FromTeamPosition(esperado.TeamPosition));
        }
    }

    [Fact]
    public void Sin_timeline_guarda_la_partida_sin_estadisticas_de_timeline()
    {
        var partida = _parser.Parse(Leer("matches", "LA2_9000000001"), timelineJson: null);

        partida.HasTimeline.Should().BeFalse();
        partida.Participants.Should().OnlyContain(p => p.Timeline == null);
    }

    [Fact]
    public void Si_la_partida_no_llego_al_minuto_15_no_imputa_ceros()
    {
        var timeline = JsonNode.Parse(Leer("timelines", "LA2_9000000001"))!;
        var frames = timeline["info"]!["frames"]!.AsArray();
        while (frames.Count > 12)
        {
            frames.RemoveAt(frames.Count - 1);
        }

        var partida = _parser.Parse(Leer("matches", "LA2_9000000001"), timeline.ToJsonString());

        partida.Participants.Should().OnlyContain(p =>
            p.Timeline!.GoldAt10 != null && p.Timeline.GoldAt15 == null && p.Timeline.CsAt15 == null && p.Timeline.XpAt15 == null);
    }

    [Fact]
    public void Sin_challenges_deja_nulos_los_campos_para_que_apliquen_los_fallbacks()
    {
        var partida = JsonNode.Parse(Leer("matches", "LA2_9000000001"))!;
        foreach (var participante in partida["info"]!["participants"]!.AsArray())
        {
            participante!.AsObject().Remove("challenges");
        }

        var resultado = _parser.Parse(partida.ToJsonString(), null);

        resultado.Participants.Should().OnlyContain(p =>
            p.Stats.KillParticipation == null && p.Stats.TeamDamagePercentage == null && p.Stats.ControlWardsPlaced == null);
    }

    [Fact]
    public void Un_campo_obligatorio_faltante_es_un_payload_invalido()
    {
        var partida = JsonNode.Parse(Leer("matches", "LA2_9000000001"))!;
        partida["info"]!["participants"]![0]!.AsObject().Remove("goldEarned");

        var accion = () => _parser.Parse(partida.ToJsonString(), null);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be(MatchPayloadParser.InvalidPayloadCode);
    }

    [Theory]
    [InlineData("{ no es json")]
    [InlineData("null")]
    public void Un_json_malformado_es_un_payload_invalido(string json)
    {
        var accion = () => _parser.Parse(json, null);

        accion.Should().Throw<DomainException>();
    }

    [Fact]
    public void Rechaza_colas_que_no_son_ranked()
    {
        var partida = JsonNode.Parse(Leer("matches", "LA2_9000000001"))!;
        partida["info"]!["queueId"] = 450;

        var accion = () => _parser.Parse(partida.ToJsonString(), null);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be(MatchPayloadParser.InvalidPayloadCode);
    }

    internal static string Leer(string carpeta, string matchId) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", carpeta, $"{matchId}.json"));
}
