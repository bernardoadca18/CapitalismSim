using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;

namespace CapitalismSim.Simulation.Core.Economics;

internal static class SettlementAccounts
{
    internal static AccountId ForOwner(SimulationState state, EntityId owner)
    {
        var account = state.Companies.GetCompany(new CompanyId(owner))?.TreasuryAccountId
            ?? state.Population.GetPerson(new PersonId(owner)).PersonalAccountId;
        RequireOwner(state.MoneyLedger, account, owner);
        return account;
    }

    internal static void RequireOwner(MoneyLedger ledger, AccountId account, EntityId owner)
    {
        if (account.IsNone || !ledger.AccountExists(account) || ledger.GetOwner(account) != owner)
        {
            throw new InvalidOperationException($"Entity {owner.Value} has no valid settlement account.");
        }
    }
}
