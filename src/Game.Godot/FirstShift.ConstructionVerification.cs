using CapitalismSim.Simulation.Core.Properties;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private void RunConstructionTest(string workingPath, string finishedPath)
    {
        try
        {
            Require(_session.IsOpen && _session.Construction is not null, "The construction scenario did not open.");
            SetConstructionOpen(true);
            _constructionName.Text = "Construtora Horizonte";
            _foundContractor.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.ContractorName is null, "The company opened without founding capital.");

            for (int shift = 0; shift < 2; shift++)
            {
                _session.AcceptShift();
                _session.Collect();
                _session.CompleteShift();
            }

            _foundContractor.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.ConstructionBalance.MinorUnits == 30000, "Worker wages did not fund construction.");
            _buyLand.EmitSignal(BaseButton.SignalName.Pressed);
            var originalLot = _session.GetLot(false);
            Require(originalLot.OwnerId == _session.Construction!.CompanyId.EntityId, "The land purchase did not transfer title.");
            _startWork.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is { Plan: ConstructionPlan.House, Progress: 0 } && !_session.ConstructionCrew,
                "Opening a site started work without a crew.");
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is { Progress: 0 }, "The site progressed without a crew.");
            _crewAction.EmitSignal(BaseButton.SignalName.Pressed);
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is { Progress: 0 } && _session.ConstructionBalance.MinorUnits == 20500,
                "An idle day without materials did not charge exactly one wage.");

            _materialQuantity.Value = 4;
            _buyMaterials.EmitSignal(BaseButton.SignalName.Pressed);
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is { Progress: 1 } && _session.Construction.Materials == 2 && _lotViews[0].Frame.Visible,
                "The first construction day did not consume materials and show the building frame.");
            _session.SaveCopy(workingPath);
            Open(workingPath);
            SetConstructionOpen(true);
            Require(_session.Construction!.Site is { Progress: 1 } && _session.ConstructionCrew && _lotViews[0].Frame.Visible,
                "Opening the save lost site progress, the crew or the view.");
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is null && _session.GetLot(false) is { Use: PropertyUse.Residential, Improvements: 1 } home
                && home.Id == originalLot.Id && _lotViews[0].House.Visible,
                "The home did not finish and retain its original parcel identity.");

            _rentBuilding.EmitSignal(BaseButton.SignalName.Pressed);
            Require(!_session.GetLot(false).OccupantId.IsNone && _session.GetActiveLease(originalLot.Id) is not null,
                "The finished house did not enter the existing rental system.");
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.GetActiveLease(originalLot.Id)!.Paid.MinorUnits > 0, "The tenant's rent did not reach the market ledger.");
            for (int day = 1; day < ConstructionState.RentDays; day++)
            {
                _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            }

            _startWork.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Construction.Site is { Plan: ConstructionPlan.Renovation }, "The vacant house could not start renovation.");
            _materialQuantity.Value = 1;
            _buyMaterials.EmitSignal(BaseButton.SignalName.Pressed);
            _crewAction.EmitSignal(BaseButton.SignalName.Pressed);
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.GetLot(false).Improvements == 2, "Renovation did not improve the existing home.");
            var cash = _session.ConstructionBalance;
            _sellBuilding.EmitSignal(BaseButton.SignalName.Pressed);
            Require((_session.ConstructionBalance - cash).MinorUnits == 36000, "The home sale did not include the renovation value.");

            _lotChoice.Select(1);
            RefreshConstructionPanel();
            _buyLand.EmitSignal(BaseButton.SignalName.Pressed);
            _constructionPlan.Select(1);
            _startWork.EmitSignal(BaseButton.SignalName.Pressed);
            _crewAction.EmitSignal(BaseButton.SignalName.Pressed);
            _materialQuantity.Value = 6;
            _buyMaterials.EmitSignal(BaseButton.SignalName.Pressed);
            for (int day = 0; day < 3; day++)
            {
                _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            }

            Require(_session.GetLot(true).Use == PropertyUse.Commercial && _lotViews[1].Shop.Visible, "The shop did not finish.");
            _sellBuilding.EmitSignal(BaseButton.SignalName.Pressed);
            int priorStock = _session.Construction.SupplierStock;
            _advanceConstruction.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.SupplierDepot && _session.Construction.SupplierStock == priorStock + 3 && _session.Construction.MaterialsUsed == 11,
                "The commercial depot did not add real restocking capacity.");
            _session.SaveCopy(finishedPath);

            GD.Print("Construction loop completed: conserved materials, restored the crew, rented and renovated a home, and opened a supplier depot.");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
