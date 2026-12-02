using CapitalismSim.Simulation.Core.Finance;
using Godot;

namespace CapitalismSim.Game;

public sealed partial class FirstShift
{
    private void RunMarketsTest(string pendingPath, string settledPath)
    {
        try
        {
            Require(_session.Securities is not null, "The securities scenario did not open.");
            SetMarketsOpen(true);
            var share = _marketRows.Single(row => row.Kind == SecurityKind.Share);
            share.Buy.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Securities!.Shares == 0, "The exchange accepted an unfunded trade.");

            _session.AcceptShift();
            _session.Collect();
            _session.CompleteShift();
            share.Buy.EmitSignal(BaseButton.SignalName.Pressed);
            share.Sell.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Securities.Shares == 0, "The share could not be sold back to the dealer.");
            foreach (var row in _marketRows)
            {
                row.Buy.EmitSignal(BaseButton.SignalName.Pressed);
            }

            _buyProtection.EmitSignal(BaseButton.SignalName.Pressed);
            Require(_session.Securities is { Shares: 1, SeniorUnits: 1, JuniorUnits: 1, HasProtection: true },
                "The portfolio did not record the traded securities and the protection contract.");
            var openingQuote = _session.Quote(SecurityKind.Junior);
            for (long day = _session.Day; day < 8; day++)
            {
                _marketAdvance.EmitSignal(BaseButton.SignalName.Pressed);
            }

            Require(_session.PoolReceipts == 20500 && _session.PoolArrears == 500 && _session.Quote(SecurityKind.Junior).Ask < openingQuote.Ask,
                "Missed mortgage cash did not change the junior quote.");
            _session.SaveCopy(pendingPath);
            Open(pendingPath);
            SetMarketsOpen(true);
            Require(_session.Securities is { SeniorUnits: 1, JuniorUnits: 1, HasProtection: true, Settlement: null }, "The live portfolio did not restore.");
            for (long day = _session.Day; day < _session.Securities!.MaturityDay; day++)
            {
                _marketAdvance.EmitSignal(BaseButton.SignalName.Pressed);
            }

            Require(_session.Securities.Settlement is { SeniorPaid: 29400, JuniorPaid: 1600, InvestorPaid: 3100, ProtectionPaid: 7500 },
                "Pool cash did not settle in priority or protection did not cover the junior loss.");
            Require(_marketRows.Where(row => row.Kind != SecurityKind.Share).All(row => row.Buy.Disabled && row.Sell.Disabled)
                && !_marketRows.First(row => row.Kind == SecurityKind.Share).Sell.Disabled, "Maturity locked the wrong securities.");
            _session.SaveCopy(settledPath);
            GD.Print("Securities loop completed: share trading, mortgage arrears, tranche settlement and collateralized protection.");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
