using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace XRObserver.Samples.FixedCamera
{
    // Local sample transport only. Keep the latest complete image/pose pair.
    sealed class FixedCameraFeed : IDisposable
    {
        internal sealed class Packet
        {
            public string Metadata;
            public byte[] Jpeg;
            public int Generation;
        }

        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        readonly Thread worker;
        readonly object gate = new object();
        TcpClient connection;
        Packet pending;
        int generation;

        public FixedCameraFeed(int port)
        {
            worker = new Thread(() => Run(port)) { IsBackground = true, Name = "Fixed camera sample" };
            worker.Start();
        }

        public Packet TakeLatest() => Interlocked.Exchange(ref pending, null);
        public int Generation => Volatile.Read(ref generation);

        void Run(int port)
        {
            var token = cancellation.Token;
            while (!token.IsCancellationRequested)
            {
                using (var client = new TcpClient(AddressFamily.InterNetwork))
                {
                    lock (gate)
                    {
                        if (token.IsCancellationRequested) return;
                        connection = client;
                    }
                    try
                    {
                        client.Connect(IPAddress.Loopback, port);
                        client.ReceiveTimeout = 1500;
                        using var stream = client.GetStream();
                        var header = new byte[8];
                        while (!token.IsCancellationRequested)
                        {
                            ReadExactly(stream, header);
                            int metadataSize = ReadSize(header, 0, 4096);
                            int imageSize = ReadSize(header, 4, 8 * 1024 * 1024);
                            var metadata = new byte[metadataSize];
                            var image = new byte[imageSize];
                            ReadExactly(stream, metadata);
                            ReadExactly(stream, image);
                            Interlocked.Exchange(ref pending, new Packet
                            {
                                Metadata = Encoding.UTF8.GetString(metadata),
                                Jpeg = image,
                                Generation = Generation
                            });
                        }
                    }
                    catch (SocketException) { }
                    catch (IOException) { }
                    catch (ObjectDisposedException) { }
                    finally
                    {
                        lock (gate) connection = null;
                        Interlocked.Increment(ref generation);
                        Interlocked.Exchange(ref pending, null);
                    }
                }
                if (token.WaitHandle.WaitOne(250)) return;
            }
        }

        static int ReadSize(byte[] header, int offset, int maximum)
        {
            int length = header[offset] << 24 | header[offset + 1] << 16 |
                header[offset + 2] << 8 | header[offset + 3];
            if (length <= 0 || length > maximum) throw new IOException("Invalid fixed camera packet length");
            return length;
        }

        static void ReadExactly(Stream stream, byte[] data)
        {
            int offset = 0;
            while (offset < data.Length)
            {
                int read = stream.Read(data, offset, data.Length - offset);
                if (read == 0) throw new EndOfStreamException();
                offset += read;
            }
        }

        public void Dispose()
        {
            cancellation.Cancel();
            lock (gate) connection?.Close();
            worker.Join();
            cancellation.Dispose();
        }
    }
}
