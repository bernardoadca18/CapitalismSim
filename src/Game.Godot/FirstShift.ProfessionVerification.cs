using CapitalismSim.Simulation.Core.Employment;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private async Task RunProfessionTest(string midShiftPath, string completedPath)
    {
        try
        {
            Require(_session.IsOpen && _session.HasProfessions && _session.Day == 0, "Expected the professions scenario.");
            int batch = ProfessionWork.BatchSize;
            long held = _session.WarehouseStock;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            _player.Position = Jobs with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(_session.ActiveProfession == Profession.Warehouse, "The job board did not hire the warehouse operator.");

            _player.Position = Work with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(_session.Day == 0 && _session.Balance.IsZero, "Payroll was available before picking up inputs.");
            _player.Position = Pickup with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(_session.Stage == WorkStage.CarryingInputs, "The warehouse operator did not collect inputs.");
            _player.Position = Work with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(!_session.OnShift && _session.Day == 1 && _session.WarehouseStock == held + batch,
                "The warehouse shift did not create a delivery batch and settle payroll.");

            long retailBeforeDelivery = _session.Stock;
            var walletAfterWarehouse = _session.Balance;
            ChooseShift(Profession.Courier);
            Require(_session.ActiveProfession == Profession.Courier, "The courier position was not accepted.");
            _player.Position = Pickup with { Y = Spawn.Y };
            Interact(NearestStop());
            Require(_session.Cargo == 0, "Goods were loaded while the car was away from the pickup bay.");

            var pickupParking = new Vector3(-8.25f, 0, 1.16f);
            _car.Position = pickupParking;
            _car.Rotation = new Vector3(0, -Mathf.Pi / 2, 0);
            Interact(NearestStop());
            Require(_session.Cargo == batch && _session.WarehouseStock == held && _session.Stock == retailBeforeDelivery,
                "Loading cargo changed retail stock early or duplicated warehouse units.");
            _session.SaveCopy(midShiftPath);
            Open(midShiftPath);
            Require(_session.ActiveProfession == Profession.Courier && _session.Cargo == batch && _session.Day == 1,
                "Loading a save lost the courier contract or cargo.");

            _car.Position = pickupParking;
            _car.Rotation = new Vector3(0, -Mathf.Pi / 2, 0);
            _player.GlobalPosition = _car.DoorPosition(-1, Spawn.Y);
            ToggleVehicle();
            Require(_driving, "The courier could not board the car with the restored cargo.");
            await DriveFor(144, 0, -1);
            await DriveFor(44, 0, 0, brake: true);
            ToggleVehicle();
            Require(!_driving && NearestStop() == Stop.Delivery, $"The delivery bay was unreachable from {_player.Position}.");
            Interact(NearestStop());
            Require(!_session.OnShift && _session.Day == 2 && _session.Cargo == 0 && _session.WarehouseStock == held,
                "The delivery did not close its contract and unload the car.");
            Require(_session.Stock >= retailBeforeDelivery + batch && _session.Balance > walletAfterWarehouse,
                "Delivery did not replenish the market and increase the worker's balance.");
            _session.SaveCopy(completedPath);

            GD.Print("Profession loop completed: warehouse batch, saved cargo, delivery by car and two paid shifts.");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
