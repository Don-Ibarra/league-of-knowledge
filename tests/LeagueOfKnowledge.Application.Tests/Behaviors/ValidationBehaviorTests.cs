using FluentAssertions;
using FluentValidation;
using LeagueOfKnowledge.Application.Behaviors;
using MediatR;
using NSubstitute;

namespace LeagueOfKnowledge.Application.Tests.Behaviors;

public class ValidationBehaviorTests
{
    public sealed record PedidoDePrueba(string Nombre) : IRequest<string>;

    private readonly RequestHandlerDelegate<string> _siguiente = Substitute.For<RequestHandlerDelegate<string>>();

    public ValidationBehaviorTests()
    {
        _siguiente().Returns("respuesta del handler");
    }

    [Fact]
    public async Task Ejecuta_el_handler_cuando_no_hay_validadores()
    {
        var behavior = new ValidationBehavior<PedidoDePrueba, string>([]);

        var respuesta = await behavior.Handle(new PedidoDePrueba(""), _siguiente, CancellationToken.None);

        respuesta.Should().Be("respuesta del handler");
    }

    [Fact]
    public async Task Ejecuta_el_handler_cuando_el_pedido_es_valido()
    {
        var behavior = new ValidationBehavior<PedidoDePrueba, string>([ValidadorDeNombre()]);

        var respuesta = await behavior.Handle(new PedidoDePrueba("Faker"), _siguiente, CancellationToken.None);

        respuesta.Should().Be("respuesta del handler");
    }

    [Fact]
    public async Task Rechaza_el_pedido_invalido_sin_ejecutar_el_handler()
    {
        var behavior = new ValidationBehavior<PedidoDePrueba, string>([ValidadorDeNombre()]);

        var accion = () => behavior.Handle(new PedidoDePrueba(""), _siguiente, CancellationToken.None);

        var error = await accion.Should().ThrowAsync<ValidationException>();
        error.Which.Errors.Should().ContainSingle(falla => falla.PropertyName == nameof(PedidoDePrueba.Nombre));
        await _siguiente.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Junta_los_errores_de_todos_los_validadores()
    {
        var conTag = new InlineValidator<PedidoDePrueba>();
        conTag.RuleFor(pedido => pedido.Nombre).Must(nombre => nombre.Contains('#')).WithMessage("Falta el tag.");
        var behavior = new ValidationBehavior<PedidoDePrueba, string>([ValidadorDeNombre(), conTag]);

        var accion = () => behavior.Handle(new PedidoDePrueba(""), _siguiente, CancellationToken.None);

        var error = await accion.Should().ThrowAsync<ValidationException>();
        error.Which.Errors.Should().HaveCount(2)
            .And.ContainSingle(falla => falla.ErrorMessage == "Falta el tag.");
    }

    private static InlineValidator<PedidoDePrueba> ValidadorDeNombre()
    {
        var validador = new InlineValidator<PedidoDePrueba>();
        validador.RuleFor(pedido => pedido.Nombre).NotEmpty();
        return validador;
    }
}
