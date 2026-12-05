using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Builders;

/// <summary>
/// Partida sintética válida por defecto: Flex, parche 16.22, 30 minutos, con timeline, los 5 roles en
/// cada equipo (azul 1–5, rojo 6–10) y la cuenta analizada en el equipo azul jugando mid y ganando.
/// </summary>
public sealed class MatchBuilder
{
    public static readonly PuuidHash CuentaHash = PuuidHash.From(new Puuid(new string('c', Puuid.Length)));
    public static readonly DateTimeOffset FechaBase = new(2026, 11, 2, 20, 0, 0, TimeSpan.Zero);

    private static readonly Role[] RolesEnOrden = [Role.Top, Role.Jungle, Role.Mid, Role.Bottom, Role.Support];
    private static long _siguienteId = 1_000_000;

    private readonly ParticipantBuilder[] _participantes;
    private string _id = $"LA2_{Interlocked.Increment(ref _siguienteId)}";
    private Queue _cola = Queue.Flex;
    private string _parche = "16.22.1";
    private DateTimeOffset _inicio = FechaBase;
    private TimeSpan _duracion = TimeSpan.FromMinutes(30);
    private bool _rendicionTemprana;
    private bool _conTimeline = true;
    private Role _rolCuenta = Role.Mid;
    private bool _ganaCuenta = true;

    private MatchBuilder()
    {
        _participantes = Enumerable.Range(1, 10)
            .Select(id => new ParticipantBuilder(id, id <= 5 ? TeamSide.Blue : TeamSide.Red, RolesEnOrden[(id - 1) % 5]))
            .ToArray();
        Cuenta.ConHash(CuentaHash);
    }

    public static MatchBuilder Nueva() => new();

    public MatchBuilder ConId(string id)
    {
        _id = id;
        return this;
    }

    public MatchBuilder EnCola(Queue cola)
    {
        _cola = cola;
        return this;
    }

    public MatchBuilder ConParche(string gameVersion)
    {
        _parche = gameVersion;
        return this;
    }

    public MatchBuilder Empezada(DateTimeOffset inicio)
    {
        _inicio = inicio;
        return this;
    }

    public MatchBuilder ConDuracion(TimeSpan duracion)
    {
        _duracion = duracion;
        return this;
    }

    public MatchBuilder Remake()
    {
        _rendicionTemprana = true;
        _duracion = TimeSpan.FromMinutes(3);
        return this;
    }

    public MatchBuilder SinTimeline()
    {
        _conTimeline = false;
        foreach (var participante in _participantes)
        {
            participante.SinTimeline();
        }

        return this;
    }

    /// <summary>Ubica a la cuenta en el equipo azul en el rol indicado.</summary>
    public MatchBuilder ConCuenta(Role rol, bool gana = true, Action<ParticipantBuilder>? ajuste = null)
    {
        Cuenta.ConHash(ParticipantBuilder.HashPorDefecto(Cuenta.ParticipantId));
        _rolCuenta = rol;
        _ganaCuenta = gana;
        Cuenta.ConHash(CuentaHash);
        ajuste?.Invoke(Cuenta);
        return this;
    }

    /// <summary>Ajusta al rival de línea de la cuenta (equipo rojo, mismo rol).</summary>
    public MatchBuilder ConRival(Action<ParticipantBuilder> ajuste)
    {
        ajuste(_participantes[5 + Array.IndexOf(RolesEnOrden, _rolCuenta)]);
        return this;
    }

    public MatchBuilder ConParticipante(int participantId, Action<ParticipantBuilder> ajuste)
    {
        ajuste(_participantes[participantId - 1]);
        return this;
    }

    public List<ParticipantPerformance> BuildParticipants()
    {
        return _participantes
            .Select(p => p.Build(gana: p.Equipo == TeamSide.Blue ? _ganaCuenta : !_ganaCuenta))
            .ToList();
    }

    public Match Build() => Match.Create(
        new MatchId(_id),
        _cola,
        PatchVersion.Parse(_parche),
        _inicio,
        _duracion,
        _rendicionTemprana,
        _conTimeline,
        BuildParticipants());

    private ParticipantBuilder Cuenta => _participantes[Array.IndexOf(RolesEnOrden, _rolCuenta)];
}
