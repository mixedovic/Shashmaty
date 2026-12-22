using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Shashmaty.Core;
using Shashmaty.Net;

namespace Shashmaty.CoreTests
{
    internal static class NetworkTests
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();

        public static int Passed { get { return _passed; } }

        private static void Check(bool condition, string message)
        {
            if (condition) _passed++;
            else
            {
                _failed++;
                Failures.Add(message);
                Console.WriteLine("  FAIL: " + message);
            }
        }

        private static void Run(string name, Action test)
        {
            Console.WriteLine("• " + name);
            try { test(); }
            catch (Exception ex)
            {
                _failed++;
                Failures.Add(name + ": " + ex);
                Console.WriteLine("  EXCEPTION: " + ex);
            }
        }

        public static int RunAll()
        {
            Console.WriteLine();
            Console.WriteLine("=== Shashmaty Network tests ===");
            Run("Кодирование пакетов и экранирование", TestWire);
            Run("Никнеймы: только имя, без пароля", TestNicknames);
            Run("Сериализация снимка партии", TestSnapshotRoundTrip);
            Run("Комната: название, пароль, таймер, чат и авторизация", TestRoomRulesAndPackets);
            Run("TCP: хост и гость, приветствие, обмен пакетами", TestTcpHandshakeAndExchange);
            Run("TCP: отключение гостя замечает хост", TestDisconnect);
            Run("TCP: понятная ошибка при неудачном подключении", TestConnectFailure);
            Run("UDP: обнаружение комнаты в LAN", TestDiscovery);
            Run("Бот: легальные ходы и завершение партии", TestBotPlayer);
            Run("LAN: наблюдатель, чат и запрет лишнему игроку", TestObserverSession);
            Run("LAN: комната с ботом не пускает второго игрока", TestBotRoomRejectsPlayer);

            Console.WriteLine("Сетевые проверки: пройдено " + _passed + ", провалено " + _failed);
            return _failed;
        }

        private static void TestWire()
        {
            var p = new NetPacket("TEST", "Привет, мир", "a|b", "строка\nвторая", "обратный\\слэш", "");
            string wire = Wire.Encode(p);
            NetPacket decoded;
            Check(Wire.TryDecode(wire.TrimEnd('\n'), out decoded), "пакет декодируется");
            Check(decoded != null && decoded.Type == "TEST", "тип сохраняется");
            Check(decoded != null && decoded.Fields.Length == 5, "число полей сохраняется");
            Check(decoded != null && decoded.Fields[0] == p.Fields[0], "кириллица сохраняется");
            Check(decoded != null && decoded.Fields[1] == "a|b", "вертикальная черта экранируется");
            Check(decoded != null && decoded.Fields[2] == "строка\nвторая", "перевод строки экранируется");
            Check(decoded != null && decoded.Fields[3] == "обратный\\слэш", "обратный слэш экранируется");
            Check(decoded != null && decoded.Fields[4] == "", "пустое поле сохраняется");
            NetPacket ignored;
            Check(!Wire.TryDecode("", out ignored), "пустая строка отклоняется");
            Check(!Wire.TryDecode("A|незавершённый\\", out ignored), "оборванное экранирование отклоняется");
        }

        private static void TestNicknames()
        {
            string nick, error;
            Check(NicknameRules.TryNormalize("  Иван   Петров  ", out nick, out error), "ник с пробелами принимается");
            Check(nick == "Иван Петров", "пробелы нормализуются");
            Check(NicknameRules.TryNormalize("Player_01-x", out nick, out error), "латиница, цифры, дефис, подчёркивание");
            Check(!NicknameRules.TryNormalize("", out nick, out error), "пустой ник отклоняется");
            Check(!NicknameRules.TryNormalize("A", out nick, out error), "слишком короткий ник отклоняется");
            Check(!NicknameRules.TryNormalize("abcdefghijklmnopq", out nick, out error), "ник длиннее 16 отклоняется");
            Check(!NicknameRules.TryNormalize("Иван; DROP TABLE", out nick, out error), "опасные символы отклоняются");
            Check(!NicknameRules.TryNormalize("Иван\nПётр", out nick, out error), "управляющие символы отклоняются");
            Check(NicknameRules.TryNormalize("Я", out nick, out error) == false, "одна буква — мало");
            Check(NicknameRules.TryNormalize("Ян", out nick, out error), "две буквы — минимум принят");
        }

