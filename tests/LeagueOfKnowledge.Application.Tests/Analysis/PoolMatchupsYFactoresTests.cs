using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Tests.Analysis;

public class FactoresDeVictoriaEnElReporteTests : ConsultaDeAnalisis
{
    private Task<RoleReportDto> Consultar(Role rol) =>
        new GetRoleReportHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetRoleReportQuery(Cuenta.Id, rol, AnalysisFilter.All), CancellationToken.None);

    private void AgregarConOro(int cantidad, bool ganadas, int oroAl15) =>
        Agregar(cantidad, Role.Mid, ganadas ? cantidad : 0, ajuste: p => p.ConTimeline(t => t with { GoldAt15 = oroAl15 }));

    [Fact]
    public async Task Incluye_los_factores_de_victoria_del_rol_con_su_explicacion()
    {
        AgregarConOro(5, true, 6000);
        AgregarConOro(5, true, 6100);
        AgregarConOro(5, false, 4800);
        AgregarConOro(5, false, 4900);

        var factores = (await Consultar(Role.Mid)).WinFactors;

        (factores.Wins, factores.Losses, factores.IsSampleSufficient).Should().Be((10, 10, true));
        var oro = factores.Factors[0];
        (oro.Metric, oro.IsLaneDiff, oro.IsRelevant).Should().Be((MetricId.GoldAt15, true, true));
        (oro.WinMean, oro.LossMean).Should().Be((850, -350));
        oro.MetricName.Should().Be("oro al minuto 15");
        factores.Explanation.Should().StartWith("En mid, cuando ganás sacás +850 de oro al minuto 15 sobre tu rival; cuando perdés, −350.");
    }

    [Fact]
    public async Task Sin_8_victorias_y_8_derrotas_lo_informa_sin_factores()
    {
        Agregar(5, Role.Mid, 3);

        var factores = (await Consultar(Role.Mid)).WinFactors;

        factores.IsSampleSufficient.Should().BeFalse();
        (factores.RequiredWins, factores.RequiredLosses).Should().Be((8, 8));
        factores.Factors.Should().BeEmpty();
        factores.Explanation.Should().Contain("hacen falta al menos 8");
    }
}
