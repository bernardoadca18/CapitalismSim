using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;

namespace CapitalismSim.Simulation.Core.Economics;

public sealed record ProvisionBalance(HouseholdId HouseholdId, long Purchased, long Consumed)
{
    public long Available => Purchased - Consumed;
}

/// <summary>Tracks essential goods purchased for later consumption by manually supplied households.</summary>
public sealed class HouseholdProvisions
{
    private readonly Dictionary<HouseholdId, ProvisionBalance> _balances = new();

    public IEnumerable<ProvisionBalance> GetBalances() => _balances.Values;

    public ProvisionBalance? GetBalance(HouseholdId householdId) => _balances.GetValueOrDefault(householdId);

    internal void Enable(HouseholdId householdId) => _balances.TryAdd(householdId, new ProvisionBalance(householdId, 0, 0));

    /// <summary>Buys one essential unit with the member's ordinary account at the current market price.</summary>
    public bool TryPurchase(SimulationState state, PersonId buyerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        var market = state.BasicEconomy;
        var buyer = state.Population.GetPerson(buyerId);
        if (!ReferenceEquals(state.Provisions, this) || market is null
            || !_balances.TryGetValue(buyer.HouseholdId, out var balance))
        {
            throw new InvalidOperationException("The buyer must belong to a manually supplied household.");
        }

        var ledger = state.MoneyLedger;
        SettlementAccounts.RequireOwner(ledger, buyer.PersonalAccountId, buyerId.EntityId);
        if (market.AvailableStock == 0 || ledger.GetBalance(buyer.PersonalAccountId) < market.UnitPrice)
        {
            return false;
        }

        var treasury = SettlementAccounts.ForOwner(state, market.SellerId.EntityId);
        var updated = balance with { Purchased = checked(balance.Purchased + 1) };
        market.Buy(1, buyer.PersonalAccountId, treasury, ledger);
        _balances[buyer.HouseholdId] = updated;
        return true;
    }

    internal int Consume(HouseholdId householdId, int requested)
    {
        var balance = _balances[householdId];
        int consumed = (int)Math.Min(balance.Available, requested);
        if (consumed > 0)
        {
            _balances[householdId] = balance with { Consumed = balance.Consumed + consumed };
        }

        return consumed;
    }

    internal void Restore(ProvisionBalance balance) => _balances.Add(balance.HouseholdId, balance);

    internal HouseholdProvisions Clone()
    {
        var copy = new HouseholdProvisions();
        foreach (var balance in _balances.Values)
        {
            copy.Restore(balance);
        }

        return copy;
    }
}
