using System.Numerics;
using IndoWildWater.Core.Craft;
using IndoWildWater.Core.Gameplay;

namespace IndoWildWater.Game;

/// <summary>Plays the game by itself, for pictures, tests and the attract mode.</summary>
public sealed class Autopilot
{
    private readonly AiPilot? _paddler;

    public Autopilot(Run run) => _paddler = run is RiverRun river ? new AiPilot(river.Course, 0.75f) : null;

    public PlayerInput Drive(Run run) => run switch
    {
        RiverRun river => _paddler!.Drive(Run.FixedStep, river.Craft, river.Lake is not null && river.NextGate is { } gate ? new Vector2(gate.S, gate.L) : null),
        SurfRun surf => Surf(surf.Rider),
        _ => default,
    };

    private static PlayerInput Surf(SurfRider rider) => new()
    {
        // Slow down for the barrel, then race out of it.
        Drive = rider.Phase < 0.28f && rider.BarrelTime < 1.9f ? -0.8f : 1f,
        Steer = rider.InBarrel ? 0f : MathF.Sin(rider.RideTime * 1.7f) * 0.5f,
        Brace = rider.InBarrel,
    };
}
