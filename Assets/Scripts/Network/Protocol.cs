using System;
using System.Collections.Generic;
using System.Globalization;
using Shashmaty.Core;

namespace Shashmaty.Net
{
    /// <summary>Типы пакетов и преобразование снимка партии в пакет и обратно.</summary>
    public static class Protocol
    {
        public const int Version = 4;

        public const string Hello = "HELLO";
        public const string Welcome = "WELCOME";
        public const string Start = "START";
        public const string Snapshot = "SNAPSHOT";
        public const string Select = "SELECT";
        public const string Step = "STEP";
        public const string Promote = "PROMOTE";
        public const string Drag = "DRAG";
        public const string CatapultLoad = "CATAPULT_LOAD";
        public const string CatapultFire = "CATAPULT_FIRE";
        public const string Rematch = "REMATCH";
        public const string Leave = "LEAVE";
        public const string Error = "ERROR";
        public const string Ping = "PING";
        public const string Pong = "PONG";
        public const string AuthRequired = "AUTH_REQUIRED";
        public const string AuthAnswer = "AUTH";
        public const string AuthFail = "AUTH_FAIL";
        public const string Clock = "CLOCK";
        public const string ChatSend = "CHAT_SEND";
        public const string ChatMsg = "CHAT_MSG";
        public const string ChatHistory = "CHAT_HISTORY";

        // Индексы полей SNAPSHOT.
        private const int FRevision = 0;
        private const int FSide = 1;
        private const int FSelected = 2;
        private const int FAllowed = 3;
        private const int FCaptureAllowed = 4;
        private const int FPhase = 5;
        private const int FWinner = 6;
        private const int FInCheck = 7;
        private const int FPromotion = 8;
        private const int FLastFrom = 9;
        private const int FLastTo = 10;
        private const int FPieceCodes = 11;
        // 12 — идентификаторы фигур, 13 — журнал ходов.
        private const int FWhiteTimeMs = 14;
        private const int FBlackTimeMs = 15;
        private const int FTimerTotalMs = 16;
        private const int FPointsWhite = 17;
        private const int FPointsBlack = 18;
        private const int FRound = 19;
        private const int FLastScoreEvent = 20;
        private const int FCatapultEnabled = 21;
        private const int FCatapultWhiteCode = 22;
        private const int FCatapultWhiteId = 23;
        private const int FCatapultBlackCode = 24;
        private const int FCatapultBlackId = 25;
        private const int FCatapultUsedIds = 26;
        private const int FCapturedByWhite = 27;
        private const int FCapturedByBlack = 28;
        private const int FieldCount = 29;

        /// <summary>Разобранные данные пакета START (никнеймы, комната, таймер, наличие пароля).</summary>
        public sealed class StartInfo
        {
            public string HostNick;
            public string GuestNick;
            public int HostSide;
            public string RoomName;
            public int TimerTotalMs;
            public bool HasPassword;
            public bool CatapultEnabled;
            public bool BotEnabled;
            public bool IsObserver;
        }

        public static NetPacket HelloPacket(string nick)
        {
            return new NetPacket(Hello, Version.ToString(CultureInfo.InvariantCulture), nick);
        }

        public static NetPacket WelcomePacket(string hostNick)
        {
            return new NetPacket(Welcome, Version.ToString(CultureInfo.InvariantCulture), hostNick);
        }

        public static NetPacket StartPacket(string hostNick, string guestNick, PlayerColor hostSide)
        {
            return StartPacket(hostNick, guestNick, hostSide, "Комната", 0, false);
        }

        public static NetPacket StartPacket(string hostNick, string guestNick, PlayerColor hostSide,
            string roomName, int timerTotalMs, bool hasPassword, bool catapultEnabled = false,
            bool botEnabled = false, bool isObserver = false)
        {
            return new NetPacket(Start, hostNick, guestNick, ((int)hostSide).ToString(CultureInfo.InvariantCulture),
                roomName ?? string.Empty, timerTotalMs.ToString(CultureInfo.InvariantCulture), hasPassword ? "1" : "0",
                catapultEnabled ? "1" : "0", botEnabled ? "1" : "0", isObserver ? "1" : "0");
        }

