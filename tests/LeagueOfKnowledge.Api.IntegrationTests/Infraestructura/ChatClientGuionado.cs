using Microsoft.Extensions.AI;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

/// <summary>
/// <see cref="IChatClient"/> simulado: cada vuelta responde lo que diga el guion, que recibe los mensajes acumulados
/// (incluidos los resultados de herramientas) y el número de vuelta. Guarda lo que recibió para inspeccionarlo.
/// </summary>
public sealed class ChatClientGuionado(Func<IReadOnlyList<ChatMessage>, int, ChatResponse> guion) : IChatClient
{
    public List<(IReadOnlyList<ChatMessage> Mensajes, ChatOptions? Opciones)> Pedidos { get; } = [];

    public static ChatResponse Texto(string texto) => new(new ChatMessage(ChatRole.Assistant, texto));

    public static ChatResponse Llamar(params (string Herramienta, Dictionary<string, object?> Argumentos)[] llamadas) =>
        new(new ChatMessage(
            ChatRole.Assistant,
            llamadas.Select((l, i) => (AIContent)new FunctionCallContent($"llamada-{Guid.NewGuid():N}-{i}", l.Herramienta, l.Argumentos)).ToList()));

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var mensajes = messages.ToList();
        lock (Pedidos)
        {
            Pedidos.Add((mensajes, options));
            return Task.FromResult(guion(mensajes, Pedidos.Count));
        }
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
