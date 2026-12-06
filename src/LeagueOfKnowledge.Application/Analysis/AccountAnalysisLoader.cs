using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Analysis;

public sealed record AccountAnalysis(
    TrackedAccount Account,
    IReadOnlyList<Match> Matches,
    SegmentationReport Report,
    ChampionClassCatalog Champions)
{
    /// <summary>Las partidas vistas desde la cuenta, incluidos los remakes: cada analizador decide qué excluye.</summary>
    public IReadOnlyList<AccountMatch> Games { get; } =
        Matches.Select(m => AccountMatch.Of(m, Account.PuuidHash)).OfType<AccountMatch>().ToList();
}

/// <summary>Carga lo que necesitan todas las consultas de análisis: la cuenta, sus partidas filtradas y la segmentación.</summary>
public sealed class AccountAnalysisLoader(IAccountRepository accounts, IMatchRepository matches, IChampionRepository champions)
{
    public async Task<AccountAnalysis> LoadAsync(Guid accountId, AnalysisFilter filter, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(accountId, cancellationToken)
            ?? throw new NotFoundException("la cuenta", accountId);
        var accountMatches = await matches.GetForAccountAsync(account.PuuidHash, filter.ToMatchFilter(), cancellationToken);
        var classes = await champions.GetClassCatalogAsync(cancellationToken);

        // El período ya se aplicó al filtrar en la base; la segmentación trabaja sobre todo lo cargado.
        var report = new Segmenter(SampleThresholds.Default).Segment(accountMatches, account.PuuidHash, classes.ClassOf);
        return new AccountAnalysis(account, accountMatches, report, classes);
    }
}