        public static StartInfo ParseStart(NetPacket packet)
        {
            if (packet == null || packet.Type != Start || packet.Fields.Length < 3)
            {
                return null;
            }
            string hostNick, guestNick;
            if (!NicknameRules.TryNormalizeRemote(packet.Get(0), out hostNick)
                || !NicknameRules.TryNormalizeRemote(packet.Get(1), out guestNick))
            {
                return null;
            }
            string roomName;
            string error;
            string rawRoom = packet.Get(3);
            if (string.IsNullOrEmpty(rawRoom) || !RoomRules.TryNormalizeRoomName(rawRoom, out roomName, out error))
            {
                roomName = "Комната";
            }
            int timerTotalMs = packet.GetInt(4, 0);
            if (timerTotalMs < 0 || timerTotalMs > 24 * 60 * 60 * 1000) timerTotalMs = 0;
            int hostSide = packet.GetInt(2, 0) == 1 ? 1 : 0;
            return new StartInfo
            {
                HostNick = hostNick,
                GuestNick = guestNick,
                HostSide = hostSide,
                RoomName = roomName,
                TimerTotalMs = timerTotalMs,
                HasPassword = packet.GetBool(5),
                CatapultEnabled = packet.GetBool(6),
                BotEnabled = packet.GetBool(7),
                IsObserver = packet.GetBool(8)
            };
        }

        public static NetPacket SnapshotPacket(GameSnapshot s)
        {
            return new NetPacket(Snapshot,
                s.Revision.ToString(CultureInfo.InvariantCulture),
                ((int)s.SideToMove).ToString(CultureInfo.InvariantCulture),
                s.SelectedIndex.ToString(CultureInfo.InvariantCulture),
                JoinInts(s.Allowed),
                JoinInts(s.CaptureAllowed),
                ((int)s.Phase).ToString(CultureInfo.InvariantCulture),
                s.Winner.ToString(CultureInfo.InvariantCulture),
                s.InCheck ? "1" : "0",
                s.PromotionSquare.ToString(CultureInfo.InvariantCulture),
                s.LastFrom.ToString(CultureInfo.InvariantCulture),
                s.LastTo.ToString(CultureInfo.InvariantCulture),
                JoinInts(s.PieceCodes),
                JoinInts(s.PieceIds),
                string.Join("\n", s.Log),
                s.WhiteTimeMs.ToString(CultureInfo.InvariantCulture),
                s.BlackTimeMs.ToString(CultureInfo.InvariantCulture),
                s.TimerTotalMs.ToString(CultureInfo.InvariantCulture),
                s.PointsWhite.ToString(CultureInfo.InvariantCulture),
                s.PointsBlack.ToString(CultureInfo.InvariantCulture),
                s.Round.ToString(CultureInfo.InvariantCulture),
                s.LastScoreEvent ?? string.Empty,
                s.CatapultEnabled ? "1" : "0",
                s.CatapultLoadedWhiteCode.ToString(CultureInfo.InvariantCulture),
                s.CatapultLoadedWhiteId.ToString(CultureInfo.InvariantCulture),
                s.CatapultLoadedBlackCode.ToString(CultureInfo.InvariantCulture),
                s.CatapultLoadedBlackId.ToString(CultureInfo.InvariantCulture),
                JoinInts(s.CatapultUsedIds),
                JoinInts(s.CapturedByWhite),
                JoinInts(s.CapturedByBlack));
        }

        /// <summary>Строгий разбор снимка: битые или неполные данные отклоняются.</summary>
        public static GameSnapshot ParseSnapshot(NetPacket packet)
        {
            if (packet == null || packet.Type != Snapshot || packet.Fields.Length < FieldCount)
            {
                return null;
            }
            int revision, side, selected, phase, winner, promo, lastFrom, lastTo;
            if (!TryInt(packet, FRevision, out revision)
                || !TryInt(packet, FSide, out side) || (side != 0 && side != 1)
                || !TryInt(packet, FSelected, out selected) || (selected < -1 || selected >= BoardGeometry.Size)
                || !TryInt(packet, FPhase, out phase) || phase < 0 || phase > 6
                || !TryInt(packet, FWinner, out winner) || winner < -1 || winner > 1
                || !TryInt(packet, FPromotion, out promo) || (promo < -1 || promo >= BoardGeometry.Size)
                || !TryInt(packet, FLastFrom, out lastFrom) || (lastFrom < -1 || lastFrom >= BoardGeometry.Size)
                || !TryInt(packet, FLastTo, out lastTo) || (lastTo < -1 || lastTo >= BoardGeometry.Size))
            {
                return null;
            }

            int[] allowed = ParseIntList(packet.Get(FAllowed), -1, BoardGeometry.Size - 1);
            int[] captureAllowed = ParseIntList(packet.Get(FCaptureAllowed), -1, BoardGeometry.Size - 1);
            int[] codes = ParseIntList(packet.Get(FPieceCodes), 0, 16);
            int[] ids = ParseIntList(packet.Get(12), 0, int.MaxValue);
            if (allowed == null || captureAllowed == null || codes == null || ids == null)
            {
                return null;
            }
            if (codes.Length != BoardGeometry.Size || ids.Length != BoardGeometry.Size)
            {
                return null;
            }
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                if ((codes[i] == 0) != (ids[i] == 0))
                {
                    return null;
                }
            }

