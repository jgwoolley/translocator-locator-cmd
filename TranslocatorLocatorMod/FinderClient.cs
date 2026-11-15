using Nf3t.VintageStory.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace Nf3t.VintageStory.TranslocatorLocator;

/// <summary>
/// The client half of the lantern. The server sends where the sensed translocator is when it changes (<see cref="FinderSignalPacket"/>);
/// from that, every few frames, this works out how well the player faces it (the same maths as Translocator Navigator's signal
/// display, <see cref="SignalShape"/>), and turns that into the held light's pulse and a hum. Translocator Navigator, when installed,
/// draws the meter, rings and arrow; it is told through the event bus, so neither mod needs the other.
/// </summary>
public sealed class FinderClient : IDisposable
{
    public const string NavigatorModId = "nf3ttranslocatornavigator";
    public const string SignalEvent = "nf3ttranslocatornavigator:signal";
    public const string SignalClearEvent = "nf3ttranslocatornavigator:signal-clear";

    private const int TickMs = 50;
    private static readonly AssetLocation HumSound = new("game:sounds/effect/translocate-idle");
    private static readonly AssetLocation PulseSound = new("game:sounds/tick");

    /// <summary>Set while the client side runs; the lantern block reads its light from here.</summary>
    public static FinderClient? Instance { get; private set; }

    private readonly ICoreClientAPI capi;
    private readonly long tickListener;
    private SignalShape shape = new();
    private (int X, int Y, int Z)? target;
    private double strength;
    private double phase;
    private ILoadedSound? hum;
    private bool toldAboutNavigator;

    public FinderClient(ICoreClientAPI capi)
    {
        this.capi = capi;
        Instance = this;
        tickListener = capi.Event.RegisterGameTickListener(OnTick, TickMs);
        capi.Event.LeaveWorld += Dispose;
    }

    /// <summary>The server says the held lantern is searching.</summary>
    public bool Searching { get; private set; }

    /// <summary>There is a broken translocator to sense.</summary>
    public bool HasTarget => target != null;

    /// <summary>0 to 1: how bright the held lantern is right now (how well the player faces the target, pulsing).</summary>
    public double LightLevel { get; private set; }

    public bool IsOwnHeldStack(ItemStack stack)
    {
        var entity = capi.World.Player?.Entity;
        return entity != null &&
               (ReferenceEquals(entity.RightHandItemSlot?.Itemstack, stack) || ReferenceEquals(entity.LeftHandItemSlot?.Itemstack, stack));
    }

    public void OnPacket(FinderSignalPacket packet)
    {
        if (!string.IsNullOrEmpty(packet.Notice)) capi.ShowChatMessage(Lang.Get(packet.Notice));

        Searching = packet.Searching;
        if (!packet.Searching || !packet.Found)
        {
            ClearTarget();
            return;
        }

        shape = new SignalShape(packet.ConeFarDegrees, packet.ConeNearDegrees, packet.FarDistance, packet.NearDistance,
            packet.ArrowRange);
        target = (packet.X, packet.Y, packet.Z);

        var tree = new TreeAttribute();
        tree.SetInt("x", packet.X);
        tree.SetInt("y", packet.Y);
        tree.SetInt("z", packet.Z);
        tree.SetString("label", Lang.Get("nf3ttranslocatorlocator:signal-label"));
        tree.SetDouble("coneFar", shape.ConeFarDegrees);
        tree.SetDouble("coneNear", shape.ConeNearDegrees);
        tree.SetDouble("farDistance", shape.FarDistance);
        tree.SetDouble("nearDistance", shape.NearDistance);
        tree.SetDouble("arrowRange", shape.ArrowRange);
        capi.Event.PushEvent(SignalEvent, tree);

        if (!toldAboutNavigator && !capi.ModLoader.IsModEnabled(NavigatorModId))
        {
            toldAboutNavigator = true;
            capi.ShowChatMessage(Lang.Get("nf3ttranslocatorlocator:notice-navigator"));
        }
    }

    private void ClearTarget()
    {
        if (target != null) capi.Event.PushEvent(SignalClearEvent, new TreeAttribute());
        target = null;
        strength = 0;
        LightLevel = 0;
        StopHum();
    }

    private void OnTick(float dt)
    {
        var entity = capi.World.Player?.Entity;
        if (target is not { } t || entity == null) return;

        var pos = entity.Pos;
        double dx = t.X + 0.5 - pos.X, dy = t.Y + 0.5 - pos.Y, dz = t.Z + 0.5 - pos.Z;
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var view = pos.GetViewVector();
        strength = SignalShape.Smooth(strength, shape.StrengthFor(view.X, view.Y, view.Z, dx, dy, dz), dt);

        var previousPhase = phase;
        phase = (phase + dt * shape.PulseRate(distance)) % 1;
        var wave = 0.5 + 0.5 * Math.Sin(2 * Math.PI * phase);
        LightLevel = Math.Clamp(strength * (0.55 + 0.45 * wave), 0, 1);

        // A soft tick on every pulse once the lantern answers; the hum swells and rises with the meter.
        if (phase < previousPhase && strength > 0.15)
            capi.World.PlaySoundAt(PulseSound, entity, null, false, 8, (float)(0.15 + 0.35 * strength));
        UpdateHum();
    }

    private void UpdateHum()
    {
        if (hum == null)
        {
            hum = capi.World.LoadSound(new SoundParams
            {
                Location = HumSound,
                ShouldLoop = true,
                RelativePosition = true,
                DisposeOnFinish = false,
                Volume = 0,
            });
            hum?.Start();
        }
        if (hum == null) return;
        hum.SetVolume((float)(0.04 + 0.4 * strength));
        hum.SetPitch((float)(0.7 + 0.6 * strength));
    }

    private void StopHum()
    {
        if (hum == null) return;
        hum.Stop();
        hum.Dispose();
        hum = null;
    }

    public void Dispose()
    {
        capi.Event.UnregisterGameTickListener(tickListener);
        StopHum();
        if (Instance == this) Instance = null;
    }
}
