using FluentAssertions;
using NetArchTest.Rules;

namespace LeagueOfKnowledge.Architecture.Tests;

public class DependenciasEntreCapasTests
{
    [Theory]
    [InlineData(Capas.ApplicationNamespace)]
    [InlineData(Capas.InfrastructureNamespace)]
    [InlineData(Capas.ApiNamespace)]
    [InlineData(Capas.EntityFrameworkCore)]
    [InlineData(Capas.HttpClient)]
    public void Domain_no_depende_de(string dependenciaProhibida)
    {
        var resultado = Types.InAssembly(Capas.Domain)
            .ShouldNot()
            .HaveDependencyOn(dependenciaProhibida)
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Capas.Describir(resultado));
    }

    [Theory]
    [InlineData(Capas.InfrastructureNamespace)]
    [InlineData(Capas.ApiNamespace)]
    [InlineData(Capas.EntityFrameworkCore)]
    [InlineData(Capas.HttpClient)]
    public void Application_no_depende_de(string dependenciaProhibida)
    {
        var resultado = Types.InAssembly(Capas.Application)
            .ShouldNot()
            .HaveDependencyOn(dependenciaProhibida)
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Capas.Describir(resultado));
    }

    [Fact]
    public void Domain_no_referencia_ensamblados_de_otras_capas_ni_de_infraestructura()
    {
        var referencias = Capas.Domain.GetReferencedAssemblies().Select(referencia => referencia.Name);

        referencias.Should().NotContain(nombre =>
            nombre!.StartsWith(Capas.ApplicationNamespace)
            || nombre.StartsWith(Capas.InfrastructureNamespace)
            || nombre.StartsWith(Capas.ApiNamespace)
            || nombre.StartsWith(Capas.EntityFrameworkCore));
    }

    [Fact]
    public void Application_solo_referencia_Domain_entre_los_proyectos_de_la_solucion()
    {
        var referenciasPropias = Capas.Application.GetReferencedAssemblies()
            .Select(referencia => referencia.Name)
            .Where(nombre => nombre!.StartsWith("LeagueOfKnowledge."));

        // Subconjunto y no igualdad: el compilador omite la referencia a Domain mientras Application no use sus tipos.
        referenciasPropias.Should().BeSubsetOf([Capas.DomainNamespace]);
    }

    // Control de las propias reglas: si NetArchTest dejara de detectar dependencias,
    // todos los tests de arriba pasarían en falso.
    [Fact]
    public void Las_reglas_detectan_una_dependencia_real_de_Infrastructure_sobre_EF_Core()
    {
        var resultado = Types.InAssembly(Capas.Infrastructure)
            .ShouldNot()
            .HaveDependencyOn(Capas.EntityFrameworkCore)
            .GetResult();

        resultado.IsSuccessful.Should().BeFalse();
    }
}
