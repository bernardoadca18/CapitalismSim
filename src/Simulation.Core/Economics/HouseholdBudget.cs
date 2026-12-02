using CapitalismSim.Simulation.Core.Population;

namespace CapitalismSim.Simulation.Core.Economics;

internal static class HouseholdBudget
{
    internal static void FundSharedAccount(Household household, PopulationState population, MoneyLedger ledger, Money budget)
    {
        Money needed = budget - ledger.GetBalance(household.AccountId);
        if (needed.MinorUnits <= 0)
        {
            return;
        }

        foreach (var memberId in household.Members.OrderBy(id => id.EntityId.Value))
        {
            var personalAccount = population.GetPerson(memberId).PersonalAccountId;
            if (personalAccount.IsNone)
            {
                continue;
            }

            Money balance = ledger.GetBalance(personalAccount);
            Money contribution = balance < needed ? balance : needed;
            if (!contribution.IsZero)
            {
                ledger.Transfer(personalAccount, household.AccountId, contribution);
                needed -= contribution;
            }

            if (needed.IsZero)
            {
                break;
            }
        }
    }
}
