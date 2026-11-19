using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Multiplayer;

namespace JunkyardRocketClub.Multiplayer
{
    internal sealed class HeightRelayRoomTransport : INetworkHandler, IDisposable
    {
        const int MaxFrame = 6 * 1024 * 1024;
        const int GuestFrame = 64 * 1024;
        const int Fragment = 1024;
        const int Header = 8;
        readonly List<Channel> channels = new List<Channel>(4);
        readonly Queue<IHeightRoomChannel> accepted = new Queue<IHeightRoomChannel>(4);
        NetworkDriver driver;
        NetworkPipeline reliable;
        NetworkEndpoint endpoint;
        Channel client;
        bool? hostingRole;

        internal bool IsHost => hostingRole == true;
        internal bool TryAccept(out IHeightRoomChannel channel) => accepted.TryDequeue(out channel);

        public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

        public async Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellation)
        {
            if (configuration.Type != NetworkType.Relay || configuration.Role == NetworkRole.Server)
                throw new InvalidOperationException("公开房间需要玩家托管的 Relay 会话");

            bool host = configuration.Role == NetworkRole.Host;
            if (hostingRole.HasValue && hostingRole.Value != host)
                throw new InvalidOperationException("公开房间的原房主已离开");
            hostingRole = host;
            Dispose();

            try
            {
                // MPS populates RelayServerData with the joining allocation for a single-driver client.
                var relay = configuration.RelayServerData;
                endpoint = relay.Endpoint;
                var settings = new NetworkSettings();
                try
                {
                    settings.WithRelayParameters(ref relay);
                    settings.WithReliableStageParameters(windowSize: 64);
                    driver = NetworkDriver.Create(settings);
                }
                finally { settings.Dispose(); }
                reliable = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
                if (host)
                {
                    if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || driver.Listen() != 0)
                        throw new IOException("无法启动 Relay 房间");
                }
                else Connect();

                var timer = Stopwatch.StartNew();
                while (true)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (!driver.IsCreated) throw new OperationCanceledException();
                    Tick();
                    var status = driver.GetRelayConnectionStatus();
                    if (status == RelayConnectionStatus.AllocationInvalid || (!host && client.Closed))
                        throw new IOException("Relay 房间连接失败");
                    if (host ? status == RelayConnectionStatus.Established : client.Ready) return;
                    if (timer.Elapsed.TotalSeconds > 14) throw new TimeoutException("Relay 房间连接超时");
                    await Task.Yield();
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public Task StopAsync()
        {
            Dispose();
            return Task.CompletedTask;
        }

        Channel Connect()
        {
            var link = driver.Connect(endpoint);
            if (!link.IsCreated) throw new IOException("Relay 无法连接房主");
            client = new Channel(this, link, MaxFrame);
            channels.Add(client);
            return client;
        }

        internal async Task<IHeightRoomChannel> OpenClient(CancellationToken cancellation)
        {
            var timer = Stopwatch.StartNew();
            Channel candidate = null;
            try
            {
                // Matchmaker can return a guest session before the host publishes its Relay allocation.
                while (timer.Elapsed.TotalSeconds < 22)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (IsHost) break;
                    if (driver.IsCreated)
                    {
                        candidate ??= client != null && !client.Closed ? client : Connect();
                        if (candidate.Closed) break;
                        if (candidate.Ready) return candidate;
                    }
                    await Task.Yield();
                }
                throw new IOException("Relay 无法连接房主");
            }
            catch
            {
                candidate?.Dispose();
                throw;
            }
        }

        internal void Tick()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            while (IsHost)
            {
                var link = driver.Accept();
                if (!link.IsCreated) break;
                if (channels.Count >= 6)
                {
                    driver.Disconnect(link);
                    continue;
                }
                var peer = new Channel(this, link, GuestFrame) { Ready = true };
                channels.Add(peer);
                accepted.Enqueue(peer);
            }

