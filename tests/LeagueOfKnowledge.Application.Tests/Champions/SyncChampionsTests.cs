using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Champions;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Tests.Champions;

public class SyncChampionsTests
{
    private readonly IDataDragonClient _dataDragon = Substitute.For<IDataDragonClient>();
    private readonly IChampionRepository _campeones = Substitute.For<IChampionRepository>();
    private readonly IUnitOfWork _unidad = Substitute.For<IUnitOfWork>();
    private readonly CacheSinMemoria _cache = new();
    private IReadOnlyList<Champion> _guardados = [];

    public SyncChampionsTests()
    {
        _dataDragon.GetLatestVersionAsync(Arg.Any<CancellationToken>()).Returns("16.23.1");
        _dataDragon.GetChampionsAsync("16.23.1", Arg.Any<CancellationToken>()).Returns(
        [
            new DataDragonChampion(63, "Brand", "Brand", ["Mage"], "Brand.png"),
            new DataDragonChampion(80, "Pantheon", "Pantheon", ["Fighter", "Assassin"], "Pantheon.png"),
            new DataDragonChampion(950, "Nuevo", "Nuevo", ["Desconocido"], "Nuevo.png"),
        ]);
        _campeones.GetOverridesAsync(Arg.Any<CancellationToken>()).Returns([]);
        _campeones.UpsertAsync(Arg.Do<IReadOnlyList<Champion>>(c => _guardados = c), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private Task<SyncChampionsResult> Sincronizar() =>
        new SyncChampionsHandler(_dataDragon, _campeones, _unidad, _cache).Handle(new SyncChampionsCommand(), CancellationToken.None);

    [Fact]
    public async Task Guarda_los_campeones_de_la_version_vigente_con_la_clase_del_primer_tag()
    {
        var resultado = await Sincronizar();

        resultado.Version.Should().Be("16.23.1");
        _guardados.Select(c => (c.Name, c.Class)).Should().Contain([("Brand", ChampionClass.Mage), ("Pantheon", ChampionClass.Fighter)]);
        await _campeones.Received(1).UpsertAsync(Arg.Any<IReadOnlyList<Champion>>(), "16.23.1", Arg.Any<CancellationToken>());
        await _unidad.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Respeta_los_overrides_generales_de_clase()
    {
        _campeones.GetOverridesAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new ChampionClassOverride(80, null, ChampionClass.Assassin),
            new ChampionClassOverride(63, Role.Support, ChampionClass.Support),
        ]);

        await Sincronizar();

        _guardados.Single(c => c.Id == 80).Class.Should().Be(ChampionClass.Assassin);
        _guardados.Single(c => c.Id == 63).Class.Should().Be(ChampionClass.Mage, "el override por rol se aplica al analizar, no al guardar");
    }

    [Fact]
    public async Task Informa_los_campeones_sin_clase_conocida_ni_override_y_no_los_guarda()
    {
        var resultado = await Sincronizar();

        resultado.Saved.Should().Be(2);
        resultado.Skipped.Should().Equal("Nuevo");
        _guardados.Should().NotContain(c => c.Id == 950);
    }

    [Fact]
    public async Task Un_override_general_rescata_a_un_campeon_con_tag_desconocido()
    {
        _campeones.GetOverridesAsync(Arg.Any<CancellationToken>()).Returns([new ChampionClassOverride(950, null, ChampionClass.Tank)]);

        var resultado = await Sincronizar();

        resultado.Skipped.Should().BeEmpty();
        _guardados.Single(c => c.Id == 950).Class.Should().Be(ChampionClass.Tank);
    }

    [Fact]
    public async Task Invalida_todos_los_reportes_porque_cambian_las_clases()
    {
        await Sincronizar();

        _cache.InvalidacionesTotales.Should().Be(1);
    }
}
