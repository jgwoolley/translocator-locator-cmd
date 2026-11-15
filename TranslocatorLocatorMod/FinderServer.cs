using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>
/// The server half of the lantern. Once a second, for each player holding a charged lantern (either hand): picks the nearest broken
/// translocator, tells the player's client where it is (once, and again whenever it changes), uses up charge, and notices when the
/// translocator turns out to be repaired.
/// <para>
/// Translocators are found through the structures worldgen recorded in the loaded map regions (<see cref="IMapRegion.GeneratedStructures"/>,
/// vanilla's "gates"), so they are sensed long before their chunks are loaded. A gate is a few blocks across, so the middle of its box
/// is close enough until its chunk loads; then the box is searched for the translocator block itself.
/// </para>
/// </summary>
public sealed class FinderServer
{
    private const int TickMs = 1000;

    /// <summary>The charge is written to the stack every second, but only sent to the client this often (seconds).</summary>
    private const int SyncEverySeconds = 5;

    /// <summary>When nothing was found, look again this often (milliseconds).</summary>
    private const long RetryMs = 15_000;

    private readonly ICoreServerAPI sapi;
    private readonly FinderConfig config;
    private readonly IServerNetworkChannel channel;
    private readonly Dictionary<string, Session> sessions = new();

    public FinderServer(ICoreServerAPI sapi, FinderConfig config, IServerNetworkChannel channel)
    {
        this.sapi = sapi;
        this.config = config;
        this.channel = channel;
        sapi.Event.RegisterGameTickListener(Tick, TickMs);
        sapi.Event.PlayerDisconnect += player => sessions.Remove(player.PlayerUID);
    }

    /// <summary>A broken translocator to lead to. <see cref="Key"/> is its structure's corner (one translocator per gate);
    /// <see cref="Exact"/> once the translocator block itself was found, otherwise <see cref="Pos"/> is the middle of the box.</summary>
    private sealed record Candidate((int X, int Y, int Z) Key, BlockPos Pos, Cuboidi Box, bool Exact);

    private sealed class Session
    {
        public bool Searching;
        public Candidate? Target;
        public readonly HashSet<(int X, int Y, int Z)> Skipped = [];
        public long NextSearchMs;
        public bool ToldNothingFound;
        public int SecondsSinceSync;
    }

    private Session SessionOf(IServerPlayer player)
    {
        if (!sessions.TryGetValue(player.PlayerUID, out var session)) sessions[player.PlayerUID] = session = new Session();
        return session;
    }

    private void Tick(float dt)
    {
        foreach (var p in sapi.World.AllOnlinePlayers)
            if (p is IServerPlayer player && player.ConnectionState == EnumClientState.Playing && player.Entity != null)
                TickPlayer(player, dt);
    }

    private void TickPlayer(IServerPlayer player, float dt)
    {
        var session = SessionOf(player);
        var slot = BlockTranslocatorFinder.HeldFinderSlot(player.Entity);
        var charge = FinderRules.GetCharge(slot?.Itemstack);
        if (slot == null || charge <= 0 || player.WorldData.CurrentGameMode == EnumGameMode.Spectator)
        {
            if (session.Searching) Stop(player, session, null);
            return;
        }

        if (!session.Searching)
        {
            session.Searching = true;
            session.ToldNothingFound = false;
            Retarget(player, session, null);
        }
        else
        {
            Recheck(player, session);
        }

        if (player.WorldData.CurrentGameMode == EnumGameMode.Creative && !config.DrainInCreative) return;
        charge = FinderRules.Drain(charge, dt, config.SecondsPerGear);
        FinderRules.SetCharge(slot.Itemstack!, charge);
        if (charge <= 0)
        {
            slot.MarkDirty();
            Stop(player, session, "nf3ttranslocatorlocator:notice-spent");
            return;
        }
        if (++session.SecondsSinceSync >= SyncEverySeconds)
        {
            session.SecondsSinceSync = 0;
            slot.MarkDirty();
        }
    }

    /// <summary>Right-click in the air: lead to the next nearest instead. Once every one in range was skipped, they all count again.</summary>
    public void Skip(IServerPlayer player)
    {
        var session = SessionOf(player);
        if (!session.Searching) return;
        if (session.Target != null) session.Skipped.Add(session.Target.Key);
        if (Nearest(player, session.Skipped) == null && session.Skipped.Count > 0)
        {
            session.Skipped.Clear();
            Retarget(player, session, "nf3ttranslocatorlocator:notice-wrapped");
            return;
        }
        Retarget(player, session, "nf3ttranslocatorlocator:notice-next");
    }

    private void Stop(IServerPlayer player, Session session, string? notice)
    {
        session.Searching = false;
        session.Target = null;
        channel.SendPacket(new FinderSignalPacket { Searching = false, Notice = notice }, player);
    }

