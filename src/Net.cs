using InnerNet;
using AmongUs.GameOptions;
using Hazel;
using UnityEngine;

namespace TheCustomRoles;

internal static class Net
{
    public static bool IsHost => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;

    public static bool Alive(PlayerControl? player) =>
        player != null && player.Data != null && !player.Data.Disconnected && !player.Data.IsDead;

    public static List<PlayerControl> Players()
    {
        var list = new List<PlayerControl>();
        if (PlayerControl.AllPlayerControls == null) return list;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected) list.Add(player);
        return list;
    }

    public static List<PlayerControl> AlivePlayers() => Players().Where(Alive).ToList();

    public static PlayerControl? Find(byte id)
    {
        if (PlayerControl.AllPlayerControls == null) return null;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.PlayerId == id) return player;
        return null;
    }

    public static string Name(PlayerControl player) =>
        Game.RealNames.TryGetValue(player.PlayerId, out var name) ? name : player.Data.PlayerName;

    public static string Name(byte id)
    {
        if (Game.RealNames.TryGetValue(id, out var name)) return name;
        var player = Find(id);
        return player != null && player.Data != null ? player.Data.PlayerName : "Unknown";
    }

    public static PlayerControl? FindByName(string query)
    {
        query = query.Trim();
        if (query.Length == 0) return null;
        var players = Players();
        if (byte.TryParse(query, out var id))
        {
            var byId = players.FirstOrDefault(player => player.PlayerId == id);
            if (byId != null) return byId;
        }
        var exact = players.FirstOrDefault(player => Name(player).Equals(query, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;
        var partial = players.Where(player => Name(player).StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToList();
        return partial.Count == 1 ? partial[0] : null;
    }

    private static MessageWriter Start(uint netId, RpcCalls call, int clientId)
    {
        RpcQueue.FlushNow();
        return AmongUsClient.Instance.StartRpcImmediately(netId, (byte)call, SendOption.Reliable, clientId);
    }

    private static void Finish(MessageWriter writer) => AmongUsClient.Instance.FinishRpcImmediately(writer);

    public static void SetRoleFor(PlayerControl target, RoleTypes role, PlayerControl viewer)
    {
        if (target == null || viewer == null) return;
        if (!viewer.AmOwner && viewer.OwnerId < 0) return;
        if (viewer.AmOwner)
        {
            target.roleAssigned = false;
            target.StartCoroutine(target.CoSetRole(role, true));
            return;
        }
        RpcQueue.Add(viewer.OwnerId, target.NetId, RpcCalls.SetRole, 8, w =>
        {
            w.Write((ushort)role);
            w.Write(true);
        });
    }

    public static void SetRoleGlobal(PlayerControl target, RoleTypes role)
    {
        if (RoleStart.Redirect(target, role)) return;
        target.roleAssigned = false;
        target.StartCoroutine(target.CoSetRole(role, true));
        RpcQueue.Add(-1, target.NetId, RpcCalls.SetRole, 8, w =>
        {
            w.Write((ushort)role);
            w.Write(true);
        });
    }

    public static void SetNameFor(PlayerControl target, string name, PlayerControl viewer)
    {
        if (target == null || target.Data == null || viewer == null) return;
        if (viewer.AmOwner)
        {
            if (target.cosmetics != null && target.cosmetics.nameText != null)
                target.cosmetics.nameText.text = name;
            return;
        }
        if (viewer.OwnerId < 0) return;
        SendName(target, name, viewer.OwnerId);
    }

    public static void SetNameGlobal(PlayerControl target, string name)
    {
        if (target == null || target.Data == null) return;
        target.Data.DefaultOutfit.PlayerName = name;
        if (target.cosmetics != null && target.cosmetics.nameText != null)
            target.cosmetics.nameText.text = name;
        SendName(target, name, -1);
    }

    private static void SendName(PlayerControl target, string name, int clientId)
    {
        var dataId = target.Data.NetId;
        RpcQueue.Add(clientId, target.NetId, RpcCalls.SetName, 8 + name.Length * 2, w =>
        {
            w.Write(dataId);
            w.Write(name);
        });
    }

    public static bool MurderSent;

    public static bool Protected(PlayerControl? target) =>
        target != null && target.protectedByGuardianId > -1;

    public static void Kill(PlayerControl killer, PlayerControl target)
    {
        if (!Alive(target)) return;
        if (Protected(target))
        {
            Block(killer, target);
            return;
        }
        MurderSent = true;
        var flags = MurderResultFlags.DecisionByHost | MurderResultFlags.Succeeded;
        killer.MurderPlayer(target, flags);
        var writer = Start(killer.NetId, RpcCalls.MurderPlayer, -1);
        writer.WriteNetObject(target);
        writer.Write((int)flags);
        Finish(writer);
    }

    public static void Block(PlayerControl killer, PlayerControl target)
    {
        MurderSent = true;
        if (killer.AmOwner)
        {
            killer.MurderPlayer(target, MurderResultFlags.FailedProtected);
            return;
        }
        if (killer.OwnerId < 0) return;
        var writer = Start(killer.NetId, RpcCalls.MurderPlayer, killer.OwnerId);
        writer.WriteNetObject(target);
        writer.Write((int)MurderResultFlags.FailedProtected);
        Finish(writer);
    }

    public static void CancelKill(PlayerControl killer, PlayerControl target)
    {
        if (killer == null || target == null) return;
        killer.isKilling = false;
        if (killer.AmOwner || killer.OwnerId < 0) return;
        var writer = Start(killer.NetId, RpcCalls.MurderPlayer, killer.OwnerId);
        writer.WriteNetObject(target);
        writer.Write((int)MurderResultFlags.FailedError);
        Finish(writer);
    }

    public static void Exile(PlayerControl target)
    {
        if (!Alive(target)) return;
        target.Exiled();
        Finish(Start(target.NetId, RpcCalls.Exiled, -1));
    }

    public const string ModTitle = "<#FFD54A>The Custom Roles</color>";
    public const string PrivateTitle = "<#7FD4FF>Private message (only you can see this)</color>";

    public static void Whisper(PlayerControl target, string text, string title = PrivateTitle)
    {
        if (target == null || target.Data == null || target.Data.Disconnected) return;
        if (!target.AmOwner && target.OwnerId < 0) return;
        var sender = Sender(target);
        if (sender == null) return;
        if (target.AmOwner)
        {
            Local(sender, text, title);
            return;
        }
        Remote(sender, target.OwnerId, text, title, Game.DisplayNameFor(sender, target));
    }

    public static void Broadcast(string text, string title = ModTitle)
    {
        var sender = Sender(null);
        if (sender == null) return;
        Local(sender, text, title);
        if (!Players().Any(player => !player.AmOwner && player.OwnerId >= 0)) return;
        Remote(sender, -1, text, title, Name(sender));
    }

    private static PlayerControl? Sender(PlayerControl? recipient)
    {
        var host = PlayerControl.LocalPlayer;
        if (Alive(host)) return host;
        if (recipient != null && Alive(recipient)) return recipient;
        var alive = AlivePlayers().Where(player => player.OwnerId >= 0).OrderBy(player => player.PlayerId).FirstOrDefault();
        return alive ?? host;
    }

    private static void Local(PlayerControl sender, string text, string title)
    {
        if (!HudManager.InstanceExists || HudManager.Instance.Chat == null) return;
        var outfit = sender.Data.DefaultOutfit;
        var previous = outfit.PlayerName;
        var shown = sender.cosmetics != null && sender.cosmetics.nameText != null ? sender.cosmetics.nameText.text : null;
        try
        {
            sender.SetName(title);
            outfit.PlayerName = title;
            HudManager.Instance.Chat.AddChat(sender, text, false);
        }
        finally
        {
            sender.SetName(previous);
            outfit.PlayerName = previous;
            if (shown != null && sender.cosmetics != null && sender.cosmetics.nameText != null)
                sender.cosmetics.nameText.text = shown;
        }
    }

    private static void Remote(PlayerControl sender, int clientId, string text, string title, string restore)
    {
        var first = true;
        foreach (var chunk in Split(text))
        {
            var wrapped = string.Join("\n", chunk.Split('\n').Select(line => Game.Wrap(line, 55)));
            var body = $"<size=80%><#000000>{wrapped}</color></size>";
            var header = first ? $"{title}\n{body}" : body;
            var id = sender.PlayerId;
            ChatQueue.Add(() =>
            {
                var from = Find(id);
                if (from == null || from.Data == null || from.Data.Disconnected) from = Sender(null);
                if (from == null || from.Data == null) return;
                var back = restore;
                if (clientId < 0) back = Name(from);
                else
                {
                    var viewer = Players().FirstOrDefault(player => player.OwnerId == clientId);
                    if (viewer == null) return;
                    back = Game.DisplayNameFor(from, viewer);
                }
                SendName(from, header, clientId);
                RpcQueue.Add(clientId, from.NetId, RpcCalls.SendChat, 8, w => w.Write("\n"));
                SendName(from, back, clientId);
                if (clientId < 0 && Game.Active && !Game.Ended) Game.RefreshTarget(from);
            });
            first = false;
        }
    }

    private static IEnumerable<string> Split(string text)
    {
        const int limit = 240;
        while (text.Length > limit)
        {
            var cut = text.LastIndexOf('\n', limit);
            if (cut <= 0) cut = text.LastIndexOf(' ', limit);
            if (cut <= 0) cut = limit;
            yield return text[..cut];
            text = text[cut..].TrimStart();
        }
        if (text.Length > 0) yield return text;
    }
}

internal static class RpcQueue
{
    private sealed class Entry
    {
        public int Client;
        public uint NetId;
        public RpcCalls Call;
        public int Size;
        public Action<MessageWriter> Write = null!;
    }

    private static readonly Queue<Entry> Pending = new();
    private static float windowStart;
    private static int sent;
    private const int PerSecond = 12;

    public static bool Busy => Pending.Count > 0;

    public static void Add(int client, uint netId, RpcCalls call, int size, Action<MessageWriter> write) =>
        Pending.Enqueue(new Entry { Client = client, NetId = netId, Call = call, Size = size + 12, Write = write });

    public static void Clear() => Pending.Clear();

    public static void Tick()
    {
        if (Pending.Count == 0) return;
        var now = Time.realtimeSinceStartup;
        if (now - windowStart >= 1f)
        {
            windowStart = now;
            sent = 0;
        }
        var budget = 1;
        var rate = BigLobbies.Crowded ? 30 : PerSecond;
        while (Pending.Count > 0 && sent < rate && budget-- > 0)
        {
            SendPacket();
            sent++;
        }
    }

    public static void FlushNow()
    {
        while (Pending.Count > 0)
        {
            SendPacket();
            sent++;
        }
    }

    private static void SendPacket()
    {
        var client = AmongUsClient.Instance;
        if (client == null || !client.AmHost)
        {
            Pending.Clear();
            return;
        }

        var limit = Math.Max(1, client.GetMaxMessagePackingLimit());
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            var first = Pending.Peek().Client;
            var packed = first >= 0 && client.NetworkMode == NetworkModes.OnlineGame;
            if (packed)
            {
                writer.StartMessage(26);
                writer.WritePacked(client.GameId);
            }

            var count = 0;
            var open = int.MinValue;
            while (Pending.Count > 0 && count < limit)
            {
                var next = Pending.Peek();
                if (count > 0 && writer.Length + next.Size > 1000) break;
                if (packed ? next.Client < 0 : next.Client != first) break;
                Pending.Dequeue();

                if (next.Client != open)
                {
                    if (open != int.MinValue) writer.EndMessage();
                    if (next.Client < 0)
                    {
                        writer.StartMessage(5);
                        writer.Write(client.GameId);
                    }
                    else
                    {
                        writer.StartMessage(6);
                        writer.Write(client.GameId);
                        writer.WritePacked(next.Client);
                    }
                    open = next.Client;
                }

                writer.StartMessage(2);
                writer.WritePacked(next.NetId);
                writer.Write((byte)next.Call);
                next.Write(writer);
                writer.EndMessage();
                count++;
            }
            writer.EndMessage();
            if (packed) writer.EndMessage();
            client.SendOrDisconnect(writer);
        }
        finally
        {
            writer.Recycle();
        }
    }
}

internal static class ChatQueue
{
    private static readonly Queue<Action> Pending = new();
    private static float next;

    public static void Add(Action send) => Pending.Enqueue(send);

    public static void Clear() => Pending.Clear();

    public static void FlushNow()
    {
        while (Pending.Count > 0) Pending.Dequeue()();
    }

    public static void Tick()
    {
        if (Pending.Count == 0 || Time.realtimeSinceStartup < next) return;
        next = Time.realtimeSinceStartup + 0.15f;
        Pending.Dequeue()();
    }
}
