using Google.GenAI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Infrastructure.Ai;

/// <summary>
/// El <see cref="IChatClient"/> del proveedor configurado, o null sin configuración (RF-14 CA6: <c>/ask</c> responde 503
/// y el resto de la API sigue igual). Un <see cref="IChatClient"/> registrado en DI tiene prioridad: así lo reemplazan los tests.
/// </summary>
internal sealed class ChatClientProvider : IDisposable
{
    private readonly Lazy<IChatClient?> _client;
    private bool _ownsClient;

    public ChatClientProvider(IServiceProvider services, IOptions<AiOptions> options) =>
        _client = new Lazy<IChatClient?>(() =>
        {
            if (services.GetService<IChatClient>() is { } registered)
            {
                return registered;
            }

            if (!options.Value.IsGeminiConfigured)
            {
                return null;
            }

            _ownsClient = true;
            return new Client(apiKey: options.Value.ApiKey).AsIChatClient(options.Value.Model);
        });

    public IChatClient? Client => _client.Value;

    public void Dispose()
    {
        if (_ownsClient)
        {
            _client.Value?.Dispose();
        }
    }
}
