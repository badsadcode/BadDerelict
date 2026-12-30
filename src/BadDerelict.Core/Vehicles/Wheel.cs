using System.Numerics;

namespace BadDerelict.Core.Vehicles;

/// <summary>What makes a part of a vehicle's running gear move. Everything else is a door, or slides and swings like one.</summary>
public enum Turns
{
    /// <summary>Opens: slides or swings by its own data.</summary>
    Open,
    /// <summary>Arm hinged on the chassis. Swings about its axis when the ground pushes the wheel up.</summary>
    Suspension,
    /// <summary>End of an arm that holds the wheel. Turns back by the angle of the arm, so the wheel stays upright, and steers about the vertical.</summary>
    Hub,
    /// <summary>Rolls about X.</summary>
    Wheel,
    /// <summary>Half of a shock absorber, which always points at the other half.</summary>
    Damper,
}

/// <summary>One driven wheel, as data for a physics engine. Lengths in metres, angles in degrees.</summary>
/// <param name="Centre">At rest, on level ground at y = 0.</param>
/// <param name="Axis">Axis its suspension swings about; positive angles lift the wheel.</param>
/// <param name="Up">Swing of the arm when pushed all the way up.</param>
/// <param name="Down">The same when hanging free.</param>
/// <param name="Steer">Lock to the left. Negative for rear wheels that steer the other way, zero for those that do not.</param>
/// <param name="Travel">Height the wheel gains and loses.</param>
public sealed record Wheel(string Name, Vector3 Centre, float Radius, float Width, Vector3 Axis, float Up, float Down, float Steer, float Travel)
{
    public float Swing(Drive d) => d.Bounce > 0 ? d.Bounce * Up : d.Bounce * Down;
}

/// <summary>How a vehicle's running gear stands.</summary>
/// <param name="Steer">-1 is full lock to the right, 1 to the left.</param>
/// <param name="Bounce">-1 is hanging free, 1 pushed all the way up.</param>
/// <param name="Distance">Metres rolled forward.</param>
public readonly record struct Drive(float Steer, float Bounce, float Distance);