            for (int i = channels.Count - 1; i >= 0; i--)
            {
                var channel = channels[i];
                channel.Pump();
                if (channel.Closed) channels.RemoveAt(i);
            }
        }

        public void Dispose()
        {
            foreach (var channel in channels) channel.Dispose();
            channels.Clear();
            accepted.Clear();
            if (driver.IsCreated)
            {
                driver.ScheduleUpdate().Complete();
                driver.Dispose();
                driver = default;
            }
        }

        sealed class Channel : IHeightRoomChannel
        {
            sealed class Outgoing
            {
                internal NativeArray<byte> Bytes;
                internal int Offset;
                internal readonly TaskCompletionSource<bool> Completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            readonly HeightRelayRoomTransport transport;
            readonly NetworkConnection link;
            readonly int receiveLimit;
            readonly Queue<Outgoing> outgoing = new Queue<Outgoing>();
            readonly Queue<byte[]> incoming = new Queue<byte[]>();
            NativeArray<byte> partial;
            int received, pendingBytes, queuedBytes;

            internal Channel(HeightRelayRoomTransport transport, NetworkConnection link, int receiveLimit)
            {
                this.transport = transport;
                this.link = link;
                this.receiveLimit = receiveLimit;
            }

            internal bool Ready;
            public bool Closed { get; private set; }
            public string Error { get; private set; }

            public Task Send(string message)
            {
                if (Closed) return Task.FromException(new IOException("房间连接已断开"));
                int length = Encoding.UTF8.GetByteCount(message);
                if (length == 0 || length > MaxFrame) return Task.FromException(new InvalidDataException("房间消息大小无效"));
                if (outgoing.Count >= 16 || pendingBytes + length > MaxFrame * 2)
                {
                    Close("Relay 发送队列已满");
                    return Task.FromException(new IOException(Error));
                }

                var packet = new Outgoing { Bytes = new NativeArray<byte>(Encoding.UTF8.GetBytes(message), Allocator.Persistent) };
                pendingBytes += length;
                outgoing.Enqueue(packet);
                return packet.Completion.Task;
            }

            public bool TryReceive(out string message)
            {
                message = null;
                if (!incoming.TryDequeue(out var bytes)) return false;
                queuedBytes -= bytes.Length;
                message = Encoding.UTF8.GetString(bytes);
                return true;
            }

            internal void Pump()
            {
                while (!Closed)
                {
                    switch (transport.driver.PopEventForConnection(link, out var reader))
                    {
                        case NetworkEvent.Type.Connect: Ready = true; break;
                        case NetworkEvent.Type.Data: Read(reader); break;
                        case NetworkEvent.Type.Disconnect: Close("Relay 对端已断开", false); return;
                        default: if (Ready) Flush(); return;
                    }
                }
            }

            void Read(DataStreamReader reader)
            {
                int count = reader.Length - Header;
                if (count <= 0 || count > Fragment)
                {
                    Close("Relay 数据片大小无效");
                    return;
                }

                int length = reader.ReadInt();
                int offset = reader.ReadInt();
                if (length <= 0 || length > receiveLimit || offset != received || count > length - offset ||
                    (partial.IsCreated && partial.Length != length))
                {
                    Close("Relay 数据片顺序或大小无效");
                    return;
                }

                if (!partial.IsCreated) partial = new NativeArray<byte>(length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                reader.ReadBytes(partial.GetSubArray(offset, count));
                received += count;
                if (received != length) return;

                if (incoming.Count >= 32 || queuedBytes + length > receiveLimit * 2)
                {
                    Close("Relay 接收队列已满");
                    return;
                }
                incoming.Enqueue(partial.ToArray());
                queuedBytes += length;
                partial.Dispose();
                partial = default;
                received = 0;
            }

            void Flush()
            {
                for (int i = 0; i < 32 && outgoing.TryPeek(out var message); i++)
                {
                    int length = message.Bytes.Length;
                    int count = Math.Min(Fragment, length - message.Offset);
                    int status = transport.driver.BeginSend(transport.reliable, link, out var writer, Header + count);
                    if (status == 0)
                    {
                        writer.WriteInt(length);
                        writer.WriteInt(message.Offset);
                        writer.WriteBytes(message.Bytes.GetSubArray(message.Offset, count));
                        status = transport.driver.EndSend(writer);
                    }
                    if (status == (int)Unity.Networking.Transport.Error.StatusCode.NetworkSendQueueFull) return;
                    if (status < 0)
                    {
                        Close("Relay 发送连接已断开");
                        return;
                    }
                    message.Offset += count;
                    if (message.Offset != length) continue;
                    outgoing.Dequeue();
                    pendingBytes -= length;
                    message.Bytes.Dispose();
                    message.Completion.TrySetResult(true);
                }
            }

            void Close(string error, bool disconnect = true)
            {
                if (Closed) return;
                Closed = true;
                Error = error;
                if (disconnect && transport.driver.IsCreated) transport.driver.Disconnect(link);
                if (partial.IsCreated) partial.Dispose();
                while (outgoing.TryDequeue(out var message))
                {
                    message.Bytes.Dispose();
                    message.Completion.TrySetException(new IOException(error));
                }
                incoming.Clear();
            }

            public void Dispose() => Close("Relay 房间已关闭");
        }
    }
}