            string logField = packet.Get(13);
            string[] log = string.IsNullOrEmpty(logField) ? new string[0] : logField.Split('\n');
            long whiteMs = packet.GetLong(FWhiteTimeMs, -1);
            long blackMs = packet.GetLong(FBlackTimeMs, -1);
            int timerTotalMs;
            if (whiteMs < 0 || blackMs < 0 || !TryInt(packet, FTimerTotalMs, out timerTotalMs)
                || timerTotalMs < 0 || timerTotalMs > 24 * 60 * 60 * 1000)
            {
                return null;
            }
            int pointsWhite, pointsBlack, round;
            if (!TryInt(packet, FPointsWhite, out pointsWhite) || pointsWhite < 0 || pointsWhite > 2
                || !TryInt(packet, FPointsBlack, out pointsBlack) || pointsBlack < 0 || pointsBlack > 2
                || !TryInt(packet, FRound, out round) || round < 1 || round > 100000)
            {
                return null;
            }
            string lastScoreEvent = packet.Get(FLastScoreEvent) ?? string.Empty;
            if (lastScoreEvent.Length > 2000) return null;
            int capWhiteCode, capWhiteId, capBlackCode, capBlackId;
            if (!TryInt(packet, FCatapultWhiteCode, out capWhiteCode) || capWhiteCode < 0 || capWhiteCode > 16
                || !TryInt(packet, FCatapultWhiteId, out capWhiteId) || capWhiteId < 0
                || !TryInt(packet, FCatapultBlackCode, out capBlackCode) || capBlackCode < 0 || capBlackCode > 16
                || !TryInt(packet, FCatapultBlackId, out capBlackId) || capBlackId < 0
                || (capWhiteCode == 0) != (capWhiteId == 0)
                || (capBlackCode == 0) != (capBlackId == 0))
            {
                return null;
            }
            int[] catapultUsed = ParseIntList(packet.Get(FCatapultUsedIds), 1, int.MaxValue);
            int[] capturedWhite = ParseIntList(packet.Get(FCapturedByWhite), 1, 16);
            int[] capturedBlack = ParseIntList(packet.Get(FCapturedByBlack), 1, 16);
            if (catapultUsed == null || capturedWhite == null || capturedBlack == null) return null;

            return new GameSnapshot
            {
                Revision = revision,
                SideToMove = (PlayerColor)side,
                SelectedIndex = selected,
                Allowed = allowed,
                CaptureAllowed = captureAllowed,
                Phase = (GamePhase)phase,
                Winner = winner,
                InCheck = packet.GetBool(FInCheck),
                PromotionSquare = promo,
                LastFrom = lastFrom,
                LastTo = lastTo,
                PieceCodes = codes,
                PieceIds = ids,
                Log = log,
                WhiteTimeMs = whiteMs,
                BlackTimeMs = blackMs,
                TimerTotalMs = timerTotalMs,
                PointsWhite = pointsWhite,
                PointsBlack = pointsBlack,
                Round = round,
                LastScoreEvent = lastScoreEvent,
                CatapultEnabled = packet.GetBool(FCatapultEnabled),
                CatapultLoadedWhiteCode = capWhiteCode,
                CatapultLoadedWhiteId = capWhiteId,
                CatapultLoadedBlackCode = capBlackCode,
                CatapultLoadedBlackId = capBlackId,
                CatapultUsedIds = catapultUsed,
                CapturedByWhite = capturedWhite,
                CapturedByBlack = capturedBlack
            };
        }

