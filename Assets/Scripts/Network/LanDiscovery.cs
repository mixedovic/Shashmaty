using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Shashmaty.Net
{
    public sealed class DiscoveredHost
    {
        public string Nick;
        public string RoomName;
        public string Address;
        public int Port;
        public DateTime LastSeenUtc;

        public string Key { get { return Address + ":" + Port; } }
    }

    /// <summary>
    /// Обнаружение комнат в локальной сети широковещательными UDP-маячками.
    /// Хост рассылает маячок раз в 0,75 с, клиенты слушают порт 47777.
    /// </summary>
    public sealed class LanDiscovery : IDisposable
    {
        public const int DiscoveryPort = 47777;
        private const string BeaconPrefix = "SHASHMATY_DISCOVERY|1|";
        private readonly ConcurrentDictionary<string, DiscoveredHost> _hosts =
            new ConcurrentDictionary<string, DiscoveredHost>();
        private UdpClient _listenerUdp;
        private UdpClient _advertiserUdp;
        private Thread _listenThread;
        private Thread _advertiseThread;
        private volatile bool _disposed;
        private string _advertiseNick;
        private string _advertiseRoomName;
        private int _advertisePort;

        public bool IsListening { get; private set; }
        public bool IsAdvertising { get; private set; }

        private LanDiscovery()
        {
        }

        /// <summary>Экземпляр только для рассылки маячка (без прослушивания порта).</summary>
        public static LanDiscovery CreateAdvertiser()
        {
            return new LanDiscovery();
        }

        /// <summary>Начинает слушать маячки других игроков. Может бросить SocketException.</summary>
        public static LanDiscovery StartListening()
        {
            var discovery = new LanDiscovery();
            var udp = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                udp.Client.ExclusiveAddressUse = false;
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                udp.EnableBroadcast = true;
            }
            catch
            {
                udp.Close();
                throw;
            }
            discovery._listenerUdp = udp;
            discovery.IsListening = true;
            discovery._listenThread = new Thread(discovery.ListenLoop)
            {
                IsBackground = true,
                Name = "ShashmatyDiscoveryListener"
            };
            discovery._listenThread.Start();
            return discovery;
        }

        public void StartAdvertising(string nick, int gamePort, string roomName = null)
        {
            if (_disposed)
            {
                return;
            }
            if (IsAdvertising)
            {
                return;
            }
            var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.EnableBroadcast = true;
            _advertiserUdp = udp;
            _advertiseNick = nick;
            _advertiseRoomName = string.IsNullOrEmpty(roomName) ? "Комната" : roomName;
            _advertisePort = gamePort;
            IsAdvertising = true;
            _advertiseThread = new Thread(AdvertiseLoop)
            {
                IsBackground = true,
                Name = "ShashmatyDiscoveryAdvertiser"
            };
            _advertiseThread.Start();
        }

        public void StopAdvertising()
        {
            IsAdvertising = false;
            try { _advertiserUdp?.Close(); } catch { }
            _advertiserUdp = null;
        }

        /// <summary>Список живых комнат (маячок моложе 4 секунд).</summary>
        public List<DiscoveredHost> GetHosts()
        {
            DateTime now = DateTime.UtcNow;
            foreach (var pair in _hosts)
            {
                if ((now - pair.Value.LastSeenUtc).TotalSeconds > 4.0)
                {
                    DiscoveredHost ignored;
                    _hosts.TryRemove(pair.Key, out ignored);
                }
            }
            return _hosts.Values.OrderBy(h => h.Nick, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void ListenLoop()
        {
            while (!_disposed)
            {
                try
                {
                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _listenerUdp.Receive(ref remote);
                    string text = Encoding.UTF8.GetString(data);
                    string nick;
                    string roomName;
                    int port;
                    if (!TryParseBeacon(text, out nick, out port, out roomName))
                    {
                        continue;
                    }
                    string address = remote.Address.ToString();
                    if (address.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
                    {
                        address = address.Substring(7);
                    }
                    var host = new DiscoveredHost
                    {
                        Nick = nick,
                        RoomName = roomName,
                        Address = address,
                        Port = port,
                        LastSeenUtc = DateTime.UtcNow
                    };
                    _hosts[host.Key] = host;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    if (_disposed)
                    {
                        break;
                    }
                    Thread.Sleep(80);
                }
                catch
                {
                    // Повреждённый маячок просто игнорируем.
                }
            }
        }

        private void AdvertiseLoop()
        {
            List<IPEndPoint> targets = BuildBroadcastTargets();
            string beacon = BeaconPrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(_advertiseNick ?? string.Empty))
                            + "|" + _advertisePort + "|"
                            + Convert.ToBase64String(Encoding.UTF8.GetBytes(_advertiseRoomName ?? "Комната"));
            byte[] bytes = Encoding.UTF8.GetBytes(beacon);
            while (!_disposed && IsAdvertising)
            {
                UdpClient udp = _advertiserUdp;
                if (udp == null)
                {
                    break;
                }
                foreach (IPEndPoint target in targets)
                {
                    try
                    {
                        udp.Send(bytes, bytes.Length, target);
                    }
                    catch
                    {
                        // Один недоступный интерфейс не должен останавливать остальные.
                    }
                }
                for (int i = 0; i < 8 && !_disposed && IsAdvertising; i++)
                {
                    Thread.Sleep(90);
                }
            }
        }

        private static List<IPEndPoint> BuildBroadcastTargets()
        {
            var targets = new List<IPEndPoint>();
            Action<IPAddress> add = address =>
            {
                if (targets.All(t => !t.Address.Equals(address)))
                {
                    targets.Add(new IPEndPoint(address, DiscoveryPort));
                }
            };
            add(IPAddress.Broadcast);
            add(IPAddress.Loopback);
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up
                        || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.AddressFamily != AddressFamily.InterNetwork || info.IPv4Mask == null)
                        {
                            continue;
                        }
                        byte[] ip = info.Address.GetAddressBytes();
                        byte[] mask = info.IPv4Mask.GetAddressBytes();
                        byte[] broadcast = new byte[4];
                        for (int i = 0; i < 4; i++)
                        {
                            broadcast[i] = (byte)((ip[i] & mask[i]) | (~mask[i] & 0xff));
                        }
                        add(new IPAddress(broadcast));
                    }
                }
            }
            catch
            {
                // Базовых адресов достаточно для работы обнаружения.
            }
            return targets;
        }

        private static bool TryParseBeacon(string text, out string nick, out int port, out string roomName)
        {
            nick = string.Empty;
            port = 0;
            roomName = "Комната";
            if (string.IsNullOrEmpty(text) || !text.StartsWith(BeaconPrefix, StringComparison.Ordinal))
            {
                return false;
            }
            string rest = text.Substring(BeaconPrefix.Length);
            int separator = rest.IndexOf('|');
            if (separator <= 0)
            {
                return false;
            }
            try
            {
                string decodedNick = Encoding.UTF8.GetString(Convert.FromBase64String(rest.Substring(0, separator)));
                if (!NicknameRules.TryNormalizeRemote(decodedNick, out nick))
                {
                    return false;
                }
                string[] parts = rest.Substring(separator + 1).Split('|');
                if (parts.Length == 0 || !int.TryParse(parts[0], out port) || port < 1 || port > 65535)
                {
                    return false;
                }
                if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                {
                    try
                    {
                        string decodedRoom = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
                        string normalizedRoom, error;
                        if (RoomRules.TryNormalizeRoomName(decodedRoom, out normalizedRoom, out error))
                        {
                            roomName = normalizedRoom;
                        }
                    }
                    catch
                    {
                        // Старый маячок без названия комнаты — используем «Комната».
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            IsListening = false;
            IsAdvertising = false;
            try { _listenerUdp?.Close(); } catch { }
            try { _advertiserUdp?.Close(); } catch { }
            _listenerUdp = null;
            _advertiserUdp = null;
        }
    }
}
