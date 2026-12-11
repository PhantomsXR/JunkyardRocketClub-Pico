using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace JunkyardRocketClub.Multiplayer
{
    internal sealed class HeightPublicMatch
    {
        internal const string Queue = "jrc-public";
        internal const string VersionProperty = "compatibility";
        internal readonly ISession Session;
        internal readonly HeightRelayRoomTransport Transport;
        internal readonly int AssignedPlayers;
        readonly string initialHost;
        Task leaving;

        internal HeightPublicMatch(ISession session, HeightRelayRoomTransport transport, int assignedPlayers)
        {
            Session = session;
            Transport = transport;
            AssignedPlayers = assignedPlayers;
            initialHost = session.Host;
        }

        internal bool HostChanged => Session.Host != initialHost;

        internal static async Task<HeightPublicMatch> Find(HeightOnlineRankingSource identity, string signature, bool tabletop, CancellationToken cancellation)
        {
            if (identity == null || !identity.Configured)
                throw new InvalidOperationException("公开匹配尚未连接到本游戏的 Unity 服务");
            string compatibility = CompatibilityKey(signature, tabletop);
            await identity.EnsureReadyAsync();
            cancellation.ThrowIfCancellationRequested();

            var transport = new HeightRelayRoomTransport();
            ISession session = null;
            try
            {
                var ticket = new MatchmakerOptions { QueueName = Queue };
                ticket.PlayerProperties.Add(VersionProperty, new PlayerProperty(compatibility));
                session = await MultiplayerService.Instance.MatchmakeSessionAsync(ticket, Options(transport), cancellation);
                cancellation.ThrowIfCancellationRequested();
                var assigned = session.GetMatchmakingResults()?.MatchProperties?.Players?.Count ?? 0;
                if (assigned < 2 || assigned > 4 || session.IsHost != transport.IsHost)
                    throw new InvalidOperationException("公开匹配返回了无效的房间，请重试");
                return new HeightPublicMatch(session, transport, assigned);
            }
            catch
            {
                transport.Dispose();
                if (session != null) await LeaveSession(session);
                throw;
            }
        }

        static string CompatibilityKey(string signature, bool tabletop)
        {
#if JRC_QUEST
            const string device = "quest";
#elif JRC_ROKID
            const string device = "rokid";
#elif JRC_PICO
            const string device = "pico";
#else
            string device = tabletop ? "xr" : WorkshopPlatform.TouchControls ? "mobile" : "desktop";
#endif
            // Matchmaker already compares this field for all players in a proposed room.
            return "public-v2/" + device + "/" + signature;
        }

        internal static SessionOptions Options(HeightRelayRoomTransport transport)
            => new SessionOptions { MaxPlayers = 4, IsPrivate = true, Type = Queue }
                .WithRelayNetwork()
                .WithNetworkOptions(new NetworkOptions { RelayProtocol = RelayProtocol.DTLS })
                .WithNetworkHandler(transport);

        internal Task Leave()
        {
            Transport.Dispose();
            return leaving ??= LeaveSession(Session);
        }

        static async Task LeaveSession(ISession session)
        {
            try { await session.LeaveAsync(); }
            catch (Exception error) { Debug.LogWarning("Public session cleanup: " + error.GetType().Name); }
        }
    }
}
