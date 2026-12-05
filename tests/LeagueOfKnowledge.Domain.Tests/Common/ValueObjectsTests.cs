using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Common;

public class PuuidTests
{
    [Fact]
    public void Acepta_un_puuid_de_78_caracteres()
    {
        var valor = new string('a', 78);

        new Puuid(valor).Value.Should().Be(valor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("corto")]
    public void Rechaza_puuids_vacios_o_de_largo_distinto_a_78(string valor)
    {
        var accion = () => new Puuid(valor);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Puuid.Invalido");
    }

    [Fact]
    public void El_hash_es_sha256_hexadecimal_y_deterministico()
    {
        var puuid = new Puuid(new string('a', 78));

        var hash = PuuidHash.From(puuid);

        hash.Value.Should().HaveLength(64).And.MatchRegex("^[0-9a-f]{64}$");
        PuuidHash.From(puuid).Should().Be(hash);
        PuuidHash.From(new Puuid(new string('b', 78))).Should().NotBe(hash);
    }
}

public class RiotIdTests
{
    [Fact]
    public void Acepta_espacios_internos_en_el_nombre()
    {
        var riotId = RiotId.Parse("DON IBARRA#TAXI");

        riotId.GameName.Should().Be("DON IBARRA");
        riotId.TagLine.Should().Be("TAXI");
        riotId.ToString().Should().Be("DON IBARRA#TAXI");
    }

