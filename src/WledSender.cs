// Sending frames to WLED.
//
// WLED's UDP realtime protocol: while frames keep arriving, the strip shows exactly
// what is sent; when they stop, WLED goes back to whatever it was doing. So the plugin
// never has to save or restore anything on the device.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace WledForSimHub
{
    /// <summary>Where the Renderer sends frames. The real one is WledSender; the tests use a fake.</summary>
    public interface IStripSender
    {
        /// <summary>Sends one frame for a whole strip.</summary>
        /// <param name="rgb">3 bytes per LED.</param>
        /// <param name="timeoutSeconds">WLED leaves realtime mode this long after the last frame.</param>
        bool SendFrame(WledDeviceSettings device, byte[] rgb, int ledCount, byte timeoutSeconds);

        /// <summary>Asks WLED to leave realtime mode now instead of waiting for the timeout.</summary>
        void Release(WledDeviceSettings device);
    }

    /// <summary>
    /// Talks to WLED using its UDP realtime protocol (DRGB / DNRGB). While packets keep
    /// arriving the strip shows exactly what we send; when we stop, WLED falls back to
    /// whatever it was doing before, so there is no state to save or restore.
    /// </summary>
    public sealed class WledSender : IStripSender, IDisposable
    {
        private const int MaxLedsDrgb = 490;
        private const int MaxLedsDnrgb = 489;

        private class Endpoint
        {
            public IPEndPoint Address;
            public int RetryAtTick;
        }

        private readonly UdpClient _udp = new UdpClient(AddressFamily.InterNetwork);
        private readonly Dictionary<string, Endpoint> _endpoints = new Dictionary<string, Endpoint>();

        /// <summary>Sends one full frame. rgb holds 3 bytes per LED.</summary>
        public bool SendFrame(WledDeviceSettings device, byte[] rgb, int ledCount, byte timeoutSeconds)
        {
            IPEndPoint ep = Resolve(device);
            if (ep == null) return false;
            try
            {
                if (ledCount <= MaxLedsDrgb)
                {
                    byte[] packet = new byte[2 + ledCount * 3];
                    packet[0] = 2; // DRGB
                    packet[1] = timeoutSeconds;
                    Buffer.BlockCopy(rgb, 0, packet, 2, ledCount * 3);
                    _udp.Send(packet, packet.Length, ep);
                }
                else
                {
                    for (int start = 0; start < ledCount; start += MaxLedsDnrgb)
                    {
                        int n = Math.Min(MaxLedsDnrgb, ledCount - start);
                        byte[] packet = new byte[4 + n * 3];
                        packet[0] = 4; // DNRGB
                        packet[1] = timeoutSeconds;
                        packet[2] = (byte)(start >> 8);
                        packet[3] = (byte)(start & 0xFF);
                        Buffer.BlockCopy(rgb, start * 3, packet, 4, n * 3);
                        _udp.Send(packet, packet.Length, ep);
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Asks WLED to leave realtime mode now instead of waiting for the timeout.</summary>
        public void Release(WledDeviceSettings device)
        {
            IPEndPoint ep = Resolve(device);
            if (ep == null) return;
            try
            {
                byte[] packet = { 2, 0 };
                _udp.Send(packet, packet.Length, ep);
                _udp.Send(packet, packet.Length, ep);
            }
            catch (Exception)
            {
            }
        }

        private IPEndPoint Resolve(WledDeviceSettings device)
        {
            string host = (device.Host ?? "").Trim();
            if (host.Length == 0) return null;
            string key = host + ":" + device.Port;
            Endpoint entry;
            if (_endpoints.TryGetValue(key, out entry))
            {
                if (entry.Address != null) return entry.Address;
                if (Environment.TickCount - entry.RetryAtTick < 0) return null;
            }
            entry = new Endpoint();
            _endpoints[key] = entry;
            try
            {
                IPAddress ip;
                if (!IPAddress.TryParse(host, out ip))
                {
                    ip = null;
                    foreach (IPAddress candidate in Dns.GetHostAddresses(host))
                    {
                        if (candidate.AddressFamily == AddressFamily.InterNetwork) { ip = candidate; break; }
                    }
                }
                if (ip != null && ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    entry.Address = new IPEndPoint(ip, device.Port);
                }
            }
            catch (Exception)
            {
            }
            if (entry.Address == null) entry.RetryAtTick = Environment.TickCount + 10000;
            return entry.Address;
        }

        public void Dispose()
        {
            try { _udp.Close(); } catch (Exception) { }
        }
    }
}
