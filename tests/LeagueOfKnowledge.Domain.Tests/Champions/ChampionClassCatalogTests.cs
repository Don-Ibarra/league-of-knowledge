using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Champions;

public class ChampionClassCatalogTests
{
    private const int Brand = 63;
    private const int Pantheon = 80;

    private static readonly Champion[] Campeones =
    [
        new(Brand, "Brand", "Brand", ["Mage"], "Brand.png"),
        new(Pantheon, "Pantheon", "Pantheon", ["Fighter", "Assassin"], "Pantheon.png"),
    ];

    [Fact]
    public void Sin_overrides_la_clase_es_la_del_campeon()
    {
        var catalogo = new ChampionClassCatalog(Campeones, []);

        catalogo.ClassOf(Brand, Role.Mid).Should().Be(ChampionClass.Mage);
        catalogo.ClassOf(Pantheon, Role.Top).Should().Be(ChampionClass.Fighter);
    }

    [Fact]
    public void Un_override_por_rol_solo_cambia_la_clase_en_ese_rol()
    {
        var catalogo = new ChampionClassCatalog(Campeones, [new ChampionClassOverride(Brand, Role.Support, ChampionClass.Support)]);

        catalogo.ClassOf(Brand, Role.Support).Should().Be(ChampionClass.Support);
        catalogo.ClassOf(Brand, Role.Mid).Should().Be(ChampionClass.Mage);
    }

    [Fact]
    public void Un_override_sin_rol_aplica_a_todos_los_roles_y_el_del_rol_tiene_precedencia()
    {
        var catalogo = new ChampionClassCatalog(Campeones,
        [
            new ChampionClassOverride(Pantheon, null, ChampionClass.Assassin),
            new ChampionClassOverride(Pantheon, Role.Support, ChampionClass.Tank),
        ]);

        catalogo.ClassOf(Pantheon, Role.Top).Should().Be(ChampionClass.Assassin);
        catalogo.ClassOf(Pantheon, Role.Support).Should().Be(ChampionClass.Tank);
    }

    [Fact]
    public void Un_campeon_desconocido_no_tiene_clase_salvo_que_tenga_override()
    {
        var catalogo = new ChampionClassCatalog(Campeones, [new ChampionClassOverride(9999, Role.Support, ChampionClass.Support)]);

        catalogo.ClassOf(1, Role.Mid).Should().BeNull();
        catalogo.ClassOf(9999, Role.Support).Should().Be(ChampionClass.Support);
    }

    [Fact]
    public void Devuelve_el_nombre_visible_o_null_si_el_campeon_no_esta()
    {
        var catalogo = new ChampionClassCatalog(Campeones, []);

        catalogo.NameOf(Brand).Should().Be("Brand");
        catalogo.NameOf(999).Should().BeNull();
    }

    [Fact]
    public void No_admite_dos_overrides_para_el_mismo_campeon_y_rol()
    {
        var accion = () => new ChampionClassCatalog(Campeones,
        [
            new ChampionClassOverride(Brand, Role.Support, ChampionClass.Support),
            new ChampionClassOverride(Brand, Role.Support, ChampionClass.Mage),
        ]);

        accion.Should().Throw<LeagueOfKnowledge.Domain.Common.DomainValidationException>()
            .Which.Code.Should().Be("ChampionClassCatalog.OverrideDuplicado");
    }
}
