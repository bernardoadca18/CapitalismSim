using CapitalismSim.Simulation.Core.Companies;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private void RunStudioTest(string workingPath, string releasedPath)
    {
        try
        {
            Require(_session.IsOpen && _session.Media is not null, "The studio scenario did not open.");
            SetStudioOpen(true);
            _studioNameInput.Text = "Estúdio Horizonte";
            _foundStudio.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.StudioName is null, "A studio opened without capital.");

            for (int shift = 0; shift < 2; shift++)
            {
                _session.AcceptShift();
                _session.Collect();
                _session.CompleteShift();
            }

            _foundStudio.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.StudioBalance.MinorUnits == 20000, "Player wages did not fund the studio account.");
            _projectTitleInput.Text = "Marés de Ferro: Travessia";
            _licenseChoice.ButtonPressed = true;
            _startProject.EmitSignal(BaseButton.SignalName.Pressed);
            _session.Rest();
            _session.SaveCopy(workingPath);
            Open(workingPath);
            Require(_session.Media!.OpenProject is { PaidDays: 1, IsLicensed: true }, "The project save lost production or licensing state.");

            _session.Rest();
            _session.Rest();
            SetStudioOpen(true);
            Require(_studioRelease.Visible, "The UI did not offer to release a paid, finished game.");
            _studioRelease.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Media!.Projects[^1] is { Status: MediaProjectStatus.Released } && _session.StudioBalance.MinorUnits == 29000,
                "The licensed launch did not settle wages, the fee and royalties against cash.");

            _session.StartProject("Cais ao Anoitecer", MediaFormat.Comic, adapt: false);
            _session.Rest();
            _session.Rest();
            var (comicSale, comicRoyalty) = _session.ReleaseProject();
            Require(comicSale.MinorUnits == 13000 && comicRoyalty.IsZero && _session.StudioBalance.MinorUnits == 35000,
                "The original comics project did not use its own role, terms and rights.");

            RefreshStudio();
            _studioAcquire.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.StudioBalance.MinorUnits == 17000 && _session.Media!.OwnsAdaptationRights(MediaFormat.Comic)
                && !_session.Media.OwnsAdaptationRights(MediaFormat.Game), "The acquisition did not transfer exactly the agreed adaptation rights.");
            _session.StartProject("Marés de Ferro: Cais", MediaFormat.Comic, adapt: true);
            Require(_session.Media!.OpenProject is { UsesOwnedRights: true, IsLicensed: false }, "The comic adaptation did not use the acquired rights.");
            _session.Rest();
            _session.Rest();
            var (ownedSale, ownedRoyalty) = _session.ReleaseProject();
            Require(ownedSale.MinorUnits == 19000 && ownedRoyalty.IsZero && _session.StudioBalance.MinorUnits == 29000,
                "An owned-rights adaptation charged royalties or settled the wrong proceeds.");
            _session.SaveCopy(releasedPath);
            GD.Print("Studio loop completed: licensed game, original comic, acquired rights and royalty-free comic adaptation.");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
