using FluentAssertions;
using LeagueOfKnowledge.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Memory;

namespace LeagueOfKnowledge.Api.IntegrationTests.Persistencia;

public class MemoryReportCacheTests
{
    private readonly MemoryReportCache _cache = new(new MemoryCache(new MemoryCacheOptions()));
    private readonly Guid _cuenta = Guid.NewGuid();
    private readonly Guid _otra = Guid.NewGuid();
    private int _calculos;

    private Task<int> Obtener(Guid cuenta, string clave = "summary") =>
        _cache.GetOrCreateAsync(cuenta, clave, _ => Task.FromResult(++_calculos), default);

    [Fact]
    public async Task Calcula_una_vez_por_cuenta_y_clave()
    {
        (await Obtener(_cuenta)).Should().Be(1);
        (await Obtener(_cuenta)).Should().Be(1);
        (await Obtener(_cuenta, "roles")).Should().Be(2);
        (await Obtener(_otra)).Should().Be(3);
    }

    [Fact]
    public async Task Invalidar_una_cuenta_descarta_solo_sus_reportes()
    {
        await Obtener(_cuenta);
        await Obtener(_otra);

        _cache.Invalidate(_cuenta);

        (await Obtener(_cuenta)).Should().Be(3);
        (await Obtener(_otra)).Should().Be(2);
    }

    [Fact]
    public async Task Invalidar_todo_descarta_los_reportes_de_todas_las_cuentas()
    {
        await Obtener(_cuenta);
        await Obtener(_otra);

        _cache.InvalidateAll();

        (await Obtener(_cuenta)).Should().Be(3);
        (await Obtener(_otra)).Should().Be(4);
    }

    [Fact]
    public async Task No_guarda_un_calculo_que_fallo()
    {
        var accion = () => _cache.GetOrCreateAsync<int>(_cuenta, "summary", _ => throw new InvalidOperationException(), default);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        (await Obtener(_cuenta)).Should().Be(1);
    }
}
