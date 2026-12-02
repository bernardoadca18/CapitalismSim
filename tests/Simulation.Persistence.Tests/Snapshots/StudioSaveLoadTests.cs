using CapitalismSim.Simulation.Core.Companies;
using CapitalismSim.Simulation.Core.Economics;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Headless.Scenarios;
using CapitalismSim.Simulation.Persistence.Snapshots;
using Xunit;

namespace CapitalismSim.Simulation.Persistence.Tests.Snapshots;

public sealed class StudioSaveLoadTests
{
    [Fact]
    public void LicensedProject_ResumesPayroll_AndSettlesDistributionExactlyOnce()
    {
        var scenario = FundStudio();
        var engine = scenario.Engine;
        var state = engine.State;
        var media = state.Media!;
        var licensor = state.Companies.GetCompany(media.LicensorId)!.TreasuryAccountId;
        var distributor = state.Companies.GetCompany(media.DistributorId)!.TreasuryAccountId;
        var treasury = state.Companies.GetCompany(media.StudioId)!.TreasuryAccountId;
        var ledger = state.MoneyLedger;
        var buyerBefore = ledger.GetBalance(distributor);
        var rightsBefore = ledger.GetBalance(licensor);

        media.Start(engine, media.OwnerId, "Travessia", MediaFormat.Game, adapt: true);
        Assert.Equal(17000, ledger.GetBalance(treasury).MinorUnits);
        Assert.Equal(3000, (ledger.GetBalance(licensor) - rightsBefore).MinorUnits);
        Assert.Throws<InvalidOperationException>(() => media.Release(engine, media.OwnerId));
        Assert.Throws<InvalidOperationException>(() => media.Acquire(engine, media.OwnerId));
        scenario.AdvanceByDays(1);
        Assert.Equal(12500, ledger.GetBalance(treasury).MinorUnits);
        Assert.Equal(1, media.OpenProject!.PaidDays);

        var snapshot = SimulationSnapshotWriter.Capture(engine);
        Assert.Equal(13, snapshot.FormatVersion);
        var restored = Phase3Scenario.FromSnapshot(snapshot);
        Assert.Equal(scenario.GetSummary().CanonicalFingerprint, restored.GetSummary().CanonicalFingerprint);
        restored.AdvanceByDays(2);
        var restoredState = restored.Engine.State;
        var restoredMedia = restoredState.Media!;
        var restoredLedger = restoredState.MoneyLedger;
        var completed = restoredMedia.OpenProject!;
        Assert.Equal(MediaProjectStatus.Ready, completed.Status);
        Assert.Equal(3, restoredState.Employment.GetContract(completed.ContractId).EndDayIndex);

        var (gross, royalty) = restoredMedia.Release(restored.Engine, media.OwnerId);
        Assert.Equal(30000, gross.MinorUnits);
        Assert.Equal(4500, royalty.MinorUnits);
        Assert.Equal(29000, restoredLedger.GetBalance(treasury).MinorUnits);
        Assert.Equal(buyerBefore - gross, restoredLedger.GetBalance(distributor));
        Assert.Equal(7500, (restoredLedger.GetBalance(licensor) - rightsBefore).MinorUnits);
        Assert.Throws<InvalidOperationException>(() => restoredMedia.Release(restored.Engine, media.OwnerId));
        Assert.True(restoredLedger.VerifySupplyAccounting());
    }

    [Fact]
    public void Acquisition_TransfersComicRightsOnly_AndPreservesTheSubsidiaryTreasury()
    {
        var scenario = FundStudio();
        var engine = scenario.Engine;
        var state = engine.State;
        var media = state.Media!;
        var ledger = state.MoneyLedger;
        var targetAccount = state.Companies.GetCompany(media.AcquisitionTargetId)!.TreasuryAccountId;
        var rightsAccount = state.Companies.GetCompany(media.LicensorId)!.TreasuryAccountId;
        var targetBefore = ledger.GetBalance(targetAccount);
        var rightsBefore = ledger.GetBalance(rightsAccount);

        Assert.Throws<InvalidOperationException>(() => media.Acquire(engine, media.DeveloperId));
        media.Invest(engine, media.OwnerId);
        media.Acquire(engine, media.OwnerId);
        Assert.True(media.OwnsAdaptationRights(MediaFormat.Comic));
        Assert.False(media.OwnsAdaptationRights(MediaFormat.Game));
        Assert.Equal(targetBefore, ledger.GetBalance(targetAccount));
        Assert.Equal(MediaBusiness.AcquisitionPrice, (ledger.GetBalance(rightsAccount) - rightsBefore).MinorUnits);
        Assert.Throws<InvalidOperationException>(() => media.Acquire(engine, media.OwnerId));

        media.Start(engine, media.OwnerId, "Cais", MediaFormat.Comic, adapt: true);
        Assert.True(media.OpenProject!.UsesOwnedRights);
        Assert.Null(media.OpenProject.LicenseExpiryDay);
        var snapshot = SimulationSnapshotWriter.Capture(engine);
        var section = snapshot.Media!;
        Assert.Throws<SnapshotFormatException>(() => Phase3Scenario.FromSnapshot(snapshot with
        {
            Media = section with { AcquiredOnDay = null },
        }));
        var restored = Phase3Scenario.FromSnapshot(snapshot);
        restored.AdvanceByDays(2);
        var restoredMedia = restored.Engine.State.Media!;
        var (gross, royalty) = restoredMedia.Release(restored.Engine, media.OwnerId);
        Assert.Equal(19000, gross.MinorUnits);
        Assert.True(royalty.IsZero);
        restoredMedia.Start(restored.Engine, media.OwnerId, "Jogo", MediaFormat.Game, adapt: true);
        Assert.True(restoredMedia.OpenProject!.IsLicensed);
        Assert.False(restoredMedia.OpenProject.UsesOwnedRights);
        restored.AdvanceByDays(MediaBusiness.LicenseDays);
        string before = restored.GetSummary().CanonicalFingerprint;
        Assert.Throws<InvalidOperationException>(() => restoredMedia.Release(restored.Engine, media.OwnerId));
        Assert.Equal(before, restored.GetSummary().CanonicalFingerprint);
    }

    private static Phase3Scenario FundStudio()
    {
        var scenario = Phase3Scenario.CreateWithStudio(123456);
        var engine = scenario.Engine;
        var state = engine.State;
        var media = state.Media!;
        AccountId account = state.Population.GetPerson(media.OwnerId).PersonalAccountId;
        state.MoneyLedger.ExternalCredit(account, new Money(40000, scenario.Currency), MoneyFlowReason.TestFixture);
        media.Found(engine, media.OwnerId, "Horizonte");
        return scenario;
    }
}
