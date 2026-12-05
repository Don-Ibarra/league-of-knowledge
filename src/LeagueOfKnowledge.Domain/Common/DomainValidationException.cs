namespace LeagueOfKnowledge.Domain.Common;

/// <summary>Un valor no cumple las invariantes de un value object o de una entidad.</summary>
public sealed class DomainValidationException(string code, string message) : DomainException(code, message);

/// <summary>Una operación no está permitida en el estado actual de un agregado.</summary>
public sealed class InvalidStateTransitionException(string code, string message) : DomainException(code, message);
