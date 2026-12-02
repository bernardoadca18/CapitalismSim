using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private async Task RunDrivingTest()
    {
        try
        {
            Require(!_driving && _session.IsOpen && _camera.Current, "The district did not open on foot.");
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            ToggleVehicle();
            Require(!_driving, "Entered the car from outside the door range.");

            _player.Position = Jobs with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(_session.OnShift, "The job board did not open a shift.");

            _player.GlobalPosition = _car.DoorPosition(-1, Spawn.Y);
            ToggleVehicle();
            Require(_driving && _car.DrivingCamera.Current && _player.CollisionLayer == 0, "The car did not take control.");

            await DriveFor(45, 0, -1);
            ToggleVehicle();
            Require(_car.Speed > 4 && _driving, "Exited while the car was moving.");
            await DriveFor(48, 0, -1);
            await DriveFor(44, 0, 0, brake: true);
            Require(_car.Speed == 0 && _car.Position.DistanceTo(CarSpawn) > 7, "The car did not drive to the warehouse and stop.");

            ToggleVehicle();
            Require(!_driving && _camera.Current && _player.CollisionLayer == 1, "Exiting did not restore the walking controller.");
            await DriveFor(32, 0, -1);
            await DriveFor(40, 1, 0);
            var walkingDirection = _player.Basis.Inverse() * (Work with { Y = Spawn.Y } - _player.Position).Normalized();
            await DriveFor(65, walkingDirection.X, walkingDirection.Z);
            Require(NearestStop() == Stop.Work, $"Could not reach the warehouse counter from {_player.Position} after driving.");
            Interact(NearestStop());
            Require(!_session.OnShift && _session.Day == 1 && !_session.Balance.IsZero, "The warehouse did not complete the paid shift.");

            _car.Position = new Vector3(7, 0, 6);
            _car.Rotation = Vector3.Zero;
            _player.GlobalPosition = _car.DoorPosition(-1, Spawn.Y);
            ToggleVehicle();
            await DriveFor(50, 1, 1);
            Require(_car.Speed < 0 && _car.Position.Z > 7 && _car.Rotation.Y > 0.2f, "Reverse steering did not change position and heading.");

            _car.Position = new Vector3(9, 0, 0);
            _car.Rotation = new Vector3(0, -Mathf.Pi / 2, 0);
            _car.Stop();
            await DriveFor(85, 0, -1);
            Require(_car.Position.X > 9.6f && _car.Position.X < 10.4f && _car.Speed == 0, "The car did not stop at the wall.");

            _car.Position = new Vector3(6, 0, 5);
            _car.Rotation = Vector3.Zero;
            Box(_car.DoorPosition(-1, Spawn.Y), new Vector3(0.2f, 2, 1.0f), "#000000", solid: true);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            ToggleVehicle();
            Require(!_driving && _player.GlobalPosition.IsEqualApprox(_car.DoorPosition(1, Spawn.Y)), "A blocked door did not fall back to the free side.");
            ToggleVehicle();
            Box(_car.DoorPosition(1, Spawn.Y), new Vector3(0.2f, 2, 1.0f), "#000000", solid: true);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            ToggleVehicle();
            Require(_driving, "Exited despite both doors being blocked.");

            Open(ProjectSettings.GlobalizePath("res://Data/first-shift.json"));
            Require(!_driving && _camera.Current && _car.Position.IsEqualApprox(CarSpawn), "Opening a save did not reset the test vehicle.");

            GD.Print("Drive loop completed: drove to work, exited, completed payroll, and checked reverse, walls and door clearance.");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task DriveFor(int frames, float x, float z, bool brake = false)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            MoveControlledActor(x, z, brake, (float)GetPhysicsProcessDeltaTime());
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