    [Theory]
    [InlineData("ab", "TAXI")]
    [InlineData("nombreDeDiecisiete", "TAXI")]
    [InlineData(" DON IBARRA", "TAXI")]
    [InlineData("DON IBARRA ", "TAXI")]
    [InlineData("DON#IBARRA", "TAXI")]
    [InlineData("DON IBARRA", "TA")]
    [InlineData("DON IBARRA", "TAXIS1")]
    [InlineData("DON IBARRA", "TA XI")]
    [InlineData("DON IBARRA", "TA#X")]
    public void Rechaza_nombres_o_tags_invalidos(string nombre, string tag)
    {
        var accion = () => new RiotId(nombre, tag);

        accion.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData("SinTag")]
    [InlineData("#TAXI")]
    [InlineData("DON IBARRA#")]
    public void Parse_rechaza_textos_sin_formato_nombre_numeral_tag(string texto)
    {
        var accion = () => RiotId.Parse(texto);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class MatchIdTests
{
    [Fact]
    public void Separa_la_plataforma_del_identificador()
    {
        var id = new MatchId("LA2_1551948729");

        id.Platform.Should().Be("LA2");
        id.ToString().Should().Be("LA2_1551948729");
    }

    [Theory]
    [InlineData("")]
    [InlineData("1551948729")]
    [InlineData("la2_1551948729")]
    [InlineData("LA2_abc")]
    public void Rechaza_formatos_invalidos(string valor)
    {
        var accion = () => new MatchId(valor);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class PatchVersionTests
{
    [Theory]
    [InlineData("15.23.456.7890", 15, 23, "15.23")]
    [InlineData("16.1.2", 16, 1, "16.1")]
    [InlineData("16.22", 16, 22, "16.22")]
    public void Normaliza_gameVersion_a_mayor_y_menor(string gameVersion, int mayor, int menor, string texto)
    {
        var parche = PatchVersion.Parse(gameVersion);

        parche.Major.Should().Be(mayor);
        parche.Minor.Should().Be(menor);
        parche.ToString().Should().Be(texto);
    }

    [Fact]
    public void Se_ordena_numericamente_y_no_como_texto()
    {
        PatchVersion.Parse("16.10").Should().BeGreaterThan(PatchVersion.Parse("16.2"));
        PatchVersion.Parse("16.1").Should().BeGreaterThan(PatchVersion.Parse("15.24"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("15")]
    [InlineData("quince.veintitres")]
    public void Rechaza_versiones_sin_mayor_y_menor(string gameVersion)
    {
        var accion = () => PatchVersion.Parse(gameVersion);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class EnumeracionesTests
{
    [Fact]
    public void Las_colas_usan_los_ids_de_Riot()
    {
        ((int)Queue.Solo).Should().Be(420);
        ((int)Queue.Flex).Should().Be(440);
        Queues.FromRiotQueueId(440).Should().Be(Queue.Flex);
        Queues.FromRiotQueueId(450).Should().BeNull();
    }

    [Theory]
    [InlineData("TOP", Role.Top)]
    [InlineData("JUNGLE", Role.Jungle)]
    [InlineData("MIDDLE", Role.Mid)]
    [InlineData("BOTTOM", Role.Bottom)]
    [InlineData("UTILITY", Role.Support)]
    public void Traduce_teamPosition_de_Riot_a_rol(string teamPosition, Role esperado)
    {
        Roles.FromTeamPosition(teamPosition).Should().Be(esperado);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Invalid")]
    public void Un_teamPosition_vacio_o_desconocido_no_tiene_rol(string? teamPosition)
    {
        Roles.FromTeamPosition(teamPosition).Should().BeNull();
    }

    [Theory]
    [InlineData("Fighter", ChampionClass.Fighter)]
    [InlineData("Marksman", ChampionClass.Marksman)]
    [InlineData("Support", ChampionClass.Support)]
    public void Traduce_tags_de_Data_Dragon_a_clase(string tag, ChampionClass esperada)
    {
        ChampionClasses.FromDataDragonTag(tag).Should().Be(esperada);
    }

    [Fact]
    public void Un_tag_desconocido_no_tiene_clase()
    {
        ChampionClasses.FromDataDragonTag("Bard").Should().BeNull();
    }
}

public class SegmentTests
{
    [Fact]
    public void Dos_segmentos_con_las_mismas_dimensiones_son_iguales()
    {
        var a = new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Mage);
        var b = new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Mage);

        a.Should().Be(b);
        a.GetHashCode().Should().Be(b.GetHashCode());
        new Dictionary<Segment, int> { [a] = 1 }.ContainsKey(b).Should().BeTrue();
    }

    [Fact]
    public void Segmentos_con_distintas_dimensiones_son_distintos()
    {
        Segment.ForRole(Role.Bottom).Should().NotBe(new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Mage));
        Segment.ForRole(Role.Bottom).Should().NotBe(Segment.ForRole(Role.Mid));
    }

    [Fact]
    public void Un_segmento_con_clase_es_un_subsegmento()
    {
        Segment.ForRole(Role.Mid).IsSubSegment.Should().BeFalse();
        new Segment(Role: Role.Mid, ChampionClass: ChampionClass.Mage).IsSubSegment.Should().BeTrue();
    }

    [Fact]
    public void Un_periodo_requiere_inicio_anterior_al_fin()
    {
        var inicio = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);

        var accion = () => new Period(inicio, inicio);

        accion.Should().Throw<DomainValidationException>();
        new Period(inicio, inicio.AddDays(1)).Contains(inicio).Should().BeTrue();
        new Period(inicio, inicio.AddDays(1)).Contains(inicio.AddDays(1)).Should().BeFalse();
    }
}

public class WinRateTests
{
    [Fact]
    public void Calcula_valor_derrotas_victorias_netas_y_Wilson()
    {
        var winRate = new WinRate(Wins: 7, Games: 10);

        winRate.Value.Should().BeApproximately(0.7, 1e-9);
        winRate.Losses.Should().Be(3);
        winRate.NetWins.Should().Be(4);
        (winRate.WilsonLower, winRate.WilsonUpper).Should().Be(WilsonInterval.Compute(7, 10));
    }

    [Fact]
    public void Sin_partidas_el_winrate_es_cero_con_intervalo_completo()
    {
        var winRate = new WinRate(0, 0);

        winRate.Value.Should().Be(0);
        winRate.WilsonLower.Should().Be(0);
        winRate.WilsonUpper.Should().Be(1);
    }

    [Theory]
    [InlineData(11, 10)]
    [InlineData(-1, 10)]
    public void Rechaza_mas_victorias_que_partidas_o_negativos(int victorias, int partidas)
    {
        var accion = () => new WinRate(victorias, partidas);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class MetricValueTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Rechaza_valores_no_finitos(double valor)
    {
        var accion = () => new MetricValue(MetricId.GoldPerMin, valor);

        accion.Should().Throw<DomainValidationException>();
    }
}

public class EffectSizeTests
{
    [Fact]
    public void Calcula_la_d_de_Cohen_con_desvio_combinado()
    {
        var efecto = EffectSize.Cohen([4, 5, 6], [1, 2, 3]);

        efecto.Should().NotBeNull();
        efecto!.Value.Should().BeApproximately(3, 1e-9);
        efecto.Magnitude.Should().Be(EffectMagnitude.Large);
        efecto.IsRelevant.Should().BeTrue();
    }

    [Theory]
    [InlineData(0.1, EffectMagnitude.Negligible, false)]
    [InlineData(-0.3, EffectMagnitude.Small, false)]
    [InlineData(0.5, EffectMagnitude.Medium, true)]
    [InlineData(-0.8, EffectMagnitude.Large, true)]
    public void Clasifica_la_magnitud_por_valor_absoluto(double d, EffectMagnitude magnitud, bool relevante)
    {
        var efecto = new EffectSize(d);

        efecto.Magnitude.Should().Be(magnitud);
        efecto.IsRelevant.Should().Be(relevante);
    }

    [Fact]
    public void Sin_dos_valores_por_grupo_o_sin_varianza_no_hay_efecto()
    {
        EffectSize.Cohen([1], [1, 2]).Should().BeNull();
        EffectSize.Cohen([2, 2], [3, 3]).Should().BeNull();
    }
}
