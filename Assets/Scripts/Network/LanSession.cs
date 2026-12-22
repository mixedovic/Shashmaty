using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Shashmaty.Net
{
    public enum NetEventKind
    {
        Listening,
        Connected,
        Packet,
        Disconnected,
        Error,
        ObserverConnected,
        ObserverPacket,
        ObserverDisconnected
    }

    public sealed class NetEvent
    {
        public NetEventKind Kind;
        public NetPacket Packet;
        public string Message;
    }

    /// <summary>
    /// Одна LAN-сессия: хост слушает порт и принимает одного гостя, гость подключается по IP.
    /// Сетевые операции идут в фоновых потоках, UI забирает события через TryPoll.
    /// </summary>
    public sealed class LanSession : IDisposable
    {
        public const int DefaultPort = 7777;
        private const int MaxLineLength = 2 * 1024 * 1024;
        private const int ConnectTimeoutMs = 6000;

        private readonly ConcurrentQueue<NetEvent> _events = new ConcurrentQueue<NetEvent>();
        private readonly object _writeLock = new object();
        private readonly object _observerWriteLock = new object();
        private readonly object _hostLock = new object();
        private TcpListener _listener;
        private TcpClient _client;
        private StreamWriter _writer;
        private TcpClient _observerClient;
        private StreamWriter _observerWriter;
        private Thread _worker;
        private volatile bool _disposed;
        private volatile bool _isConnected;
        private bool _botEnabled;
        private bool _observerAllowed;
        private bool _guestAssigned;
        private bool _observerAssigned;
        private int _disconnectEventSent;

        public bool IsHost { get; private set; }
        public bool IsConnected { get { return _isConnected; } }
        public string LocalNick { get; private set; }
        public string RemoteNick { get; private set; }
        public int Port { get; private set; }
        public string RemoteAddress { get; private set; }
        public string ObserverNick { get; private set; }
        public bool HasObserver { get { return _observerAssigned; } }
        public bool BotEnabled { get { return _botEnabled; } }
        public bool ObserverAllowed { get { return _observerAllowed; } }

        private LanSession()
        {
        }

        /// <summary>Создаёт хост-сессию и начинает ожидание второго игрока.</summary>
        public static LanSession StartHost(int port, string hostNick)
        {
            return StartHost(port, hostNick, false, false);
        }

        /// <summary>
        /// Создаёт хост-сессию. botEnabled занимает место второго игрока ботом;
        /// observerAllowed разрешает третьему подключившемуся стать наблюдателем.
        /// </summary>
        public static LanSession StartHost(int port, string hostNick, bool botEnabled, bool observerAllowed)
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(hostNick, out nick, out error))
            {
                throw new ArgumentException(error, "hostNick");
            }
            var session = new LanSession
            {
                IsHost = true,
                LocalNick = nick,
                _botEnabled = botEnabled,
                _observerAllowed = observerAllowed
            };
            try
            {
                session._listener = new TcpListener(IPAddress.Any, port);
                session._listener.Start();
                session.Port = ((IPEndPoint)session._listener.LocalEndpoint).Port;
            }
            catch
            {
                session.Dispose();
                throw;
            }
            session.Enqueue(new NetEvent { Kind = NetEventKind.Listening });
            session._worker = new Thread(session.HostLoop) { IsBackground = true, Name = "ShashmatyHost" };
            session._worker.Start();
            return session;
        }

        /// <summary>Запускает асинхронное подключение к хосту. Результат придёт событиями Connected/Error.</summary>
        public static LanSession Connect(string host, int port, string guestNick)
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(guestNick, out nick, out error))
            {
                throw new ArgumentException(error, "guestNick");
            }
            var session = new LanSession { IsHost = false, LocalNick = nick, Port = port };
            session._worker = new Thread(() => session.ClientLoop(host, port))
            {
                IsBackground = true,
                Name = "ShashmatyClient"
            };
            session._worker.Start();
            return session;
        }

        public bool TryPoll(out NetEvent ev)
        {
            return _events.TryDequeue(out ev);
        }

        /// <summary>Отправляет пакет (потокобезопасно). Возвращает false, если соединения уже нет.</summary>
        public bool Send(NetPacket packet)
        {
            if (packet == null || _disposed || _writer == null)
            {
                return false;
            }
            lock (_writeLock)
            {
                if (_writer == null || _disposed)
                {
                    return false;
                }
                try
                {
                    _writer.Write(Wire.Encode(packet));
                    return true;
                }
                catch (Exception ex)
                {
                    if (!_disposed)
                    {
                        RaiseDisconnected("Соединение потеряно: " + ex.Message);
                    }
                    return false;
                }
            }
        }

        /// <summary>Отправляет пакет наблюдателю (если он подключён). Только для хоста.</summary>
        public bool SendToObserver(NetPacket packet)
        {
            if (packet == null || _disposed) return false;
            bool failed = false;
            lock (_observerWriteLock)
            {
                if (_observerWriter == null || _disposed) return false;
                try
                {
                    _observerWriter.Write(Wire.Encode(packet));
                }
                catch
                {
                    failed = true;
                }
            }
            if (failed)
            {
                CloseObserverInternal(true, "Наблюдатель отключён: соединение потеряно");
                return false;
            }
            return true;
        }

        /// <summary>Закрывает только соединение наблюдателя; хост и основной гость остаются.</summary>
        public void CloseObserver()
        {
            CloseObserverInternal(false, null);
        }

        /// <summary>Закрывает сессию по инициативе игрока, без лишних событий.</summary>
        public void Close()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _isConnected = false;
            CloseSockets();
        }

        public void Dispose()
        {
            Close();
        }

        // ───────────────────────── Фоновые циклы ─────────────────────────

        private void HostLoop()
        {
            try
            {
                while (!_disposed)
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    var thread = new Thread(() => HandleHostClient(client))
                    {
                        IsBackground = true,
                        Name = "ShashmatyHostClient"
                    };
                    thread.Start();
                }
            }
            catch (Exception ex)
            {
                if (!_disposed && _listener != null)
                {
                    Enqueue(new NetEvent { Kind = NetEventKind.Error, Message = "Не удалось открыть комнату: " + ex.Message });
                }
            }
        }

        /// <summary>Приветствие, назначение роли (гость или наблюдатель), затем чтение пакетов.</summary>
        private void HandleHostClient(TcpClient client)
        {
            StreamReader reader = null;
            StreamWriter writer = null;
            bool primary = false;
            bool observer = false;
            try
            {
                client.NoDelay = true;
                NetworkStream stream = client.GetStream();
                var encoding = new UTF8Encoding(false);
                writer = new StreamWriter(stream, encoding) { AutoFlush = true, NewLine = "\n" };
                reader = new StreamReader(stream, encoding, false, 4096, true);

                NetPacket hello = Decode(ReadLineChecked(reader));
                string reject = null;
                string remoteNick = null;
                if (hello == null || hello.Type != Protocol.Hello) reject = "Ожидалось приветствие";
                else if (hello.GetInt(0, -1) != Protocol.Version) reject = "Несовместимая версия игры";
                else if (!NicknameRules.TryNormalizeRemote(hello.Get(1), out remoteNick)) reject = "Некорректный никнейм";
                else
                {
                    lock (_hostLock)
                    {
                        if (_disposed) return;
                        if (!_guestAssigned && !_botEnabled)
                        {
                            primary = true;
                            _guestAssigned = true;
                            _client = client;
                            _writer = writer;
                            RemoteNick = remoteNick;
                            RemoteAddress = RemoteAddressOf(client);
                        }
                        else if (_observerAllowed && !_observerAssigned)
                        {
                            observer = true;
                            _observerAssigned = true;
                            _observerClient = client;
                            _observerWriter = writer;
                            ObserverNick = remoteNick;
                        }
                        else if (_botEnabled)
                        {
                            reject = "В комнате играет бот. Подключиться можно только наблюдателем, если он разрешён.";
                        }
                        else
                        {
                            reject = "Комната заполнена: в ней уже играют два игрока.";
                        }
                    }
                }

                if (primary || observer) writer.Write(Wire.Encode(Protocol.WelcomePacket(LocalNick)));
                else
                {
                    if (!string.IsNullOrEmpty(reject)) writer.Write(Wire.Encode(Protocol.ErrorPacket(reject)));
                    return;
                }

                if (observer)
                {
                    Enqueue(new NetEvent { Kind = NetEventKind.ObserverConnected, Message = remoteNick });
                    ReadObserverLoop(reader, client);
                }
                else
                {
                    _isConnected = true;
                    Enqueue(new NetEvent { Kind = NetEventKind.Connected });
                    ReadLoop(reader);
                    _isConnected = false;
                    if (!_disposed) CloseSockets();
                }
            }
            catch (Exception ex)
            {
                if (observer)
                {
                    bool current;
                    lock (_observerWriteLock) current = ReferenceEquals(_observerClient, client);
                    if (current) CloseObserverInternal(true, "Наблюдатель отключён: " + ex.Message);
                }
                else if (primary && !_disposed)
                {
                    RaiseDisconnected("Соединение потеряно: " + ex.Message);
                    CloseSockets();
                    _isConnected = false;
                }
            }
            finally
            {
                if (reader != null) reader.Dispose();
                if (!primary && !observer)
                {
                    try { client.Close(); } catch { }
                }
            }
        }

        private void ReadObserverLoop(StreamReader reader, TcpClient client)
        {
            try
            {
                while (!_disposed)
                {
                    string line = ReadLineChecked(reader);
                    if (line == null) break;
                    NetPacket packet = Decode(line);
                    if (packet != null) Enqueue(new NetEvent { Kind = NetEventKind.ObserverPacket, Packet = packet });
                }
                NotifyObserverClosed(client, "Наблюдатель покинул партию");
            }
            catch (Exception ex)
            {
                NotifyObserverClosed(client, "Наблюдатель отключён: " + ex.Message);
            }
        }

        private void NotifyObserverClosed(TcpClient client, string message)
        {
            if (_disposed) return;
            bool current;
            lock (_observerWriteLock) current = ReferenceEquals(_observerClient, client);
            if (current) CloseObserverInternal(true, message);
        }
        private void ClientLoop(string host, int port)
        {
            StreamReader reader = null;
            try
            {
                var client = new TcpClient(AddressFamily.InterNetwork);
                _client = client;
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(ConnectTimeoutMs, false))
                {
                    client.Close();
                    if (!_disposed)
                    {
                        Enqueue(new NetEvent
                        {
                            Kind = NetEventKind.Error,
                            Message = "Не удалось подключиться к " + host + ":" + port + ". Проверьте IP, порт и локальную сеть."
                        });
                    }
                    return;
                }
                client.EndConnect(ar);
                if (_disposed)
                {
                    return;
                }
                client.NoDelay = true;
                reader = OpenStreams(client);
                Send(Protocol.HelloPacket(LocalNick));

                string line = ReadLineChecked(reader);
                if (line == null)
                {
                    throw new IOException("Сервер закрыл соединение");
                }
                NetPacket response = Decode(line);
                if (response != null && response.Type == Protocol.Error)
                {
                    Enqueue(new NetEvent
                    {
                        Kind = NetEventKind.Error,
                        Message = string.IsNullOrEmpty(response.Get(0)) ? "Хост отклонил подключение" : response.Get(0)
                    });
                    return;
                }
                if (response == null || response.Type != Protocol.Welcome || response.GetInt(0, -1) != Protocol.Version)
                {
                    Enqueue(new NetEvent { Kind = NetEventKind.Error, Message = "Несовместимый сервер или версия игры" });
                    return;
                }
                string hostNick;
                if (!NicknameRules.TryNormalizeRemote(response.Get(1), out hostNick))
                {
                    Enqueue(new NetEvent { Kind = NetEventKind.Error, Message = "Сервер прислал некорректный никнейм" });
                    return;
                }
                RemoteNick = hostNick;
                RemoteAddress = host;
                _isConnected = true;
                Enqueue(new NetEvent { Kind = NetEventKind.Connected });
                ReadLoop(reader);
            }
            catch (Exception ex)
            {
                if (!_disposed)
                {
                    if (!_isConnected)
                    {
                        Enqueue(new NetEvent
                        {
                            Kind = NetEventKind.Error,
                            Message = "Не удалось подключиться к " + host + ":" + port + ". Проверьте IP, порт и локальную сеть."
                        });
                    }
                    else
                    {
                        RaiseDisconnected("Соединение потеряно: " + ex.Message);
                    }
                }
            }
            finally
            {
                _isConnected = false;
                CloseSockets();
                if (reader != null)
                {
                    reader.Dispose();
                }
            }
        }

        private void ReadLoop(StreamReader reader)
        {
            try
            {
                while (!_disposed)
                {
                    string line = ReadLineChecked(reader);
                    if (line == null)
                    {
                        break;
                    }
                    NetPacket packet = Decode(line);
                    if (packet != null)
                    {
                        Enqueue(new NetEvent { Kind = NetEventKind.Packet, Packet = packet });
                    }
                }
                if (!_disposed)
                {
                    RaiseDisconnected("Соперник покинул игру");
                }
            }
            catch (Exception ex)
            {
                if (!_disposed)
                {
                    RaiseDisconnected("Соединение потеряно: " + ex.Message);
                }
            }
        }

        private StreamReader OpenStreams(TcpClient client)
        {
            NetworkStream stream = client.GetStream();
            var encoding = new UTF8Encoding(false);
            lock (_writeLock)
            {
                _writer = new StreamWriter(stream, encoding) { AutoFlush = true, NewLine = "\n" };
            }
            return new StreamReader(stream, encoding, false, 4096, true);
        }

        private static string ReadLineChecked(StreamReader reader)
        {
            string line = reader.ReadLine();
            if (line != null && line.Length > MaxLineLength)
            {
                throw new InvalidDataException("Слишком длинный сетевой пакет");
            }
            return line;
        }

        private static NetPacket Decode(string line)
        {
            NetPacket packet;
            return Wire.TryDecode(line, out packet) ? packet : null;
        }

        private static string RemoteAddressOf(TcpClient client)
        {
            try
            {
                var ep = client.Client.RemoteEndPoint as IPEndPoint;
                if (ep == null)
                {
                    return string.Empty;
                }
                string address = ep.Address.ToString();
                if (address.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
                {
                    address = address.Substring(7);
                }
                return address;
            }
            catch
            {
                return string.Empty;
            }
        }

        private void RaiseDisconnected(string message)
        {
            if (Interlocked.Exchange(ref _disconnectEventSent, 1) == 0)
            {
                Enqueue(new NetEvent { Kind = NetEventKind.Disconnected, Message = message });
            }
        }

        private void Enqueue(NetEvent ev)
        {
            _events.Enqueue(ev);
        }

        private void CloseSockets()
        {
            TcpListener listener = _listener;
            _listener = null;
            try { listener?.Stop(); } catch { }
            lock (_writeLock)
            {
                try { _writer?.Dispose(); } catch { }
                _writer = null;
            }
            try { _client?.Close(); } catch { }
            _client = null;
            StreamWriter observerWriter;
            TcpClient observerClient;
            lock (_observerWriteLock)
            {
                observerWriter = _observerWriter;
                observerClient = _observerClient;
                _observerWriter = null;
                _observerClient = null;
                _observerAssigned = false;
                ObserverNick = null;
            }
            try { observerWriter?.Dispose(); } catch { }
            try { observerClient?.Close(); } catch { }
        }

        private void CloseObserverInternal(bool notify, string message)
        {
            StreamWriter observerWriter;
            TcpClient observerClient;
            lock (_observerWriteLock)
            {
                observerWriter = _observerWriter;
                observerClient = _observerClient;
                _observerWriter = null;
                _observerClient = null;
                _observerAssigned = false;
                ObserverNick = null;
            }
            try { observerWriter?.Dispose(); } catch { }
            try { observerClient?.Close(); } catch { }
            if (notify && !_disposed)
            {
                Enqueue(new NetEvent { Kind = NetEventKind.ObserverDisconnected, Message = message ?? string.Empty });
            }
        }
    }
}
