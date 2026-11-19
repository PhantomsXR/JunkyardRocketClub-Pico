using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using XRObserver.Transport;

namespace JunkyardRocketClub.Multiplayer
{
    internal interface IHeightRoomChannel : IDisposable
    {
        bool Closed { get; }
        string Error { get; }
        Task Send(string message);
        bool TryReceive(out string message);
    }

    internal sealed class HeightTlsRoomChannel : IHeightRoomChannel
    {
        readonly ObserverTlsConnection socket;

        internal HeightTlsRoomChannel(ObserverTlsConnection socket) => this.socket = socket;
        public bool Closed => socket.Closed;
        public string Error => socket.Error;
        public Task Send(string message) => socket.Send(message);
        public bool TryReceive(out string message) => socket.TryReceive(out message);
        public void Dispose() => socket.Dispose();
    }

    // The local host goes through the same message validation as guests.
    internal sealed class HeightLocalRoomChannel : IHeightRoomChannel
    {
        readonly Queue<string> incoming = new Queue<string>();
        HeightLocalRoomChannel other;

        public bool Closed { get; private set; }
        public string Error => null;

        internal static HeightLocalRoomChannel Pair(out HeightLocalRoomChannel host)
        {
            host = new HeightLocalRoomChannel();
            var client = new HeightLocalRoomChannel { other = host };
            host.other = client;
            return client;
        }

        public Task Send(string message)
        {
            if (Closed || other.Closed) return Task.FromException(new IOException("房间连接已断开"));
            if (other.incoming.Count >= 128) return Task.FromException(new IOException("房间接收队列已满"));
            other.incoming.Enqueue(message);
            return Task.CompletedTask;
        }

        public bool TryReceive(out string message) => incoming.TryDequeue(out message);

        public void Dispose()
        {
            if (Closed) return;
            Closed = other.Closed = true;
            incoming.Clear();
            other.incoming.Clear();
        }
    }
}
