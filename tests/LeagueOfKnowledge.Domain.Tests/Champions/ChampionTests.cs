using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Tests.Champions;

public class ChampionTests
{
    private static Champion Brand(ChampionClass? sobrescritura = null) =>
        new(63, "Brand", "Brand", ["Mage"], "Brand.png", sobrescritura);

    [Fact]
    public void La_clase_es_el_primer_tag_de_Data_Dragon()
    {
        new Champion(18, "Tristana", "Tristana", ["Marksman", "Assassin"], "Tristana.png").Class
            .Should().Be(ChampionClass.Marksman);
    }

    [Fact]
    public void Un_override_reemplaza_la_clase_del_primer_tag()
    {
        var brand = Brand().WithClassOverride(ChampionClass.Support);

        brand.Class.Should().Be(ChampionClass.Support);
        brand.Tags.Should().Equal("Mage");
        brand.WithClassOverride(null).Class.Should().Be(ChampionClass.Mage);
    }

    [Fact]
    public void Requiere_al_menos_un_tag()
    {
        var accion = () => new Champion(1, "X", "X", [], "X.png");

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Si_el_primer_tag_no_es_una_clase_conocida_requiere_override()
    {
        var sinOverride = () => new Champion(1, "X", "X", ["Desconocido"], "X.png");

        sinOverride.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Champion.ClaseDesconocida");
        new Champion(1, "X", "X", ["Desconocido"], "X.png", ChampionClass.Tank).Class.Should().Be(ChampionClass.Tank);
    }

    [Fact]
    public void El_id_debe_ser_positivo()
    {
        var accion = () => new Champion(0, "X", "X", ["Mage"], "X.png");

        accion.Should().Throw<DomainValidationException>();
    }
}