        private static void TestSnapshotRoundTrip()
        {
            var engine = new GameEngine();
            GameSnapshot initial = GameSnapshot.FromEngine(engine);
            NetPacket packet = Protocol.SnapshotPacket(initial);
            string encoded = Wire.Encode(packet);
            NetPacket decodedPacket;
            Check(Wire.TryDecode(encoded.TrimEnd('\n'), out decodedPacket), "пакет снимка декодируется");
            GameSnapshot restored = Protocol.ParseSnapshot(decodedPacket);
            Check(restored != null, "снимок разбирается");
            Check(restored.SideToMove == initial.SideToMove, "сторона совпадает");
            Check(restored.PieceCodes.SequenceEqual(initial.PieceCodes), "коды фигур совпадают");
            Check(restored.PieceIds.SequenceEqual(initial.PieceIds), "id фигур совпадают");
            Check(restored.SelectedIndex == -1 && restored.Allowed.Length == 0, "пустой выбор");

            engine.Select(BoardGeometry.Index(1, 1));
            engine.TryStep(BoardGeometry.Index(1, 1), BoardGeometry.Index(1, 2));
            GameSnapshot after = GameSnapshot.FromEngine(engine);
            NetPacket p2 = Protocol.SnapshotPacket(after);
            NetPacket d2;
            Wire.TryDecode(Wire.Encode(p2).TrimEnd('\n'), out d2);
            GameSnapshot r2 = Protocol.ParseSnapshot(d2);
            Check(r2 != null && r2.SideToMove == PlayerColor.Black, "сторона после хода");
            Check(r2 != null && r2.Revision == after.Revision, "ревизия");
            Check(r2 != null && r2.Log.Length == 1 && r2.Log[0] == after.Log[0], "журнал сохраняется");
            Check(r2 != null && r2.LastFrom == BoardGeometry.Index(1, 1) && r2.LastTo == BoardGeometry.Index(1, 2),
                "последний ход сохраняется");
            Check(r2 != null && r2.PieceIds[BoardGeometry.Index(1, 2)] > 0
                  && r2.PieceIds[BoardGeometry.Index(1, 1)] == 0, "перемещение фигуры в снимке");

            GameSnapshot points = GameSnapshot.FromEngine(engine);
            points.PointsWhite = 1;
            points.PointsBlack = 0;
            points.Round = 2;
            points.LastScoreEvent = "Мат! Светлые получают +1 очко. Счёт 1: 0. Новый раунд.";
            GameSnapshot restoredPoints = Protocol.ParseSnapshot(Protocol.SnapshotPacket(points));
            Check(restoredPoints != null && restoredPoints.PointsWhite == 1 && restoredPoints.PointsBlack == 0
                  && restoredPoints.Round == 2 && restoredPoints.LastScoreEvent == points.LastScoreEvent,
                "очки, поле раунда и событие начисления сохраняются в снимке");
            points.PointsWhite = 2;
            points.Phase = GamePhase.PointsWin;
            points.Winner = 0;
            GameSnapshot restoredWin = Protocol.ParseSnapshot(Protocol.SnapshotPacket(points));
            Check(restoredWin != null && restoredWin.Phase == GamePhase.PointsWin && restoredWin.PointsWhite == 2
                  && restoredWin.Winner == 0, "снимок принимает победу по очкам");
            points.PointsWhite = 1;
            points.PointsBlack = 1;
            points.Phase = GamePhase.PointsDraw;
            points.Winner = -1;
            GameSnapshot restoredDraw = Protocol.ParseSnapshot(Protocol.SnapshotPacket(points));
            Check(restoredDraw != null && restoredDraw.Phase == GamePhase.PointsDraw && restoredDraw.PointsWhite == 1
                  && restoredDraw.PointsBlack == 1 && restoredDraw.Winner == -1, "снимок принимает ничью 1:1");

            // Битые данные не должны приводить к исключению.
            Check(Protocol.ParseSnapshot(new NetPacket(Protocol.Snapshot, "1", "2")) == null,
                "неполный снимок отклоняется");
            Check(Protocol.ParseSnapshot(null) == null, "null отклоняется");
        }

