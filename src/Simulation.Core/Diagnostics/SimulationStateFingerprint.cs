using CapitalismSim.Simulation.Core.Engine;
using CapitalismSim.Simulation.Core.Entities;
using CapitalismSim.Simulation.Core.State;

namespace CapitalismSim.Simulation.Core.Diagnostics;

/// <summary>
/// Computes the authoritative canonical semantic fingerprint of a complete simulation state.
/// This includes kernel state, population, money ledger, companies, and employment,
/// sorting all collections deterministically by numeric EntityId.
/// Non-semantic data (wall clock time, memory allocation, execution counters) is explicitly excluded.
/// </summary>
public static class SimulationStateFingerprint
{
    public static string Compute(SimulationEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        return Compute(
            engine.WorldSeed,
            engine.Clock.Current.TotalSeconds,
            engine.EntityIds.NextValue,
            engine.Events.NextSequenceNumber,
            engine.State);
    }

    public static string Compute(
        ulong worldSeed,
        long currentInstantSeconds,
        long nextEntityId,
        long nextEventSequenceNumber,
        SimulationState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var builder = new DeterministicFingerprintBuilder();

        // 1. Kernel state
        builder.Add(worldSeed);
        builder.Add(currentInstantSeconds);
        builder.Add(nextEntityId);
        builder.Add(nextEventSequenceNumber);

        // 2. Population state
        var population = state.Population;

        // Persons sorted by PersonId
        var personIds = population.GetAllPersonIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(personIds.Count);
        foreach (var personId in personIds)
        {
            var person = population.GetPerson(personId);
            builder.Add(person.Id.EntityId.Value);
            builder.Add(person.HouseholdId.EntityId.Value);
            builder.Add(person.BirthDayIndex);
            builder.Add(person.PersonalAccountId.EntityId.Value);
        }

        // Households sorted by HouseholdId
        var householdIds = population.GetAllHouseholdIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(householdIds.Count);
        foreach (var householdId in householdIds)
        {
            var household = population.GetHousehold(householdId);
            if (household is null) continue;
            builder.Add(household.Id.EntityId.Value);
            builder.Add(household.AccountId.EntityId.Value);
            var memberIds = household.Members
                .Select(m => m.EntityId.Value)
                .OrderBy(v => v)
                .ToList();
            builder.Add(memberIds.Count);
            foreach (var mId in memberIds)
            {
                builder.Add(mId);
            }
        }

        // Cohorts sorted by CohortId
        var cohortIds = population.GetAllCohortIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(cohortIds.Count);
        foreach (var cohortId in cohortIds)
        {
            var cohort = population.GetCohort(cohortId);
            builder.Add(cohort.Id.EntityId.Value);
            builder.Add(cohort.Count);
            builder.Add(cohort.HouseholdId.EntityId.Value);
        }

        // Household Needs sorted by HouseholdId
        foreach (var householdId in householdIds)
        {
            var needs = population.GetHouseholdNeedsState(householdId);
            if (needs is null) continue;
            builder.Add(needs.HouseholdId.EntityId.Value);
            builder.Add(needs.NeedsProfile.DailyEssentialCostPerMember.MinorUnits);
            builder.Add(needs.NeedsProfile.DailyHousingCost.MinorUnits);
            builder.Add(needs.NeedsProfile.DailyUtilitiesCost.MinorUnits);
            builder.Add(needs.ConsecutiveShortfallDays);
            builder.Add(needs.CumulativeShortfall.MinorUnits);
        }

        // 3. Money Ledger
        var ledger = state.MoneyLedger;
        builder.Add(ledger.Currency.Code);
        var accountIds = ledger.GetAllAccountIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(accountIds.Count);
        foreach (var accountId in accountIds)
        {
            builder.Add(accountId.EntityId.Value);
            builder.Add(ledger.GetOwner(accountId).Value);
            builder.Add(ledger.GetBalance(accountId).MinorUnits);
        }
        builder.Add(ledger.TotalExternalCredits.MinorUnits);
        builder.Add(ledger.TotalExternalDebits.MinorUnits);

        // 4. Companies
        var companies = state.Companies;
        var companyIds = companies.GetAllCompanyIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(companyIds.Count);
        foreach (var companyId in companyIds)
        {
            var company = companies.GetCompany(companyId);
            if (company is null) continue;
            builder.Add(company.Id.EntityId.Value);
            builder.Add(company.Name);
            builder.Add(company.TreasuryAccountId.EntityId.Value);
        }

        var positionIds = companies.GetAllPositionIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(positionIds.Count);
        foreach (var positionId in positionIds)
        {
            var position = companies.GetPosition(positionId);
            builder.Add(position.Id.EntityId.Value);
            builder.Add(position.CompanyId.EntityId.Value);
            builder.Add(position.Role.Value);
            builder.Add(position.PayAmountMinorUnits);
            builder.Add(position.Compensation.Currency.Code);
            builder.Add(position.PayIntervalDays);
        }

        // 5. Employment
        var employment = state.Employment;
        var contractIds = employment.GetAllContractIds()
            .OrderBy(id => id.EntityId.Value)
            .ToList();
        builder.Add(contractIds.Count);
        foreach (var contractId in contractIds)
        {
            var contract = employment.GetContract(contractId);
            builder.Add(contract.Id.EntityId.Value);
            builder.Add(contract.PersonId.EntityId.Value);
            builder.Add(contract.CompanyId.EntityId.Value);
            builder.Add(contract.JobPositionId.EntityId.Value);
            builder.Add(contract.StartDayIndex);
            builder.Add(contract.EndDayIndex ?? -1L);
            builder.Add(contract.PayAmountMinorUnits);
            builder.Add(contract.Compensation.Currency.Code);
            builder.Add(contract.PayIntervalDays);

            var payroll = employment.GetPayrollState(contractId);
            if (payroll is not null)
            {
                builder.Add(payroll.ContractId.EntityId.Value);
                builder.Add(payroll.AccruedUnpaidWagesMinorUnits);
                builder.Add(payroll.ConsecutiveMissedPayPeriods);
                builder.Add(payroll.NextPayDayIndex);
            }
        }

        if (state.BasicEconomy is { } economy)
        {
            builder.Add("basic-economy");
            builder.Add(economy.SellerId.EntityId.Value);
            builder.Add(economy.InitialInputs);
            builder.Add(economy.DailyProductionLimit);
            builder.Add(economy.UnitPrice.MinorUnits);
            builder.Add(economy.UnitsProduced);
            builder.Add(economy.UnitsDemanded);
            builder.Add(economy.UnitsSold);
            builder.Add(economy.Revenue.MinorUnits);
        }

        if (state.Properties.Count > 0)
        {
            builder.Add("properties");
            builder.Add(state.Properties.Count);
            foreach (var property in state.Properties.GetAllProperties().OrderBy(property => property.Id.EntityId.Value))
            {
                builder.Add(property.Id.EntityId.Value);
                builder.Add(property.Name);
                builder.Add(property.OwnerId.Value);
                builder.Add(property.OccupantId.EntityId.Value);
                if (property.Use != 0 || property.Improvements != 0)
                {
                    builder.Add("property-use");
                    builder.Add((int)property.Use);
                    builder.Add(property.Improvements);
                }
            }
        }

        if (state.RealEstateMarket is { } market)
        {
            builder.Add("real-estate-market");
            builder.Add(market.SalesCount);
            builder.Add(market.SalesValueMinorUnits);
            var listings = market.GetListings().OrderBy(listing => listing.PropertyId.EntityId.Value).ToArray();
            builder.Add(listings.Length);
            foreach (var listing in listings)
            {
                builder.Add(listing.PropertyId.EntityId.Value);
                builder.Add(listing.Price.MinorUnits);
                builder.Add(listing.RentIntervalDays);
                builder.Add(listing.RentPeriods);
            }

            var leases = market.GetLeases().OrderBy(lease => lease.Id.Value).ToArray();
            builder.Add(leases.Length);
            foreach (var lease in leases)
            {
                builder.Add(lease.Id.Value);
                builder.Add(lease.PropertyId.EntityId.Value);
                builder.Add(lease.LandlordId.Value);
                builder.Add(lease.HouseholdId.EntityId.Value);
                builder.Add(lease.Rent.MinorUnits);
                builder.Add(lease.StartDay);
                builder.Add(lease.IntervalDays);
                builder.Add(lease.Periods);
                builder.Add(lease.NextDueDay);
                builder.Add(lease.Arrears.MinorUnits);
                builder.Add(lease.Paid.MinorUnits);
            }
        }

        if (state.Banking is { } bank)
        {
            builder.Add("banking");
            builder.Add(bank.BankId.EntityId.Value);
            var savingsAccounts = bank.GetSavingsAccounts().OrderBy(account => account.OwnerId.Value).ToArray();
            builder.Add(savingsAccounts.Length);
            foreach (var account in savingsAccounts)
            {
                builder.Add(account.OwnerId.Value);
                builder.Add(account.AccountId.EntityId.Value);
            }

            var loans = bank.GetLoans().OrderBy(loan => loan.Id.Value).ToArray();
            builder.Add(loans.Length);
            foreach (var loan in loans)
            {
                builder.Add(loan.Id.Value);
                builder.Add(loan.BorrowerId.Value);
                builder.Add(loan.CollateralId.EntityId.Value);
                builder.Add(loan.Principal.MinorUnits);
                builder.Add(loan.Terms.InterestBasisPoints);
                builder.Add(loan.Terms.IntervalDays);
                builder.Add(loan.Terms.Installments);
                builder.Add(loan.StartDay);
                builder.Add(loan.BilledInstallments);
                builder.Add(loan.Paid.MinorUnits);
            }
        }

        if (state.Provisions is { } provisions)
        {
            builder.Add("household-provisions");
            var balances = provisions.GetBalances().OrderBy(balance => balance.HouseholdId.EntityId.Value).ToArray();
            builder.Add(balances.Length);
            foreach (var balance in balances)
            {
                builder.Add(balance.HouseholdId.EntityId.Value);
                builder.Add(balance.Purchased);
                builder.Add(balance.Consumed);
            }
        }

        if (state.Professions is { } work)
        {
            builder.Add("playable-professions");
            builder.Add(work.WorkerId.EntityId.Value);
            builder.Add(work.WarehouseId.EntityId.Value);
            builder.Add(work.CourierId.EntityId.Value);
            builder.Add(state.BasicEconomy!.UnitsAwaitingDelivery);
            var progress = work.GetProgress(state.Employment);
            builder.Add(progress?.ContractId.EntityId.Value ?? 0);
            builder.Add((int?)progress?.Stage ?? 0);
            builder.Add(progress?.CargoUnits ?? 0);
        }

        if (state.Media is { } media)
        {
            builder.Add("media-business");
            builder.Add(media.OwnerId.EntityId.Value);
            builder.Add(media.DeveloperId.EntityId.Value);
            builder.Add(media.IllustratorId.EntityId.Value);
            builder.Add(media.DistributorId.EntityId.Value);
            builder.Add(media.LicensorId.EntityId.Value);
            builder.Add(media.AcquisitionTargetId.EntityId.Value);
            builder.Add(media.AcquiredOnDay ?? -1);
            builder.Add(media.StudioId.EntityId.Value);
            builder.Add(media.GamePositionId.EntityId.Value);
            builder.Add(media.ComicPositionId.EntityId.Value);
            builder.Add(media.Projects.Count);
            foreach (var project in media.Projects)
            {
                builder.Add(project.ContractId.EntityId.Value);
                builder.Add(project.Title);
                builder.Add((int)project.Format);
                builder.Add(project.StartDay);
                builder.Add(project.LicenseExpiryDay ?? -1);
                builder.Add(project.UsesOwnedRights ? 1 : 0);
                builder.Add(project.PaidDays);
                builder.Add((int)project.Status);
                builder.Add(project.ClosedDay ?? -1);
            }
        }

        if (state.Construction is { } construction)
        {
            builder.Add("construction");
            builder.Add(construction.OwnerId.EntityId.Value);
            builder.Add(construction.BuilderId.EntityId.Value);
            builder.Add(construction.SupplierId.EntityId.Value);
            builder.Add(construction.HouseBuyerId.EntityId.Value);
            builder.Add(construction.FirstLotId.EntityId.Value);
            builder.Add(construction.SecondLotId.EntityId.Value);
            builder.Add(construction.CompanyId.EntityId.Value);
            builder.Add(construction.BuilderPositionId.EntityId.Value);
            builder.Add(construction.SupplierStock);
            builder.Add(construction.SupplierReserve);
            builder.Add(construction.Materials);
            if (construction.Site is { } site)
            {
                builder.Add(site.PropertyId.EntityId.Value);
                builder.Add((int)site.Plan);
                builder.Add(site.StartedDay);
                builder.Add(site.Progress);
                builder.Add(site.Crew.EntityId.Value);
            }
        }

        if (state.Securities is { } securities)
        {
            builder.Add("securities");
            builder.Add(securities.Investor.EntityId.Value);
            builder.Add(securities.Issuer.EntityId.Value);
            builder.Add(securities.FirstMortgage.Value);
            builder.Add(securities.SecondMortgage.Value);
            builder.Add(securities.PoolAccount.EntityId.Value);
            builder.Add(securities.ProtectionAccount.EntityId.Value);
            builder.Add(securities.MaturityDay);
            builder.Add(securities.TotalFace);
            builder.Add(securities.Shares);
            builder.Add(securities.SeniorUnits);
            builder.Add(securities.JuniorUnits);
            builder.Add(securities.HasProtection ? 1 : 0);
            if (securities.Settlement is { } settlement)
            {
                builder.Add(settlement.SeniorPaid);
                builder.Add(settlement.JuniorPaid);
                builder.Add(settlement.InvestorPaid);
                builder.Add(settlement.ProtectionPaid);
            }
        }

        return builder.Build();
    }
}
