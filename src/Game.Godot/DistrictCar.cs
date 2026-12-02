using Godot;

namespace CapitalismSim.Game;

public sealed partial class DistrictCar : CharacterBody3D
{
    private const float ForwardSpeed = 8.0f;
    private const float ReverseSpeed = 3.2f;
    private const float DoorOffset = 1.38f;

    [Export] public Camera3D DrivingCamera { get; private set; } = null!;

    public float Speed { get; private set; }
    public bool CanStopToExit => Mathf.Abs(Speed) <= 0.25f;

    public override void _Ready() => ((SpringArm3D)DrivingCamera.GetParent()).AddExcludedObject(GetRid());

    public Vector3 DoorPosition(float side, float standingHeight) => ToGlobal(new Vector3(side * DoorOffset, standingHeight, 0));

    public void Drive(float throttle, float steering, bool brake, float delta)
    {
        float target = brake ? 0 : throttle * (throttle >= 0 ? ForwardSpeed : ReverseSpeed);
        float acceleration = brake || throttle * Speed < 0 ? 12f : throttle == 0 ? 3.5f : 6f;
        Speed = Mathf.MoveToward(Speed, target, acceleration * delta);
        if (steering != 0 && !Mathf.IsZeroApprox(Speed))
        {
            float grip = Mathf.Min(Mathf.Abs(Speed) / 2f, 1f);
            float turn = steering * Mathf.Sign(Speed) * grip * 1.55f * delta;
            var rotated = new Transform3D(GlobalBasis.Rotated(Vector3.Up, turn), GlobalPosition);
            if (!TestMove(rotated, Vector3.Zero, safeMargin: 0.003f, recoveryAsCollision: true))
            {
                GlobalTransform = rotated;
            }
        }

        if (!Mathf.IsZeroApprox(Speed) && MoveAndCollide(-GlobalBasis.Z * Speed * delta) is not null)
        {
            Stop();
        }
    }

    public void Stop() => Speed = 0;
}
