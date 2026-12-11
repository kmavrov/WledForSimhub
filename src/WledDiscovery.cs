// Finding WLED devices on the network and asking them who they are.
//
// These are the only requests the plugin sends to devices besides the realtime frames:
// an mDNS query for discovery, and one HTTP GET of /json/info per device for its name
// and LED count. Both happen only when the user presses a button.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace WledForSimHub
{
    public class WledInfo
    {
        public string Host;
        public string Name;
        public int LedCount;
        public int UdpPort;
    }

    public static class WledDiscovery
    {
        /// <summary>Reads name and LED count from the device's JSON API. Throws on failure.</summary>
        public static WledInfo FetchInfo(string host)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://" + host.Trim() + "/json/info");
            req.Timeout = 3000;
            req.ReadWriteTimeout = 3000;
            req.Proxy = null;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader reader = new StreamReader(resp.GetResponseStream()))
            {
                JObject json = JObject.Parse(reader.ReadToEnd());
                WledInfo info = new WledInfo();
                info.Host = host.Trim();
                info.Name = (string)json["name"] ?? "WLED";
                JToken leds = json["leds"];
                info.LedCount = leds != null && leds["count"] != null ? (int)leds["count"] : 30;
                info.UdpPort = json["udpport"] != null ? (int)json["udpport"] : 21324;
                return info;
            }
        }

        /// <summary>
        /// Finds WLED devices on the local network through mDNS (_wled._tcp). WLED only
        /// answers on the mDNS multicast group, so we share port 5353 and join the group.
        /// </summary>
        public static List<WledInfo> Discover(int listenMs)
        {
            byte[] query = BuildQuery();
            IPAddress group = IPAddress.Parse("224.0.0.251");
            IPEndPoint mdns = new IPEndPoint(group, 5353);
            HashSet<string> responders = new HashSet<string>();

            List<IPAddress> locals = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                            locals.Add(ua.Address);
                    }
                }
            }
            catch (Exception)
            {
            }

            Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Bind(new IPEndPoint(IPAddress.Any, 5353));

                // Join and query on every interface; fall back to the default one.
                int joined = 0;
                foreach (IPAddress local in locals)
                {
                    try
                    {
                        socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(group, local));
                        socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, local.GetAddressBytes());
                        socket.SendTo(query, mdns);
                        joined++;
                    }
                    catch (Exception)
                    {
                    }
                }
                if (joined == 0)
                {
                    socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(group));
                    socket.SendTo(query, mdns);
                }

                byte[] buffer = new byte[9000];
                int deadline = Environment.TickCount + listenMs;
                while (Environment.TickCount - deadline < 0)
                {
                    if (!socket.Poll(100000, SelectMode.SelectRead)) continue;
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n = socket.ReceiveFrom(buffer, ref from);
                    // Only responses (QR bit) that mention the WLED service.
                    if (n > 12 && (buffer[2] & 0x80) != 0 && Contains(buffer, n, "_wled"))
                        responders.Add(((IPEndPoint)from).Address.ToString());
                }
            }
            finally
            {
                try { socket.Close(); } catch (Exception) { }
            }

            List<WledInfo> found = new List<WledInfo>();
            foreach (string ip in responders)
            {
                try
                {
                    found.Add(FetchInfo(ip));
                }
                catch (Exception)
                {
                    // Answered mDNS but is not a reachable WLED device: skip it.
                }
            }
            return found;
        }

        private static bool Contains(byte[] data, int length, string text)
        {
            for (int i = 0; i + text.Length <= length; i++)
            {
                int j = 0;
                while (j < text.Length && data[i + j] == text[j]) j++;
                if (j == text.Length) return true;
            }
            return false;
        }

        private static byte[] BuildQuery()
        {
            List<byte> q = new List<byte>();
            q.AddRange(new byte[] { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 });
            foreach (string label in new[] { "_wled", "_tcp", "local" })
            {
                q.Add((byte)label.Length);
                q.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
            }
            q.Add(0);
            q.AddRange(new byte[] { 0, 12 });      // PTR
            q.AddRange(new byte[] { 0, 1 });  // IN
            return q.ToArray();
        }
    }
}