        public static NetPacket SelectPacket(int square)
        {
            return new NetPacket(Select, square.ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket StepPacket(int from, int to)
        {
            return new NetPacket(Step, from.ToString(CultureInfo.InvariantCulture), to.ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket PromotePacket(PieceType choice)
        {
            return new NetPacket(Promote, ((int)choice).ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket DragPacket(int pieceId, float x, float z)
        {
            return new NetPacket(Drag, pieceId.ToString(CultureInfo.InvariantCulture),
                x.ToString("R", CultureInfo.InvariantCulture), z.ToString("R", CultureInfo.InvariantCulture));
        }

        public static NetPacket CatapultLoadPacket(int selectedCell)
        {
            return new NetPacket(CatapultLoad, selectedCell.ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket CatapultFirePacket(int aimedCell)
        {
            return new NetPacket(CatapultFire, aimedCell.ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket LeavePacket(string reason)
        {
            return new NetPacket(Leave, reason ?? string.Empty);
        }

        public static NetPacket ErrorPacket(string message)
        {
            return new NetPacket(Error, message ?? string.Empty);
        }

        // ── Авторизация комнаты по паролю (после TCP-подключения) ──

        public static NetPacket AuthRequiredPacket(string roomName)
        {
            return new NetPacket(AuthRequired, roomName ?? string.Empty);
        }

        public static NetPacket AuthAnswerPacket(string password)
        {
            return new NetPacket(AuthAnswer, password ?? string.Empty);
        }

        public static NetPacket AuthFailPacket(string message)
        {
            return new NetPacket(AuthFail, message ?? string.Empty);
        }

        // ── Таймер комнаты: хост периодически рассылает остатки времени ──

        public static NetPacket ClockPacket(long whiteMs, long blackMs)
        {
            return new NetPacket(Clock,
                Math.Max(0, whiteMs).ToString(CultureInfo.InvariantCulture),
                Math.Max(0, blackMs).ToString(CultureInfo.InvariantCulture));
        }

        // ── Текстовый чат комнаты ──

        public static NetPacket ChatSendPacket(string text)
        {
            return new NetPacket(ChatSend, text ?? string.Empty);
        }

        public static NetPacket ChatMessagePacket(ChatEntry entry)
        {
            return new NetPacket(ChatMsg, entry.Sender ?? string.Empty, entry.Text ?? string.Empty,
                entry.UtcTicks.ToString(CultureInfo.InvariantCulture));
        }

        public static NetPacket ChatHistoryPacket(IList<ChatEntry> entries)
        {
            entries = entries ?? new List<ChatEntry>();
            var fields = new List<string>(1 + entries.Count * 3);
            fields.Add(entries.Count.ToString(CultureInfo.InvariantCulture));
            foreach (ChatEntry entry in entries)
            {
                fields.Add(entry.Sender ?? string.Empty);
                fields.Add(entry.Text ?? string.Empty);
                fields.Add(entry.UtcTicks.ToString(CultureInfo.InvariantCulture));
            }
            return new NetPacket(ChatHistory, fields.ToArray());
        }

        public static ChatEntry ParseChatMessage(NetPacket packet)
        {
            if (packet == null || packet.Type != ChatMsg || packet.Fields.Length < 3)
            {
                return null;
            }
            return ParseChatEntryFields(packet.Get(0), packet.Get(1), packet.Get(2));
        }

        public static List<ChatEntry> ParseChatHistory(NetPacket packet)
        {
            if (packet == null || packet.Type != ChatHistory || packet.Fields.Length < 1)
            {
                return null;
            }
            int count = packet.GetInt(0, -1);
            if (count < 0 || count > ChatRules.MaxHistory || packet.Fields.Length < 1 + count * 3)
            {
                return null;
            }
            var result = new List<ChatEntry>(count);
            for (int i = 0; i < count; i++)
            {
                int b = 1 + i * 3;
                ChatEntry entry = ParseChatEntryFields(packet.Get(b), packet.Get(b + 1), packet.Get(b + 2));
                if (entry != null) result.Add(entry);
            }
            return result;
        }

        private static ChatEntry ParseChatEntryFields(string rawSender, string rawText, string rawTicks)
        {
            string sender, error;
            if (!NicknameRules.TryNormalizeRemote(rawSender, out sender))
            {
                sender = string.IsNullOrEmpty(rawSender) ? "Игрок" : rawSender.Trim();
            }
            string text;
            if (!ChatRules.TryNormalize(rawText, out text, out error))
            {
                return null;
            }
            long ticks;
            if (!long.TryParse(rawTicks, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks) || ticks < 0)
            {
                ticks = 0;
            }
            return new ChatEntry(sender, text, ticks);
        }

        private static bool TryInt(NetPacket packet, int index, out int value)
        {
            return int.TryParse(packet.Get(index), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static string JoinInts(IEnumerable<int> values)
        {
            var list = new List<string>();
            foreach (int v in values)
            {
                list.Add(v.ToString(CultureInfo.InvariantCulture));
            }
            return string.Join(",", list);
        }

        /// <summary>Разбор списка целых через запятую. При ошибке возвращает null.</summary>
        public static int[] ParseIntList(string text, int min, int max)
        {
            if (text == null)
            {
                return null;
            }
            if (text.Length == 0)
            {
                return new int[0];
            }
            string[] parts = text.Split(',');
            int[] result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int value;
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                    || value < min || value > max)
                {
                    return null;
                }
                result[i] = value;
            }
            return result;
        }
    }
}
