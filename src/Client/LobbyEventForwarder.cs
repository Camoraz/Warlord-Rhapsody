using System;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Relays lobby events from the server-side bus to the client-side bus.
    ///
    /// There are two buses on purpose. The server bus belongs to whoever runs the authoritative
    /// services (the bridge and, later, the network relay subscribe to it) and dies with them. The
    /// client bus is what the UI and <see cref="SceneFlow"/> observe, and it lives as long as the
    /// app. Hosting today is just this forwarder; a guest will feed the client bus from the network
    /// instead, and nothing on the UI side changes.
    ///
    /// Events that only the server acts on are not forwarded (see <see cref="IsServerInternal"/>).
    /// </summary>
    public sealed class LobbyEventForwarder : IDisposable
    {
        private readonly IDisposable subscription;

        public LobbyEventForwarder(LobbyEventPublisher source, ILobbyEventPublisher target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (target == null) throw new ArgumentNullException(nameof(target));

            subscription = source.SubscribeAll(e =>
            {
                if (!IsServerInternal(e))
                    target.Publish(new[] { e });
            });
        }

        /// <summary>
        /// Requests that the Matches context answers. Clients learn the outcome from
        /// <see cref="MatchLinked"/> or <see cref="LobbyReopened"/>, never from these.
        /// </summary>
        public static bool IsServerInternal(ILobbyEvent e) =>
            e is LobbyStarted || e is LobbyResumeRequested;

        public void Dispose() => subscription.Dispose();
    }
}