        private static NetEvent WaitFor(LanSession session, Func<NetEvent, bool> predicate, int timeoutMs)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < timeoutMs)
            {
                NetEvent ev;
                while (session.TryPoll(out ev))
                {
                    if (predicate(ev)) return ev;
                }
                Thread.Sleep(10);
            }
            return null;
        }

        private static void TestRoomRulesAndPackets()
        {
            string name, password, error;
            Check(RoomRules.TryNormalizeRoomName("  Вечерняя   партия ", out name, out error) && name == "Вечерняя партия",
                "название комнаты нормализует пробелы");
            Check(!RoomRules.TryNormalizeRoomName("", out name, out error), "пустое название комнаты отклоняется");
            Check(!RoomRules.TryNormalizeRoomName("   ", out name, out error), "название из пробелов отклоняется");
            Check(!RoomRules.TryNormalizeRoomName("Дом; DROP TABLE", out name, out error), "опасные символы в названии отклоняются");
            Check(!RoomRules.TryNormalizeRoomName(new string('Я', 25), out name, out error), "название длиннее 24 символов отклоняется");
            Check(RoomRules.TryNormalizeRoomName("Вечер. Комната_2", out name, out error) && name == "Вечер. Комната_2",
                "точка и подчёркивание в названии допустимы");
            Check(RoomRules.TryNormalizePassword("", out password, out error) && password == "",
                "пустой пароль — комната без пароля");
            Check(RoomRules.TryNormalizePassword("  секрет  ", out password, out error) && password == "секрет",
                "пароль комнаты обрезается по краям");
            Check(!RoomRules.TryNormalizePassword(new string('x', 33), out password, out error),
                "пароль длиннее 32 символов отклоняется");
            Check(RoomRules.IsAllowedTimerMinutes(5) && RoomRules.IsAllowedTimerMinutes(10)
                  && RoomRules.IsAllowedTimerMinutes(15) && RoomRules.IsAllowedTimerMinutes(20),
                "допустимые значения таймера: 5, 10, 15, 20 минут");
            Check(!RoomRules.IsAllowedTimerMinutes(7) && !RoomRules.IsAllowedTimerMinutes(0),
                "произвольная длительность таймера не допускается");

            Protocol.StartInfo info = Protocol.ParseStart(Protocol.StartPacket("Хост", "Гость", PlayerColor.White,
                "Вечерняя партия", 600000, true));
            Check(info != null && info.RoomName == "Вечерняя партия" && info.TimerTotalMs == 600000 && info.HasPassword,
                "START передаёт название комнаты, таймер и наличие пароля");
            Protocol.StartInfo legacy = Protocol.ParseStart(Protocol.StartPacket("Хост", "Гость", PlayerColor.Black));
            Check(legacy != null && legacy.HostSide == 1 && legacy.RoomName == "Комната"
                  && legacy.TimerTotalMs == 0 && !legacy.HasPassword, "старый вызов START получает значения по умолчанию");
            Check(Protocol.ParseStart(new NetPacket(Protocol.Start, "Хост")) == null, "неполный START отклоняется");

            var engine = new GameEngine();
            GameSnapshot snap = GameSnapshot.FromEngine(engine);
            snap.TimerTotalMs = 600000;
            snap.WhiteTimeMs = 456789;
            snap.BlackTimeMs = 590000;
            NetPacket timerPacket = Protocol.SnapshotPacket(snap);
            NetPacket wirePacket;
            Check(Wire.TryDecode(Wire.Encode(timerPacket).TrimEnd('\n'), out wirePacket), "SNAPSHOT с таймером кодируется");
            GameSnapshot restored = Protocol.ParseSnapshot(wirePacket);
            Check(restored != null && restored.TimerTotalMs == 600000 && restored.WhiteTimeMs == 456789
                  && restored.BlackTimeMs == 590000, "остатки времени и длительность таймера сохраняются в SNAPSHOT");
            engine.FinishByTimeout(PlayerColor.White);
            GameSnapshot timeoutSnap = GameSnapshot.FromEngine(engine);
            timeoutSnap.TimerTotalMs = 600000;
            GameSnapshot restoredTimeout = Protocol.ParseSnapshot(Protocol.SnapshotPacket(timeoutSnap));
            Check(restoredTimeout != null && restoredTimeout.Phase == GamePhase.Timeout && restoredTimeout.Winner == -1,
                "SNAPSHOT принимает фазу Timeout как ничью без победителя");

            NetPacket authReq = Protocol.AuthRequiredPacket("Вечерняя партия");
            NetPacket authDecoded;
            Wire.TryDecode(Wire.Encode(authReq).TrimEnd('\n'), out authDecoded);
            Check(authDecoded != null && authDecoded.Type == Protocol.AuthRequired
                  && authDecoded.Get(0) == "Вечерняя партия", "AUTH_REQUIRED передаёт название комнаты");
            NetPacket answer = Protocol.AuthAnswerPacket("п|а\nроль");
            NetPacket answerDecoded;
            Wire.TryDecode(Wire.Encode(answer).TrimEnd('\n'), out answerDecoded);
            Check(answerDecoded != null && answerDecoded.Type == Protocol.AuthAnswer
                  && answerDecoded.Get(0) == "п|а\nроль", "AUTH передаёт пароль со спецсимволами");
            Check(Protocol.AuthFailPacket("Неверный пароль комнаты.").Get(0) == "Неверный пароль комнаты.",
                "AUTH_FAIL передаёт причину отказа");
            NetPacket clock = Protocol.ClockPacket(598000, 600000);
            Check(clock.Type == Protocol.Clock && clock.GetLong(0) == 598000 && clock.GetLong(1) == 600000,
                "CLOCK передаёт остатки времени обоих игроков");

            string chatText;
            Check(ChatRules.TryNormalize("  Привет,   гость!\nКак дела?  ", out chatText, out error)
                  && chatText == "Привет, гость! Как дела?", "чат нормализует пробелы и переводы строк");
            Check(!ChatRules.TryNormalize("   \n\t", out chatText, out error), "пустое сообщение чата отклоняется");
            Check(!ChatRules.TryNormalize(new string('а', 301), out chatText, out error),
                "сообщение чата длиннее 300 символов отклоняется");
            Check(ChatRules.TryNormalize(new string('а', 300), out chatText, out error) && chatText.Length == 300,
                "сообщение чата из 300 символов допустимо");
            var entry = new ChatEntry("Хост", "Привет | мир", 638000000000000000L);
            NetPacket msgPacket = Protocol.ChatMessagePacket(entry);
            NetPacket msgDecoded;
            Wire.TryDecode(Wire.Encode(msgPacket).TrimEnd('\n'), out msgDecoded);
            ChatEntry msg = Protocol.ParseChatMessage(msgDecoded);
            Check(msg != null && msg.Sender == "Хост" && msg.Text == "Привет | мир" && msg.UtcTicks == entry.UtcTicks,
                "CHAT_MSG сохраняет отправителя, текст и время");
            var history = new List<ChatEntry>
            {
                new ChatEntry("Хост", "Первое сообщение", 1),
                new ChatEntry("Гость", "Ответ | со спецсимволами", 2),
                new ChatEntry("Хост", "Третье", 3)
            };
            NetPacket historyDecoded;
            Wire.TryDecode(Wire.Encode(Protocol.ChatHistoryPacket(history)).TrimEnd('\n'), out historyDecoded);
            List<ChatEntry> parsedHistory = Protocol.ParseChatHistory(historyDecoded);
            Check(parsedHistory != null && parsedHistory.Count == 3 && parsedHistory[1].Text == "Ответ | со спецсимволами"
                  && parsedHistory[2].Sender == "Хост", "CHAT_HISTORY сохраняет историю сообщений");
            Check(Protocol.ParseChatHistory(new NetPacket(Protocol.ChatHistory, "2", "a", "b", "c")) == null,
                "неполная история чата отклоняется");
            Check(Protocol.ParseChatMessage(new NetPacket(Protocol.ChatMsg, "Хост", "   ", "0")) == null,
                "пустое сообщение чата в пакете отклоняется");
        }

        private static void TestTcpHandshakeAndExchange()
        {
            LanSession host = null, guest = null;
            try
            {
                host = LanSession.StartHost(0, "Хозяйка");
                Check(host.Port > 0, "хост получил реальный порт");
                NetEvent listening = WaitFor(host, e => e.Kind == NetEventKind.Listening, 2000);
                Check(listening != null, "событие Listening");

                guest = LanSession.Connect("127.0.0.1", host.Port, "Гость");
                NetEvent hostConnected = WaitFor(host, e => e.Kind == NetEventKind.Connected, 5000);
                NetEvent guestConnected = WaitFor(guest, e => e.Kind == NetEventKind.Connected, 5000);
                Check(hostConnected != null, "хост видит подключение");
                Check(guestConnected != null, "гость подключён");
                if (hostConnected == null || guestConnected == null) return;
                Check(host.IsConnected && guest.IsConnected, "оба соединения активны");
                Check(host.RemoteNick == "Гость", "хост узнал ник гостя: " + host.RemoteNick);
                Check(guest.RemoteNick == "Хозяйка", "гость узнал ник хоста: " + guest.RemoteNick);

                var engine = new GameEngine();
                Check(host.Send(Protocol.StartPacket("Хозяйка", "Гость", PlayerColor.White)), "хост отправил START");
                Check(host.Send(Protocol.SnapshotPacket(GameSnapshot.FromEngine(engine))), "хост отправил SNAPSHOT");
                NetEvent first = WaitFor(guest, e => e.Kind == NetEventKind.Packet, 3000);
                NetEvent second = WaitFor(guest, e => e.Kind == NetEventKind.Packet, 3000);
                Check(first != null && first.Packet.Type == Protocol.Start, "гость получил START");
                Check(second != null && second.Packet.Type == Protocol.Snapshot, "гость получил SNAPSHOT");
                GameSnapshot snap = second != null ? Protocol.ParseSnapshot(second.Packet) : null;
                Check(snap != null && snap.PieceCodes.Count(c => c != 0) == 48, "гость разобрал 48 фигур");

                Check(guest.Send(Protocol.SelectPacket(BoardGeometry.Index(1, 1))), "гость отправил SELECT");
                Check(guest.Send(Protocol.StepPacket(BoardGeometry.Index(1, 1), BoardGeometry.Index(1, 2))), "гость отправил STEP");
                NetEvent hp1 = WaitFor(host, e => e.Kind == NetEventKind.Packet, 3000);
                NetEvent hp2 = WaitFor(host, e => e.Kind == NetEventKind.Packet, 3000);
                Check(hp1 != null && hp1.Packet.Type == Protocol.Select && hp1.Packet.GetInt(0) == BoardGeometry.Index(1, 1),
                    "хост получил SELECT");
                Check(hp2 != null && hp2.Packet.Type == Protocol.Step && hp2.Packet.GetInt(0) == BoardGeometry.Index(1, 1)
                      && hp2.Packet.GetInt(1) == BoardGeometry.Index(1, 2), "хост получил STEP");
            }
            finally
            {
                try { guest?.Close(); } catch { }
                try { host?.Close(); } catch { }
                guest?.Dispose();
                host?.Dispose();
            }
        }

        private static void TestDisconnect()
        {
            LanSession host = null, guest = null;
            try
            {
                host = LanSession.StartHost(0, "Хост");
                guest = LanSession.Connect("127.0.0.1", host.Port, "Гость");
                Check(WaitFor(host, e => e.Kind == NetEventKind.Connected, 5000) != null, "хост подключён");
                Check(WaitFor(guest, e => e.Kind == NetEventKind.Connected, 5000) != null, "гость подключён");
                guest.Close();
                NetEvent disc = WaitFor(host, e => e.Kind == NetEventKind.Disconnected, 4000);
                Check(disc != null, "хост получил Disconnected после закрытия гостя");
                Check(!host.IsConnected, "хост больше не считает соединение активным");
                Check(!host.Send(Protocol.SelectPacket(0)), "отправка после разрыва возвращает false");
            }
            finally
            {
                try { guest?.Close(); } catch { }
                try { host?.Close(); } catch { }
                guest?.Dispose();
                host?.Dispose();
            }
        }

        private static void TestConnectFailure()
        {
            // Занимаем и сразу освобождаем порт, чтобы подключение гарантированно не удалось.
            LanSession temp = LanSession.StartHost(0, "Временный");
            int unusedPort = temp.Port;
            temp.Close();
            temp.Dispose();
            Thread.Sleep(150);
            LanSession guest = LanSession.Connect("127.0.0.1", unusedPort, "Гость");
            try
            {
                NetEvent ev = WaitFor(guest, e => e.Kind == NetEventKind.Error || e.Kind == NetEventKind.Connected, 9000);
                Check(ev != null, "пришло событие об ошибке подключения");
                Check(ev != null && ev.Kind == NetEventKind.Error, "подключение к закрытому порту невозможно");
                Check(ev != null && !string.IsNullOrEmpty(ev.Message), "ошибка содержит понятное сообщение");
                Check(!guest.IsConnected, "гость не в состоянии Connected");
            }
            finally
            {
                guest.Close();
                guest.Dispose();
            }
        }

        private static void TestDiscovery()
        {
            LanDiscovery listener = null;
            LanDiscovery advertiser = null;
            try
            {
                listener = LanDiscovery.StartListening();
                advertiser = LanDiscovery.CreateAdvertiser();
                advertiser.StartAdvertising("Тестовый Хост", 17891, "Уютная комната");
                DiscoveredHost found = null;
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 5000 && found == null)
                {
                    List<DiscoveredHost> hosts = listener.GetHosts();
                    found = hosts.FirstOrDefault(h => h.Nick == "Тестовый Хост" && h.Port == 17891);
                    Thread.Sleep(100);
                }
                Check(found != null, "слушатель обнаружил комнату по UDP-маячку");
                if (found != null)
                {
                    Check(found.Port == 17891, "порт комнаты корректен");
                    Check(found.RoomName == "Уютная комната", "название комнаты передаётся в UDP-маячке");
                    Check(found.Address == "127.0.0.1" || found.Address == "255.255.255.255" || found.Address.Length > 0,
                        "адрес комнаты заполнен");
                }
                advertiser.StopAdvertising();
                advertiser.Dispose();
                advertiser = null;
            }
            finally
            {
                try { advertiser?.Dispose(); } catch { }
                try { listener?.Dispose(); } catch { }
            }
        }

        private static void TestBotPlayer()
        {
            var engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, false);
            int moves = 0;
            bool allMoved = true;
            while (!engine.IsGameOver && moves < 60)
            {
                if (!BotPlayer.TryPlayTurn(engine)) { allMoved = false; break; }
                moves++;
            }
            Check(allMoved, "бот всегда находит легальный ход");
            Check(engine.MoveLog.Count == moves, "журнал ходов соответствует числу ходов бота");
            Check(moves > 0, "бот сделал ходы");
        }

        private static void TestObserverSession()
        {
            LanSession host = null, guest = null, observer = null, extra = null;
            try
            {
                host = LanSession.StartHost(0, "Хозяин", false, true);
                WaitFor(host, e => e.Kind == NetEventKind.Listening, 2000);
                guest = LanSession.Connect("127.0.0.1", host.Port, "Гость");
                Check(WaitFor(host, e => e.Kind == NetEventKind.Connected, 5000) != null, "основной гость подключён");
                Check(WaitFor(guest, e => e.Kind == NetEventKind.Connected, 5000) != null, "гость получил Connected");

                observer = LanSession.Connect("127.0.0.1", host.Port, "Смотрящий");
                NetEvent observerHost = WaitFor(host, e => e.Kind == NetEventKind.ObserverConnected, 5000);
                Check(observerHost != null, "хост видит подключение наблюдателя");
                Check(host.HasObserver && host.ObserverNick == "Смотрящий", "хост запомнил ник наблюдателя");
                Check(WaitFor(observer, e => e.Kind == NetEventKind.Connected, 5000) != null, "наблюдатель подключён");

                Check(host.SendToObserver(Protocol.StartPacket("Хозяин", "Гость", PlayerColor.White,
                    "Комната", 0, false, false, false, true)), "хост отправил START наблюдателю");
                NetEvent start = WaitFor(observer, e => e.Kind == NetEventKind.Packet, 3000);
                Check(start != null && start.Packet.Type == Protocol.Start, "наблюдатель получил START");
                Protocol.StartInfo info = start != null ? Protocol.ParseStart(start.Packet) : null;
                Check(info != null && info.IsObserver, "START помечает роль наблюдателя");

                Check(observer.Send(Protocol.ChatSendPacket("Привет из наблюдения")), "наблюдатель отправил чат");
                NetEvent observedChat = WaitFor(host, e => e.Kind == NetEventKind.ObserverPacket
                    && e.Packet != null && e.Packet.Type == Protocol.ChatSend, 3000);
                Check(observedChat != null && observedChat.Packet.Get(0) == "Привет из наблюдения",
                    "хост получил чат от наблюдателя отдельным событием");

                extra = LanSession.Connect("127.0.0.1", host.Port, "Лишний");
                NetEvent rejected = WaitFor(extra, e => e.Kind == NetEventKind.Error || e.Kind == NetEventKind.Connected, 5000);
                Check(rejected != null && rejected.Kind == NetEventKind.Error, "третий игрок не пускается в занятую комнату");
                Check(extra != null && !extra.IsConnected, "лишний клиент не подключён");
            }
            finally
            {
                try { extra?.Dispose(); } catch { }
                try { observer?.Dispose(); } catch { }
                try { guest?.Dispose(); } catch { }
                try { host?.Dispose(); } catch { }
            }
        }

        private static void TestBotRoomRejectsPlayer()
        {
            LanSession host = null, guest = null, observer = null, botObsHost = null, botObs = null;
            try
            {
                host = LanSession.StartHost(0, "Хозяин", true, false);
                guest = LanSession.Connect("127.0.0.1", host.Port, "Чужой игрок");
                NetEvent rejected = WaitFor(guest, e => e.Kind == NetEventKind.Error || e.Kind == NetEventKind.Connected, 5000);
                Check(rejected != null && rejected.Kind == NetEventKind.Error, "в комнату с ботом игрок не подключается");
                Check(rejected != null && (rejected.Message ?? string.Empty).Contains("бот"), "отказ объясняет, что место занято ботом");

                botObsHost = LanSession.StartHost(0, "Хозяин", true, true);
                botObs = LanSession.Connect("127.0.0.1", botObsHost.Port, "Смотрящий");
                Check(WaitFor(botObsHost, e => e.Kind == NetEventKind.ObserverConnected, 5000) != null,
                    "комната с ботом принимает наблюдателя, если он разрешён");
                Check(WaitFor(botObs, e => e.Kind == NetEventKind.Connected, 5000) != null, "наблюдатель подключён к комнате с ботом");
                Check(botObsHost.HasObserver, "хост с ботом видит наблюдателя");
                Check(!botObsHost.IsConnected, "бот занимает место игрока, а не создаёт основное соединение");
            }
            finally
            {
                try { botObs?.Dispose(); } catch { }
                try { botObsHost?.Dispose(); } catch { }
                try { observer?.Dispose(); } catch { }
                try { guest?.Dispose(); } catch { }
                try { host?.Dispose(); } catch { }
            }
        }
    }
}
