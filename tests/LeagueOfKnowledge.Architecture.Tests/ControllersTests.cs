using System.Reflection;
using FluentAssertions;
using LeagueOfKnowledge.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;

namespace LeagueOfKnowledge.Architecture.Tests;

public class ControllersTests
{
    private static readonly IReadOnlyList<Type> Controllers = Capas.Api.GetTypes()
        .Where(tipo => typeof(ControllerBase).IsAssignableFrom(tipo) && !tipo.IsAbstract)
        .ToList();

    [Fact]
    public void Los_controllers_no_dependen_de_EF_Core_ni_de_la_persistencia()
    {
        var resultado = Types.InAssembly(Capas.Api)
            .That().Inherit(typeof(ControllerBase))
            .ShouldNot()
            .HaveDependencyOnAny(Capas.EntityFrameworkCore, $"{Capas.InfrastructureNamespace}.Persistence")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Capas.Describir(resultado));
    }

    [Fact]
    public void Los_controllers_no_exponen_tipos_de_Domain_en_sus_metodos_publicos()
    {
        var violaciones = Controllers
            .SelectMany(controller => TiposDeDominioExpuestos(controller)
                .Select(tipo => $"{controller.Name} expone {tipo.FullName}"))
            .ToList();

        violaciones.Should().BeEmpty();
    }

    [Fact]
    public void La_deteccion_de_tipos_de_dominio_encuentra_tipos_anidados_en_genericos()
    {
        TiposDeDominioExpuestos(typeof(ControllerQueExponeDominio))
            .Should().Contain(typeof(DomainException));
    }

    private static IEnumerable<Type> TiposDeDominioExpuestos(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(metodo => metodo.GetParameters().Select(p => p.ParameterType).Append(metodo.ReturnType))
            .SelectMany(Desplegar)
            .Where(tipo => tipo.Assembly == Capas.Domain)
            .Distinct();

    // Recorre Task<ActionResult<IEnumerable<T>>>, arrays y nullables hasta llegar a los tipos concretos.
    private static IEnumerable<Type> Desplegar(Type tipo)
    {
        yield return tipo;

        var internos = tipo.HasElementType ? [tipo.GetElementType()!] : tipo.GetGenericArguments();
        foreach (var interno in internos.SelectMany(Desplegar))
        {
            yield return interno;
        }
    }

    private sealed class ControllerQueExponeDominio : ControllerBase
    {
        public Task<ActionResult<List<DomainException[]>>> Obtener() => throw new NotSupportedException();
    }
}
