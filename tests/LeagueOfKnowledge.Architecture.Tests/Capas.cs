using System.Reflection;
using LeagueOfKnowledge.Application;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Infrastructure.Persistence;
using NetArchTest.Rules;

namespace LeagueOfKnowledge.Architecture.Tests;

internal static class Capas
{
    public const string DomainNamespace = "LeagueOfKnowledge.Domain";
    public const string ApplicationNamespace = "LeagueOfKnowledge.Application";
    public const string InfrastructureNamespace = "LeagueOfKnowledge.Infrastructure";
    public const string ApiNamespace = "LeagueOfKnowledge.Api";
    public const string EntityFrameworkCore = "Microsoft.EntityFrameworkCore";
    public const string HttpClient = "System.Net.Http";

    public static readonly Assembly Domain = typeof(DomainException).Assembly;
    public static readonly Assembly Application = typeof(DependencyInjection).Assembly;
    public static readonly Assembly Infrastructure = typeof(LeagueOfKnowledgeDbContext).Assembly;
    public static readonly Assembly Api = typeof(Program).Assembly;

    public static string Describir(TestResult resultado) =>
        resultado.IsSuccessful
            ? string.Empty
            : "tipos que violan la regla: " + string.Join(", ", resultado.FailingTypeNames ?? []);
}