    /// <summary>Called every tick while searching: look again after nothing was found, sharpen a target whose chunk has loaded, and
    /// move on when the target was repaired.</summary>
    private void Recheck(IServerPlayer player, Session session)
    {
        var target = session.Target;
        if (target == null)
        {
            if (sapi.World.ElapsedMilliseconds >= session.NextSearchMs) Retarget(player, session, null);
            return;
        }
        if (!IsLoaded(target.Box)) return;

        var broken = BrokenTranslocatorIn(target.Box);
        if (broken == null)
        {
            session.Skipped.Add(target.Key);
            Retarget(player, session, "nf3ttranslocatorlocator:notice-repaired");
            return;
        }
        if (target.Exact && broken.Equals(target.Pos)) return;
        session.Target = target with { Pos = broken, Exact = true };
        Send(player, session, null);
    }

    private void Retarget(IServerPlayer player, Session session, string? notice)
    {
        session.Target = Nearest(player, session.Skipped);
        if (session.Target == null)
        {
            session.NextSearchMs = sapi.World.ElapsedMilliseconds + RetryMs;
            // Say so once per search, not every retry.
            if (session.ToldNothingFound && notice == null) return;
            session.ToldNothingFound = true;
            notice = "nf3ttranslocatorlocator:notice-none";
        }
        Send(player, session, notice);
    }

    private void Send(IServerPlayer player, Session session, string? notice)
    {
        var target = session.Target;
        channel.SendPacket(new FinderSignalPacket
        {
            Searching = true,
            Found = target != null,
            X = target?.Pos.X ?? 0,
            Y = target?.Pos.Y ?? 0,
            Z = target?.Pos.Z ?? 0,
            Notice = notice,
            ConeFarDegrees = config.ConeFarDegrees,
            ConeNearDegrees = config.ConeNearDegrees,
            FarDistance = config.FarDistance,
            NearDistance = config.NearDistance,
            ArrowRange = config.ArrowRange,
        }, player);
    }

    /// <summary>The nearest broken translocator within <see cref="FinderConfig.SearchRadius"/> of the player, leaving out skipped ones.</summary>
    private Candidate? Nearest(IServerPlayer player, HashSet<(int X, int Y, int Z)> skipped)
    {
        var from = player.Entity.Pos;
        var radius = config.SearchRadius;
        var seen = new HashSet<(int X, int Y, int Z)>();
        Candidate? best = null;
        var bestDistance = double.MaxValue;

        foreach (var region in sapi.WorldManager.AllLoadedMapRegions.Values.ToArray())
        {
            GeneratedStructure[] structures;
            lock (region.GeneratedStructures) structures = region.GeneratedStructures.ToArray();
            foreach (var structure in structures)
            {
                if (!FinderRules.IsTranslocatorStructure(structure.Code, config.StructureCodes)) continue;
                var box = structure.Location;
                var key = (box.X1, box.Y1, box.Z1);
                if (skipped.Contains(key) || !seen.Add(key)) continue;

                var middle = new BlockPos((box.X1 + box.X2) / 2, (box.Y1 + box.Y2) / 2, (box.Z1 + box.Z2) / 2);
                double dx = middle.X + 0.5 - from.X, dz = middle.Z + 0.5 - from.Z;
                if (dx * dx + dz * dz > (double)radius * radius) continue;

                var candidate = new Candidate(key, middle, box.Clone(), false);
                if (IsLoaded(box))
                {
                    var broken = BrokenTranslocatorIn(box);
                    if (broken == null) continue; // repaired (or taken away)
                    candidate = candidate with { Pos = broken, Exact = true };
                }

                var dy = candidate.Pos.Y + 0.5 - from.Y;
                var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (distance >= bestDistance) continue;
                best = candidate;
                bestDistance = distance;
            }
        }
        return best;
    }

    private bool IsLoaded(Cuboidi box)
    {
        var ba = sapi.World.BlockAccessor;
        var pos = new BlockPos(0, box.Y1, 0);
        foreach (var x in new[] { box.X1, box.X2 - 1 })
        foreach (var z in new[] { box.Z1, box.Z2 - 1 })
        {
            pos.Set(x, box.Y1, z);
            if (ba.GetChunkAtBlockPos(pos) == null) return false;
        }
        return true;
    }

    /// <summary>The first broken translocator block inside <paramref name="box"/> (whose chunks must be loaded), or null.</summary>
    private BlockPos? BrokenTranslocatorIn(Cuboidi box)
    {
        var ba = sapi.World.BlockAccessor;
        var pos = new BlockPos(0, 0, 0);
        for (var x = box.X1; x < box.X2; x++)
        for (var y = box.Y1; y < box.Y2; y++)
        for (var z = box.Z1; z < box.Z2; z++)
        {
            pos.Set(x, y, z);
            if (FinderRules.IsBrokenTranslocator(ba.GetBlock(pos).Code)) return pos.Copy();
        }
        return null;
    }
}
